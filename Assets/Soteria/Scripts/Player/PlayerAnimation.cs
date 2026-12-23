using UnityEngine;

// Traduce el estado fisico del jugador a parametros del Animator.
// Elige y ajusta las animaciones; PlayerMovement sigue siendo quien mueve al personaje.
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class PlayerAnimation : MonoBehaviour
{
    [SerializeField] private Rigidbody body;
    [SerializeField] private Animator animator;
    [SerializeField, Min(0f)] private float dampTime = 0.1f;

    [Header("Dash")]
    [SerializeField] private AnimationClip dashAnimation;
    [Tooltip("Segundos para adoptar la pose de embestida. Las mejoras prolongan la parte central del dash.")]
    [SerializeField, Min(0f)] private float dashEntryDuration = 0.05f;
    [Tooltip("Segundos finales para recuperar el torso antes de volver a locomocion.")]
    [SerializeField, Min(0f)] private float dashRecoveryDuration = 0.07f;

    [Header("Salto en dos clips")]
    [Tooltip("El frame 38 original queda en el segundo 0.4 de Jump_Start (1.2 s).")]
    [SerializeField, Range(0f, 1f)] private float takeoffNormalizedTime = 1f / 3f;
    [SerializeField, Min(0.01f)] private float fallClipDuration = 44f / 30f;
    [Tooltip("Pose previa al apoyo que se mantiene si el jugador aun esta en el aire.")]
    [SerializeField, Range(0f, 1f)] private float landingHoldNormalizedTime = 0.2f;

    [Header("Caidas al caminar")]
    [Tooltip("Tiempo continuo sin apoyo antes de animar una caida accidental. No retrasa un salto solicitado.")]
    [SerializeField, Min(0f)] private float fallAnimationDelay = 0.12f;
    [Tooltip("Descenso minimo desde el ultimo apoyo para ignorar pequenos desniveles.")]
    [SerializeField, Min(0f)] private float minimumFallDistance = 0.3f;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int SprintingId = Animator.StringToHash("Sprinting");
    private static readonly int LocomotionRateId = Animator.StringToHash("LocomotionRate");
    private static readonly int DashId = Animator.StringToHash("Dash");
    private static readonly int DashingId = Animator.StringToHash("Dashing");
    private static readonly int DashMotionTimeId = Animator.StringToHash("DashMotionTime");
    // Limites de las fases en el clip corto: frames 2.5 y 10.9 dentro de 1-13.
    private const float DashChargeStart = 0.125f;
    private const float DashChargeEnd = 0.825f;
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int JumpingId = Animator.StringToHash("Jumping");
    private static readonly int FallingId = Animator.StringToHash("Falling");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int WallGrabbingId = Animator.StringToHash("WallGrabbing");
    private static readonly int JumpStartTimeId = Animator.StringToHash("JumpStartTime");
    private static readonly int JumpFallTimeId = Animator.StringToHash("JumpFallTime");
    private static readonly int RoarId = Animator.StringToHash("Ability Roar.Roar");
    private int roarLayer = -1;
    private float roarRequestedAt;
    private PlayerMovement movement;
    private PlayerAttack playerAttack;
    private PlayerAerialCombat aerialCombat;
    private int observedDashSequence;
    private int observedJumpSequence;
    private bool jumpAnimationActive;
    private bool fallAnimationActive;
    private float jumpStartTime;
    private float jumpFallTime;
    private float unsupportedTime;
    private float lastSupportedHeight;

    // Unity lo llama una vez para buscar movimiento, ataque, Rigidbody y Animator.
    // Guarda la altura inicial y deshabilita el script si no hay un controller valido.
    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        playerAttack = GetComponentInChildren<PlayerAttack>(true);
        aerialCombat = GetComponentInChildren<PlayerAerialCombat>(true);
        if (body == null)
        {
            body = GetComponent<Rigidbody>();
        }
        lastSupportedHeight = body.position.y;

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("PlayerAnimation necesita un Animator con controller.", this);
            enabled = false;
        }
    }

    // Cada frame coordina caminar/correr, dash y salto con el movimiento real.
    private void Update()
    {
        UpdateMovementAnimation();
        UpdateDashAnimation();
        UpdateJumpAnimation();
    }

    // El escudo y la erupción llaman una vez al aceptar la habilidad.
    public void PlayAbilityRoar()
    {
        if (!isActiveAndEnabled || !animator.isActiveAndEnabled)
        {
            return;
        }

        roarLayer = animator.GetLayerIndex("Ability Roar");
        if (roarLayer >= 0)
        {
            roarRequestedAt = Time.fixedTime;
            animator.Play(RoarId, roarLayer, 0f);
        }
    }

    // La máscara deja libres las piernas. Al golpear, las manos deben seguir
    // el clip de ataque para que sus colliders coincidan con la animación.
    private void LateUpdate()
    {
        if (roarLayer < 0 || !animator.isActiveAndEnabled)
        {
            return;
        }

        // Este Animator se evalúa en física. Hasta el próximo paso, normalizedTime
        // aún corresponde al rugido anterior, que puede haber terminado.
        if (Time.fixedTime == roarRequestedAt)
        {
            return;
        }

        float progress = animator.GetCurrentAnimatorStateInfo(roarLayer).normalizedTime;
        bool busy = playerAttack.IsAttacking || aerialCombat.IsGroundPounding ||
            movement.IsDashing || movement.IsSlidingOnWall;
        float weight = Mathf.MoveTowards(animator.GetLayerWeight(roarLayer), busy ? 0f : 1f,
            Time.deltaTime / 0.1f);
        // Los últimos 6 % del clip devuelven el torso a la locomoción.
        animator.SetLayerWeight(roarLayer, Mathf.Min(weight, Mathf.Clamp01((1f - progress) / 0.06f)));
        if (progress >= 1f)
        {
            roarLayer = -1;
        }
    }

    private void OnDisable()
    {
        if (roarLayer >= 0 && animator != null && animator.isActiveAndEnabled)
        {
            animator.SetLayerWeight(roarLayer, 0f);
        }
        roarLayer = -1;
    }

    // Mantiene rapidas la entrada y la recuperacion, y adapta la parte central
    // al dash aceptado. Motion Time muestra la pose sin acelerar pasos de las piernas.
    private void UpdateDashAnimation()
    {
        // Espera el estado del paso fisico que tambien actualiza velocidad y sprint.
        // Asi la salida no elige Walk un frame antes de recibir SprintRequested.
        bool isDashing = movement.IsDashMovementActive;
        animator.SetBool(DashingId, isDashing);
        if (dashAnimation == null)
        {
            return;
        }

        animator.SetFloat(DashMotionTimeId, isDashing
            ? GetDashMotionTime(movement.DashElapsedTime, movement.CurrentDashDuration)
            : 1f);

        if (observedDashSequence != movement.DashSequence)
        {
            observedDashSequence = movement.DashSequence;
            if (isDashing)
            {
                animator.ResetTrigger(DashId);
                animator.SetTrigger(DashId);
            }
        }

        if (!isDashing)
        {
            animator.ResetTrigger(DashId);
        }
    }

    // Convierte segundos fisicos en tiempo normalizado del clip (0-1).
    // Si un dash fuera mas corto que entrada + recuperacion, reduce ambas
    // proporcionalmente para evitar divisiones por cero o fases que se solapen.
    private float GetDashMotionTime(float elapsed, float duration)
    {
        duration = Mathf.Max(0.001f, duration);
        float entry = Mathf.Max(0f, dashEntryDuration);
        float recovery = Mathf.Max(0f, dashRecoveryDuration);
        float scale = Mathf.Min(1f, duration / Mathf.Max(0.001f, entry + recovery));
        entry *= scale;
        recovery *= scale;
        float recoveryStart = duration - recovery;

        if (entry > 0f && elapsed < entry)
        {
            return Mathf.Lerp(0f, DashChargeStart, elapsed / entry);
        }

        if (elapsed < recoveryStart && recoveryStart > entry)
        {
            return Mathf.Lerp(DashChargeStart, DashChargeEnd,
                (elapsed - entry) / (recoveryStart - entry));
        }

        return recovery > 0f
            ? Mathf.Lerp(DashChargeEnd, 1f, (elapsed - recoveryStart) / recovery)
            : 1f;
    }

    // Update la llama para coordinar preparacion, subida, caida y aterrizaje.
    // Sigue el salto real de PlayerMovement y envia al Animator el punto de cada clip
    // que debe mostrar. Tambien filtra pequeños desniveles al caminar.
    private void UpdateJumpAnimation()
    {
        if (movement.IsGrounded)
        {
            unsupportedTime = 0f;
            lastSupportedHeight = body.position.y;
        }
        else
        {
            unsupportedTime += Time.deltaTime;
        }

        // Una caida sin pulsar salto debe superar tanto el tiempo sin apoyo como
        // la distancia minima: un pequeño escalon no deberia activar la pose de caida.
        bool confirmedDrop = !movement.IsGrounded &&
            unsupportedTime >= fallAnimationDelay &&
            lastSupportedHeight - body.position.y >= minimumFallDistance;

        // Un numero de salto nuevo indica que PlayerMovement acepto otra peticion.
        if (observedJumpSequence != movement.JumpSequence)
        {
            observedJumpSequence = movement.JumpSequence;
            jumpAnimationActive = true;
            fallAnimationActive = false;
            jumpStartTime = 0f;
            jumpFallTime = 0f;
            animator.ResetTrigger(JumpId);
            animator.SetTrigger(JumpId);
        }

        if (jumpAnimationActive && !fallAnimationActive &&
            !movement.IsPreparingJump && !movement.HasLaunchedJump)
        {
            // Si se cancelo la preparacion, se cancela su animacion de salto.
            // Una caida real aun puede activar Falling mediante los filtros.
            jumpAnimationActive = false;
            jumpStartTime = 0f;
            animator.ResetTrigger(JumpId);
        }

        if (movement.IsPreparingJump)
        {
            jumpStartTime = takeoffNormalizedTime * movement.JumpPreparationProgress;
        }
        else if (jumpAnimationActive && !fallAnimationActive && movement.VerticalVelocity > 0f)
        {
            jumpStartTime = Mathf.Lerp(takeoffNormalizedTime, 1f, movement.JumpAscentProgress);
        }

        if (!fallAnimationActive && !movement.IsPreparingJump &&
            movement.VerticalVelocity <= 0f && (jumpAnimationActive || confirmedDrop))
        {
            // Un salto solicitado pasa a caida al dejar de subir. Una caida al
            // caminar necesita superar los filtros de tiempo y distancia.
            jumpFallTime = 0f;
            jumpAnimationActive = true;
            fallAnimationActive = true;
            jumpStartTime = 1f;
        }

        if (fallAnimationActive)
        {
            // En el aire mantiene una pose previa al apoyo; al tocar suelo
            // permite completar la animacion de aterrizaje.
            float limit = movement.IsGrounded ? 1f : landingHoldNormalizedTime;
            jumpFallTime = Mathf.MoveTowards(jumpFallTime, limit, Time.deltaTime / fallClipDuration);
            if (movement.IsGrounded &&
                (jumpFallTime >= 1f || movement.MovementVelocity.sqrMagnitude > 0.01f))
            {
                // Si ya se esta moviendo al aterrizar, vuelve directamente
                // a caminar/correr para evitar deslizarse con la pose de reposo.
                jumpAnimationActive = false;
                fallAnimationActive = false;
            }
        }

        animator.SetFloat(JumpStartTimeId, jumpStartTime);
        animator.SetFloat(JumpFallTimeId, jumpFallTime);
        animator.SetBool(JumpingId, jumpAnimationActive);
        animator.SetBool(FallingId, fallAnimationActive);
        animator.SetBool(GroundedId, movement.IsGrounded);
        animator.SetBool(WallGrabbingId, movement.IsSlidingOnWall);
    }

    // Update la llama para enviar velocidad y sprint al Animator. Al detenerse,
    // marca velocidad cero de inmediato; al avanzar, suaviza los cambios.
    // Ajusta tambien el ritmo de las piernas durante un ataque en movimiento.
    private void UpdateMovementAnimation()
    {
        // El avance del propio golpe no debe activar por si solo la animacion de caminar.
        Vector3 velocity = movement.MovementVelocity;
        float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        animator.SetBool(SprintingId, movement.SprintRequested);
        animator.SetFloat(LocomotionRateId, playerAttack.LocomotionAnimationRate);

        if (horizontalSpeed <= 0.1f)
        {
            // Detenerse debe abandonar caminar o correr sin retraso.
            animator.SetFloat(SpeedId, 0f);
        }
        else
        {
            animator.SetFloat(SpeedId, horizontalSpeed, dampTime, Time.deltaTime);
        }
    }
}
