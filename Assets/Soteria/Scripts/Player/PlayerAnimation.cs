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
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int JumpingId = Animator.StringToHash("Jumping");
    private static readonly int FallingId = Animator.StringToHash("Falling");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int JumpStartTimeId = Animator.StringToHash("JumpStartTime");
    private static readonly int JumpFallTimeId = Animator.StringToHash("JumpFallTime");
    private PlayerMovement movement;
    private PlayerAttack playerAttack;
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

    // Cada frame actualiza por separado las animaciones de caminar/correr y de salto.
    private void Update()
    {
        UpdateMovementAnimation();
        UpdateJumpAnimation();
    }

    // Update la llama para coordinar preparacion, subida, caida y aterrizaje.
    // Sigue el salto real de PlayerMovement y envia al Animator el punto de cada clip
    // que debe mostrar. Tambien filtra pequeños desniveles al caminar.
    private void UpdateJumpAnimation()
    {
        if (movement == null)
        {
            return;
        }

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
    }

    // Update la llama para enviar velocidad y sprint al Animator. Al detenerse,
    // marca velocidad cero de inmediato; al avanzar, suaviza los cambios.
    // Ajusta tambien el ritmo de las piernas durante un ataque en movimiento.
    private void UpdateMovementAnimation()
    {
        // El avance del propio golpe no debe activar por si solo la animacion de caminar.
        Vector3 velocity = movement != null ? movement.MovementVelocity : body.linearVelocity;
        float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        animator.SetBool(SprintingId, movement != null && movement.SprintRequested);
        animator.SetFloat(LocomotionRateId, playerAttack != null ? playerAttack.LocomotionAnimationRate : 1f);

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
