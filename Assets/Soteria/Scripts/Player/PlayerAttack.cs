using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Gestiona el ataque del jugador: inicio, animacion, manos que pueden golpear y daño.
// AttackHitbox comunica los contactos y los eventos del clip abren o cierran las manos.
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class PlayerAttack : MonoBehaviour
{
    public enum AttackStep { None, Light1, Light2, Light3, Heavy1, Heavy2, Heavy3 }

    [Serializable]
    private class ComboTiming
    {
        [Tooltip("Desde qué punto del golpe actual se acepta el siguiente clic. 0,25 equivale al 25 %.")]
        [Range(0f, 1f)] public float inputStart;
        [Tooltip("Cuándo se puede iniciar el siguiente golpe. Debe quedar después del último impacto.")]
        [Range(0f, 1f)] public float transitionStart;
        [Tooltip("Segundos que tarda el Animator en mezclar las dos poses.")]
        [Min(0.01f)] public float blendSeconds;

        public ComboTiming(float inputStart, float transitionStart, float blendSeconds)
        {
            this.inputStart = inputStart;
            this.transitionStart = transitionStart;
            this.blendSeconds = blendSeconds;
        }
    }

    [Header("Referencias")]
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Collider leftHandCollider;
    [SerializeField] private Collider rightHandCollider;

    [Header("Dano por golpe")]
    [Tooltip("Daño por impacto del ataque pesado.")]
    [SerializeField, Min(0f)] private float damage = 10f;
    [SerializeField, Min(0f)] private float lightDamage = 6f;
    [SerializeField, Min(0f)] private float dashDamage = 5f;
    [Tooltip("Multiplica la distancia de empuje al golpear con el dash.")]
    [SerializeField, Min(0f)] private float dashKnockbackMultiplier = 1.25f;
    [Tooltip("Parte del empuje del dash dirigida hacia el lado del enemigo para abrir camino.")]
    [SerializeField, Range(0f, 1f)] private float dashSidewaysBias = 0.75f;
    [SerializeField] private LayerMask damageLayers = 1;

    [Header("Impacto en área")]
    [SerializeField] private AreaImpactProfile light3AreaImpact;
    [SerializeField] private AreaImpactProfile heavy3AreaImpact;

    [Header("Stamina")]
    [Tooltip("Coste del ataque pesado.")]
    [SerializeField, Min(0f)] private float staminaCost = 10f;
    [SerializeField, Min(0f)] private float lightStaminaCost = 5f;

    [Header("Combos")]
    [SerializeField, InspectorName("Light 1 → Light 2")]
    private ComboTiming light1ToLight2 = new ComboTiming(0.15f, 0.74f, 0.16f);
    [SerializeField, InspectorName("Light 2 → Light 3")]
    private ComboTiming light2ToLight3 = new ComboTiming(0.28f, 0.74f, 0.12f);
    [SerializeField, InspectorName("Light 3 → Heavy 3")]
    private ComboTiming light3ToHeavy3 = new ComboTiming(0.24f, 0.60f, 0.20f);
    [SerializeField, InspectorName("Heavy 1 → Heavy 2")]
    private ComboTiming heavy1ToHeavy2 = new ComboTiming(0.40f, 0.74f, 0.18f);
    [Tooltip("Tiempo adicional para encadenar después de completar el retorno a locomoción.")]
    [SerializeField, Min(0f)] private float comboInputGraceSeconds = 0.12f;
    [SerializeField, Min(0.01f)] private float lightEntryBlendSeconds = 0.09f;

    [Header("Control durante el ataque")]
    [Tooltip("Fraccion de la velocidad base de movimiento. No modifica el root motion.")]
    [SerializeField, Range(0f, 1f)] private float movementSpeedMultiplier = 0.15f;
    [Tooltip("Fraccion de la velocidad normal de giro mientras dura el ataque.")]
    [SerializeField, Range(0f, 1f)] private float rotationSpeedMultiplier = 0.2f;

    [Header("Ataque en movimiento")]
    [SerializeField, Range(0f, 1f)] private float movingAttackSpeedMultiplier = 0.8f;
    [SerializeField, Range(0f, 1f)] private float movingAttackRotationMultiplier = 0.6f;
    [SerializeField, Min(0.01f)] private float upperBodyBlendDuration = 0.08f;

    private static readonly int AttackTriggerId = Animator.StringToHash("Attack");
    private static readonly int AttackTagId = Animator.StringToHash("Attack");
    private static readonly int JumpTagId = Animator.StringToHash("Jump");
    private static readonly int MovingAttackId = Animator.StringToHash("MovingAttack");
    private static readonly int SprintingId = Animator.StringToHash("Sprinting");
    private static readonly int LocomotionRateId = Animator.StringToHash("LocomotionRate");
    private static readonly int AttackPlaybackRateId = Animator.StringToHash("AttackPlaybackRate");
    private static readonly int UpperIdleStateId = Animator.StringToHash("Upper Body Attack.Empty");
    private static readonly int IdleStateId = Animator.StringToHash("Base Layer.Idle");
    private static readonly int WalkStateId = Animator.StringToHash("Base Layer.Walk");
    private static readonly int SprintStateId = Animator.StringToHash("Base Layer.Sprint");
    private const string UpperBodyLayerName = "Upper Body Attack";
    private const float AttackStartTimeout = 1f;

    private Animator animator;
    private InputAction attackAction;
    private InputAction heavyAttackAction;
    private PlayerMovement movement;
    private PlayerStamina stamina;
    private PlayerAerialCombat aerialCombat;
    private bool isAttacking;
    private bool attackStateEntered;
    private bool movingAttack;
    private bool aerialLightAttack;
    private AttackStep currentAttack;
    // Se guarda un solo clic con los tiempos del enlace que lo aceptó.
    private (AttackStep step, ComboTiming timing) queuedAttack;
    private AttackStep lastComboAttack;
    private float comboInputDeadline;
    private int upperBodyLayer = -1;
    private float attackStartDeadline;
    private Transform damageSource;
    private float initialPlayerScale;
    private bool areaEventUsed;
    private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
    private readonly HashSet<IDamageable> dashHitTargets = new HashSet<IDamageable>();

    private int AttackLayer => movingAttack ? upperBodyLayer : 0;
    private int CurrentAttackStateId => StateId(currentAttack, movingAttack);

    public PlayerDestructionPoints playerPoints;
    public PlayerHealth playerHealth;
    public AttackStep CurrentAttack => currentAttack;
    public bool IsAttacking => isAttacking;
    public bool IsMovingAttack => isAttacking && movingAttack;
    public bool IsAerialLightAttack => isAttacking && aerialLightAttack;
    // Identifica cada ventana de daño de las manos o impacto en área.
    // PlayerFeedback lo usa para no repetir sonido y sacudida por cada objeto tocado.
    public int HitWindowSequence { get; private set; }
    public float MovementSpeedMultiplier => IsMovingAttack
        ? movingAttackSpeedMultiplier : movementSpeedMultiplier;
    public float RotationSpeedMultiplier => IsMovingAttack
        ? movingAttackRotationMultiplier : rotationSpeedMultiplier;
    public float LocomotionAnimationRate => IsMovingAttack ? movingAttackSpeedMultiplier : 1f;

    // Avisa si el objetivo aceptó daño en vida o escudo. El bool solo se activa para la mano derecha.
    public event Action<DamageInfo, DamageResult, bool> HitConfirmed;

    // Unity lo llama al cargar el componente. Busca Animator, movimiento, stamina
    // y control de ataque. Si faltan estados de animacion o colliders, muestra el
    // error y se deshabilita para evitar un ataque configurado a medias.
    private void Awake()
    {
        animator = GetComponent<Animator>();
        upperBodyLayer = animator.GetLayerIndex(UpperBodyLayerName);
        movement = GetComponentInParent<PlayerMovement>();
        stamina = GetComponentInParent<PlayerStamina>();
        aerialCombat = GetComponent<PlayerAerialCombat>();
        damageSource = movement != null ? movement.transform : transform.root;
        initialPlayerScale = Mathf.Max(0.001f, Mathf.Abs(damageSource.lossyScale.y));

        if (playerPoints == null)
        {
            playerPoints = GetComponentInParent<PlayerDestructionPoints>();
        }
        if (playerHealth == null)
        {
            playerHealth = GetComponentInParent<PlayerHealth>();
        }

        if (playerInput == null)
        {
            playerInput = GetComponentInParent<PlayerInput>();
        }

        attackAction = playerInput != null && playerInput.actions != null
            ? playerInput.actions.FindAction("Player/Attack")
            : null;
        heavyAttackAction = playerInput != null && playerInput.actions != null
            ? playerInput.actions.FindAction("Player/HeavyAttack")
            : null;

        if (!HasValidSetup())
        {
            enabled = false;
            return;
        }

        DisableHandColliders();
    }

    // Al habilitarse, deja el ataque en reposo: manos sin daño, registro vacio
    // y capa de ataque del torso sin peso, es decir, sin influir en la pose.
    private void OnEnable()
    {
        DisableHandColliders();
        isAttacking = false;
        attackStateEntered = false;
        movingAttack = false;
        aerialLightAttack = false;
        currentAttack = AttackStep.None;
        queuedAttack = default;
        lastComboAttack = AttackStep.None;
        hitTargets.Clear();
        if (animator != null && upperBodyLayer >= 0)
        {
            animator.SetBool(MovingAttackId, false);
            animator.SetLayerWeight(upperBodyLayer, 0f);
        }
    }

    // Lee un clic nuevo. Un botón mantenido no encadena el combo.
    private void Update()
    {
        UpdateAttackState();
        UpdateUpperBodyWeight();

        // PlayerInput gestiona las acciones, igual que en PlayerMovement.
        if (attackAction.WasPressedThisFrame())
        {
            TryAttack();
        }
        else if (heavyAttackAction.WasPressedThisFrame())
        {
            RequestAttack(heavy: true);
        }

        PlayQueuedAttack();
    }

    // Entrada pública del clic izquierdo.
    public bool TryAttack()
    {
        return RequestAttack(heavy: false);
    }

    private bool RequestAttack(bool heavy)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f ||
            (aerialCombat != null && aerialCombat.IsGroundPounding) ||
            animator == null || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null)
        {
            return false;
        }

        bool inAir = movement != null && movement.IsJumping;
        if (inAir)
        {
            if (aerialCombat == null || !aerialCombat.CanAttackInAir)
            {
                return false;
            }

            if (heavy)
            {
                if (!aerialCombat.TryStartGroundPound(stamina, staminaCost))
                {
                    return false;
                }

                FinishAttack(blendOutUpperBody: true);
                return true;
            }
        }

        if (!isAttacking)
        {
            if (IsAttackStateActive())
            {
                return false;
            }

            var lateAttack = GetComboContinuation(lastComboAttack, heavy, inAir);
            if (lateAttack.step != AttackStep.None && Time.time < comboInputDeadline && CanContinueAfterAttack() &&
                animator.HasState(0, StateId(lateAttack.step)))
            {
                return StartAttack(lateAttack.step, lateAttack.timing.blendSeconds);
            }

            return StartAttack(heavy ? AttackStep.Heavy1 : AttackStep.Light1, lightEntryBlendSeconds);
        }

        var next = GetComboContinuation(currentAttack, heavy, inAir);
        if (next.step == AttackStep.None || queuedAttack.step != AttackStep.None ||
            !animator.HasState(0, StateId(next.step)) || !ReadComboProgress(out float progress, out _) ||
            progress < next.timing.inputStart)
        {
            return false;
        }

        queuedAttack = next;
        return true;
    }

    // Cada ruta indica qué golpe sigue y qué tiempos usar en ambas capas del Animator.
    private (AttackStep step, ComboTiming timing) GetComboContinuation(AttackStep source, bool heavy, bool inAir)
    {
        switch (source)
        {
            case AttackStep.Light1 when !heavy:
                return (AttackStep.Light2, light1ToLight2);
            case AttackStep.Light2 when !heavy && !inAir:
                return (AttackStep.Light3, light2ToLight3);
            case AttackStep.Light3 when heavy && !inAir:
                return (AttackStep.Heavy3, light3ToHeavy3);
            case AttackStep.Heavy1 when heavy && !inAir:
                return (AttackStep.Heavy2, heavy1ToHeavy2);
            default:
                return (AttackStep.None, null);
        }
    }

    private bool ReadComboProgress(out float progress, out bool returningToLocomotion)
    {
        int layer = AttackLayer;
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
        progress = state.normalizedTime;
        returningToLocomotion = false;
        if (state.fullPathHash != CurrentAttackStateId)
        {
            return false;
        }

        if (!animator.IsInTransition(layer))
        {
            return true;
        }

        int destination = animator.GetNextAnimatorStateInfo(layer).fullPathHash;
        returningToLocomotion = movingAttack ? destination == UpperIdleStateId : IsLocomotionState(destination);
        return returningToLocomotion;
    }

    private bool CanContinueAfterAttack()
    {
        if (aerialCombat != null && aerialCombat.CanAttackInAir)
        {
            return true;
        }

        if (movement != null && (movement.IsJumping || movement.IsDashing))
        {
            return false;
        }

        AnimatorStateInfo state = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        return IsLocomotionState(state.fullPathHash);
    }

    private static bool IsLocomotionState(int state)
    {
        return state == IdleStateId || state == WalkStateId || state == SprintStateId;
    }

    private void PlayQueuedAttack()
    {
        if (queuedAttack.step == AttackStep.None || Time.timeScale <= 0f ||
            (movement != null && movement.IsJumping &&
                (!IsAerialLight(queuedAttack.step) || aerialCombat == null || !aerialCombat.CanAttackInAir)) ||
            !ReadComboProgress(out float progress, out bool returningToLocomotion) ||
            (!returningToLocomotion && progress < queuedAttack.timing.transitionStart))
        {
            return;
        }

        var next = queuedAttack;
        queuedAttack = default;
        StartAttack(next.step, next.timing.blendSeconds);
    }

    private static int StateId(AttackStep step, bool upperBody = false)
    {
        return Animator.StringToHash((upperBody ? UpperBodyLayerName + "." : "Base Layer.") + step);
    }

    private static bool IsLight(AttackStep step)
    {
        return step == AttackStep.Light1 || step == AttackStep.Light2 || step == AttackStep.Light3;
    }

    private static bool IsAerialLight(AttackStep step)
    {
        return step == AttackStep.Light1 || step == AttackStep.Light2;
    }

    private bool StartAttack(AttackStep step, float blend)
    {
        bool inAir = movement != null && movement.IsJumping;
        bool hasUpperState = upperBodyLayer >= 0 && animator.HasState(upperBodyLayer, StateId(step, upperBody: true));
        if (inAir && (!IsAerialLight(step) || aerialCombat == null || !aerialCombat.CanAttackInAir || !hasUpperState))
        {
            return false;
        }

        float cost = IsLight(step) ? lightStaminaCost : staminaCost;
        if (!animator.HasState(0, StateId(step)) ||
            (stamina != null && !stamina.TrySpendUpTo(cost)))
        {
            return false;
        }

        DisableHandColliders();
        hitTargets.Clear();
        isAttacking = true;
        areaEventUsed = false;
        currentAttack = step;
        queuedAttack = default;
        lastComboAttack = AttackStep.None;
        aerialLightAttack = inAir;
        movingAttack = hasUpperState && (aerialLightAttack || (movement != null && movement.HasMovementInput));
        attackStateEntered = false;
        attackStartDeadline = Time.time + AttackStartTimeout;
        animator.SetBool(MovingAttackId, movingAttack);

        if (aerialLightAttack)
        {
            aerialCombat.DroneAssist.BeginAttack(movement.GetComponent<CapsuleCollider>(), damageLayers);
        }

        if (movingAttack && !aerialLightAttack && IsLayerStateTagged(0, AttackTagId))
        {
            // Si el golpe anterior ocupaba el cuerpo entero, libera las piernas al encadenar.
            int locomotion = animator.GetBool(SprintingId) ? SprintStateId : WalkStateId;
            animator.CrossFadeInFixedTime(locomotion, blend, 0, 0f);
        }

        if (step == AttackStep.Heavy1)
        {
            animator.ResetTrigger(AttackTriggerId);
            animator.SetTrigger(AttackTriggerId);
        }
        else
        {
            animator.CrossFadeInFixedTime(CurrentAttackStateId, blend, AttackLayer, 0f);
        }
        return true;
    }

    // Update la llama para seguir el ataque dentro del Animator. Lo termina cuando
    // sale de su estado, se desactiva la animacion o pasa el plazo sin llegar a entrar.
    // Tambien cancela el golpe en movimiento si comienza una animacion de salto/caida.
    private void UpdateAttackState()
    {
        if (!isAttacking)
        {
            return;
        }

        // La capa base confirma el salto o la caida. En ese caso, el torso deja
        // de atacar para que pueda verse la animacion de cuerpo completo.
        if (!aerialLightAttack && (movingAttack || currentAttack != AttackStep.Heavy1) && IsLayerStateTagged(0, JumpTagId))
        {
            FinishAttack();
            return;
        }

        if (animator.isActiveAndEnabled && IsCurrentAttackStateActive())
        {
            attackStateEntered = true;
        }
        else if (!animator.isActiveAndEnabled || attackStateEntered ||
                 Time.time >= attackStartDeadline)
        {
            bool completed = animator.isActiveAndEnabled && attackStateEntered && CanContinueAfterAttack();
            var bufferedAttack = queuedAttack;
            FinishAttack(completed);
            if (completed && bufferedAttack.step != AttackStep.None)
            {
                StartAttack(bufferedAttack.step, bufferedAttack.timing.blendSeconds);
            }
        }
    }

    private bool IsCurrentAttackStateActive()
    {
        int layer = AttackLayer;
        int expected = CurrentAttackStateId;
        return animator.GetCurrentAnimatorStateInfo(layer).fullPathHash == expected ||
            (animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).fullPathHash == expected);
    }

    // Devuelve true si la capa base o la del torso esta en un estado etiquetado
    // como Attack, o esta entrando en el. Sirve para reconocer ambos tipos de golpe.
    private bool IsAttackStateActive()
    {
        return IsLayerStateTagged(0, AttackTagId) || IsLayerStateTagged(upperBodyLayer, AttackTagId);
    }

    // Comprueba la etiqueta del estado actual de una capa y del siguiente
    // si hay una transicion. Una capa inexistente devuelve false.
    private bool IsLayerStateTagged(int layer, int tag)
    {
        if (layer < 0)
        {
            return false;
        }

        if (animator.GetCurrentAnimatorStateInfo(layer).tagHash == tag)
        {
            return true;
        }

        return animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).tagHash == tag;
    }

    // Update la llama para hacer aparecer o desaparecer suavemente el ataque
    // del torso. Su peso va de 0 (no influye) a 1 (influye por completo),
    // permitiendo que las piernas sigan con su animacion de movimiento.
    private void UpdateUpperBodyWeight()
    {
        if (upperBodyLayer < 0 || !animator.isActiveAndEnabled)
        {
            return;
        }

        bool exiting = animator.IsInTransition(upperBodyLayer) &&
            animator.GetNextAnimatorStateInfo(upperBodyLayer).tagHash != AttackTagId;
        bool showAttack = IsMovingAttack && !exiting && IsLayerStateTagged(upperBodyLayer, AttackTagId);
        float weight = Mathf.MoveTowards(animator.GetLayerWeight(upperBodyLayer), showAttack ? 1f : 0f,
            Time.deltaTime / Mathf.Max(0.01f, upperBodyBlendDuration));
        animator.SetLayerWeight(upperBodyLayer, weight);
    }

    // Cierra los colliders de daño y borra el estado de ataque y su capa del torso.
    // Se usa tanto al terminar normalmente como al cancelar o deshabilitar el ataque.
    private void FinishAttack(bool allowLateCombo = false, bool blendOutUpperBody = false)
    {
        if (aerialCombat != null)
        {
            aerialCombat.DroneAssist.Clear();
        }

        lastComboAttack = allowLateCombo ? currentAttack : AttackStep.None;
        comboInputDeadline = Time.time + comboInputGraceSeconds;
        DisableHandColliders();
        isAttacking = false;
        attackStateEntered = false;
        movingAttack = false;
        aerialLightAttack = false;
        currentAttack = AttackStep.None;
        queuedAttack = default;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.ResetTrigger(AttackTriggerId);
            if (upperBodyLayer >= 0)
            {
                animator.SetBool(MovingAttackId, false);
                if (!blendOutUpperBody)
                {
                    animator.SetLayerWeight(upperBodyLayer, 0f);
                }
            }
        }
    }

    // Un evento del clip llama a esta funcion en el momento en que golpea la mano
    // izquierda. Activa su collider y prepara un nuevo registro de objetivos si toca.
    public void EnableLeftHandCollider()
    {
        if (isActiveAndEnabled && isAttacking && leftHandCollider != null)
        {
            BeginHitWindowIfNeeded();
            leftHandCollider.enabled = true;
        }
    }

    // Un evento del clip cierra el tramo de daño de la mano izquierda.
    // A partir de aqui, tocar un objetivo con esa mano ya no debe dañarlo.
    public void DisableLeftHandCollider()
    {
        if (leftHandCollider != null)
        {
            leftHandCollider.enabled = false;
        }
    }

    // Un evento del clip activa el daño de la mano derecha durante su golpe.
    // Si ambas manos se abren juntas, comparten el mismo registro de objetivos.
    public void EnableRightHandCollider()
    {
        if (isActiveAndEnabled && isAttacking && rightHandCollider != null)
        {
            BeginHitWindowIfNeeded();
            rightHandCollider.enabled = true;
        }
    }

    // Un evento del clip desactiva el daño de la mano derecha al terminar su golpe.
    public void DisableRightHandCollider()
    {
        if (rightHandCollider != null)
        {
            rightHandCollider.enabled = false;
        }
    }

    // Abre a la vez el daño de ambas manos. Puede elegirse desde un evento
    // de animacion para un golpe que utilice las dos manos juntas.
    public void EnableHandColliders()
    {
        EnableLeftHandCollider();
        EnableRightHandCollider();
    }

    // Cierra el daño de las dos manos. Lo usan la preparacion, el final del ataque
    // y los eventos de animacion que necesiten cerrar ambas a la vez.
    public void DisableHandColliders()
    {
        DisableLeftHandCollider();
        DisableRightHandCollider();
    }

    // Empieza un nuevo tramo de golpe solo si las dos manos estaban cerradas.
    // Vaciar hitTargets permite golpear otra vez al mismo objeto con el siguiente
    // puñetazo; mientras una mano siga abierta, no se reinicia el registro.
    private void BeginHitWindowIfNeeded()
    {
        // Golpes separados pueden dañar una vez cada uno. Dos manos abiertas
        // a la vez comparten un golpe y no duplican el daño al mismo objeto.
        if ((leftHandCollider == null || !leftHandCollider.enabled) &&
            (rightHandCollider == null || !rightHandCollider.enabled))
        {
            hitTargets.Clear();
            HitWindowSequence++;
        }
    }

    // Después de animar las manos, permite un contacto cercano con el dron elegido.
    // La colisión normal y la asistida usan el mismo registro de objetivos alcanzados.
    private void LateUpdate()
    {
        if (!IsAerialLightAttack || !aerialCombat.CanAttackInAir || Time.timeScale <= 0f)
        {
            return;
        }

        DroneAttackAssist assist = aerialCombat.DroneAssist;
        if (assist.InReach(rightHandCollider))
        {
            TryDamageTarget(rightHandCollider, assist.Target);
        }
        else if (assist.InReach(leftHandCollider))
        {
            TryDamageTarget(leftHandCollider, assist.Target);
        }
    }

    // AttackHitbox la llama cuando una mano toca algo. Comprueba que sea un objetivo
    // permitido y que aun no haya recibido este golpe, y llama a su TakeDamage.
    // Si el objetivo acepta daño, emite HitConfirmed y devuelve true; si lo rechaza,
    // devuelve false y permite volver a intentarlo durante el mismo tramo de golpe.
    public bool TryDamageTarget(Collider handCollider, Collider other)
    {
        if (!isActiveAndEnabled || !isAttacking || Time.timeScale <= 0f ||
            handCollider == null || !handCollider.enabled ||
            (handCollider != leftHandCollider && handCollider != rightHandCollider) ||
            !CanHit(other, aerialHand: IsAerialLightAttack && movement != null && !movement.IsGrounded))
        {
            return false;
        }

        // Busca la capacidad de recibir daño en el objeto tocado o en sus padres:
        // asi la mano no necesita saber si golpea un enemigo, un banco o un coche.
        IDamageable receiver = other.GetComponentInParent<IDamageable>();
        if (receiver == null || !hitTargets.Add(receiver))
        {
            return false;
        }

        Vector3 direction = other.bounds.center - damageSource.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = damageSource.forward;
        }

        Vector3 point = FindImpactPoint(handCollider.bounds.center, other.bounds, direction.normalized);
        float hitDamage = IsLight(currentAttack) ? lightDamage : damage;
        var hit = new DamageInfo(hitDamage, point, direction, damageSource.gameObject);
        DamageResult result = ApplyHit(receiver, hit);
        if (!result.WasApplied)
        {
            hitTargets.Remove(receiver);
            return false;
        }

        if (IsAerialLightAttack)
        {
            aerialCombat.DroneAssist.ConfirmHit(other, currentAttack == AttackStep.Light1);
        }
        HitConfirmed?.Invoke(hit, result, handCollider == rightHandCollider);
        return true;
    }

    // El marcador indica cuándo pega. El estado que lo disparó identifica el ataque.
    public void AreaImpactEvent(AnimationEvent impactEvent)
    {
        if (!isAttacking || areaEventUsed || impactEvent == null || !impactEvent.isFiredByAnimator ||
            impactEvent.animatorStateInfo.fullPathHash != CurrentAttackStateId)
        {
            return;
        }

        AreaImpactProfile profile = currentAttack switch
        {
            AttackStep.Light3 => light3AreaImpact,
            AttackStep.Heavy3 => heavy3AreaImpact,
            _ => null
        };
        if (profile == null)
        {
            return;
        }

        areaEventUsed = true;
        Vector3 feet = movement != null ? movement.GroundPosition : damageSource.position;
        ApplyAreaImpactFrom(profile, feet);
    }

    public void ApplyAreaImpactFrom(AreaImpactProfile profile, Vector3 anchor)
    {
        if (profile == null || damageSource == null)
        {
            return;
        }

        Vector3 offset = damageSource.rotation * (profile.AnimationOffset * ImpactScale);
        ApplyAreaImpact(profile, anchor + offset);
    }

    // Las habilidades pueden llamar al mismo método indicando un punto del mundo.
    // Devuelve cuántos objetivos aceptaron daño en este impacto.
    public int ApplyAreaImpact(AreaImpactProfile profile, Vector3 center)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Time.timeScale <= 0f || damageSource == null ||
            profile == null || profile.Radius <= 0f || profile.Damage <= 0f ||
            (playerHealth != null && playerHealth.IsDead))
        {
            return 0;
        }

        float scale = ImpactScale;
        if (profile.EffectPrefab != null)
        {
            GameObject effect = Instantiate(profile.EffectPrefab, center, damageSource.rotation);
            effect.transform.localScale *= scale;
            Destroy(effect, profile.EffectLifetime);
        }

        Collider[] colliders = Physics.OverlapSphere(center, profile.Radius * scale,
            damageLayers, QueryTriggerInteraction.Ignore);
        var damagedTargets = new HashSet<IDamageable>();
        int hitCount = 0;
        HitWindowSequence++;

        foreach (Collider collider in colliders)
        {
            if (!CanHit(collider))
            {
                continue;
            }

            IDamageable target = collider.GetComponentInParent<IDamageable>();
            if (target == null || !damagedTargets.Add(target))
            {
                continue;
            }

            // El empuje sale del centro de la esfera. El punto en el objetivo
            // permite que los efectos de impacto aparezcan donde recibió el daño.
            Vector3 direction = collider.bounds.center - center;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = damageSource.forward;
            }

            var hit = new DamageInfo(profile.Damage, collider.bounds.ClosestPoint(center),
                direction, damageSource.gameObject, profile.KnockbackMultiplier);
            DamageResult result = ApplyHit(target, hit);
            if (result.WasApplied)
            {
                hitCount++;
                HitConfirmed?.Invoke(hit, result, false);
            }
        }

        return hitCount;
    }

    // Como la cámara, mide cuánto ha crecido el jugador desde el inicio de la partida.
    private float ImpactScale => Mathf.Abs(damageSource.lossyScale.y) / initialPlayerScale;

    public void BeginDashDamage()
    {
        dashHitTargets.Clear();
    }

    // Los contactos fisicos pueden repetirse mientras se mantiene el choque.
    // Cada objetivo puede aceptar un solo golpe durante este dash.
    public void TryDamageDashContact(Collision collision, Vector3 dashDirection)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || dashDamage <= 0f ||
            collision.contactCount == 0)
        {
            return;
        }

        Collider other = collision.collider;
        if (!CanHit(other))
        {
            return;
        }

        IDamageable receiver = other.GetComponentInParent<IDamageable>();
        if (receiver == null || !dashHitTargets.Add(receiver))
        {
            return;
        }

        Vector3 point = collision.GetContact(0).point;
        Vector3 pushDirection = GetDashPushDirection(other, dashDirection);
        var hit = new DamageInfo(dashDamage, point, pushDirection, damageSource.gameObject,
            dashKnockbackMultiplier, isDash: true);
        if (!ApplyHit(receiver, hit).WasApplied)
        {
            dashHitTargets.Remove(receiver);
        }
    }

    // Empuja hacia el lado que ocupa el objetivo respecto de la trayectoria.
    // Conserva algo de avance, pero evita arrastrarlo siempre delante del jugador.
    private Vector3 GetDashPushDirection(Collider other, Vector3 forward)
    {
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = damageSource.forward;
            forward.y = 0f;
        }
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float side = Vector3.Dot(other.bounds.center - damageSource.position, right);
        Vector3 outward = right * (side < 0f ? -1f : 1f);
        Vector3 preferred = Vector3.Lerp(forward, outward, dashSidewaysBias).normalized;

        // Junto a una pared o un borde, aparta al enemigo hacia el lado libre.
        // El NavMesh seguira limitando el desplazamiento si ambos lados se cierran.
        var agent = other.GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            Collider body = damageSource.GetComponent<Collider>();
            float bodyRadius = body != null
                ? Mathf.Max(body.bounds.extents.x, body.bounds.extents.z) : 1f;
            float clearance = bodyRadius + agent.radius + 0.25f;
            Vector3 alternate = Vector3.Lerp(forward, -outward, dashSidewaysBias).normalized;
            float preferredSpace = agent.Raycast(agent.nextPosition + preferred * clearance,
                out UnityEngine.AI.NavMeshHit preferredEdge)
                ? Vector3.Distance(agent.nextPosition, preferredEdge.position) : clearance;
            float alternateSpace = agent.Raycast(agent.nextPosition + alternate * clearance,
                out UnityEngine.AI.NavMeshHit alternateEdge)
                ? Vector3.Distance(agent.nextPosition, alternateEdge.position) : clearance;
            if (preferredSpace < clearance && alternateSpace > preferredSpace)
            {
                return alternate;
            }
        }
        return preferred;
    }

    private bool CanHit(Collider other, bool aerialHand = false)
    {
        if (other == null || !other.enabled || (damageLayers.value & (1 << other.gameObject.layer)) == 0 ||
            other.transform.IsChildOf(damageSource))
        {
            return false;
        }

        // Al crecer, un ataque desde el suelo o su área podrían alcanzar al dron.
        // Solo las manos de Light 1 y 2 en el aire pueden dañarlo.
        return aerialHand || other.GetComponentInParent<DroneBody>() == null;
    }

    private DamageResult ApplyHit(IDamageable receiver, DamageInfo hit)
    {
        DamageResult result = receiver.TakeDamage(hit);
        if (result.WasApplied && result.Destroyed)
        {
            if (receiver is EnemyHealth enemy)
            {
                if (playerPoints != null)
                {
                    playerPoints.AddPoints(3, "eliminar " + enemy.name);
                }
            }
            else if (receiver is DestructibleObject destructible)
            {
                if (playerPoints != null)
                {
                    playerPoints.AddPoints(1, "destruir " + destructible.name);
                }
                if (playerHealth != null)
                {
                    playerHealth.HealOnDestruction();
                }
            }
        }

        return result;
    }

    // Calcula un punto en la superficie de la caja que envuelve al objetivo.
    // TryDamageTarget lo usa para colocar las particulas del impacto cerca
    // del contacto, en lugar de dentro del objeto cuando la mano ya lo atraviesa.
    private static Vector3 FindImpactPoint(Vector3 handCenter, Bounds targetBounds, Vector3 direction)
    {
        // La mano puede estar dentro del objeto. Busca la cara de entrada sobre
        // sus limites; este calculo tambien sirve para colliders no convexos.
        Vector3 clamped = targetBounds.ClosestPoint(handCenter);
        float reach = targetBounds.size.magnitude + 0.1f;
        var ray = new Ray(clamped - direction * reach, direction);
        return targetBounds.IntersectRay(ray, out float distance)
            ? ray.GetPoint(distance) : clamped;
    }

    // Unity lo llama al deshabilitar el componente y cancela cualquier golpe activo.
    private void OnDisable()
    {
        FinishAttack();
    }

    // Awake la usa para comprobar los enlaces que necesita este sistema:
    // accion de entrada, parametros y estados del Animator y dos manos tipo trigger.
    // Devuelve false y explica el problema en Console si falta alguno.
    private bool HasValidSetup()
    {
        bool hasTrigger = false;
        bool hasMovingAttack = false;
        bool hasLocomotionRate = false;
        bool hasAttackPlaybackRate = false;
        if (animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == AttackTriggerId &&
                    parameter.type == AnimatorControllerParameterType.Trigger)
                {
                    hasTrigger = true;
                }
                hasMovingAttack |= parameter.nameHash == MovingAttackId && parameter.type == AnimatorControllerParameterType.Bool;
                hasLocomotionRate |= parameter.nameHash == LocomotionRateId && parameter.type == AnimatorControllerParameterType.Float;
                hasAttackPlaybackRate |= parameter.nameHash == AttackPlaybackRateId && parameter.type == AnimatorControllerParameterType.Float;
            }
        }

        if (attackAction == null || heavyAttackAction == null || !hasTrigger || !hasMovingAttack ||
            !hasLocomotionRate || !hasAttackPlaybackRate ||
            !animator.HasState(0, StateId(AttackStep.Light1)) ||
            !animator.HasState(0, StateId(AttackStep.Light2)) ||
            !animator.HasState(0, StateId(AttackStep.Light3)) ||
            !animator.HasState(0, StateId(AttackStep.Heavy1)) ||
            upperBodyLayer < 0 || !animator.HasState(upperBodyLayer, StateId(AttackStep.Heavy1, upperBody: true)) ||
            leftHandCollider == null || rightHandCollider == null ||
            leftHandCollider == rightHandCollider ||
            !leftHandCollider.isTrigger || !rightHandCollider.isTrigger)
        {
            Debug.LogError(
                "PlayerAttack necesita Attack y HeavyAttack en PlayerControls. Revisa Light1, Light2, Light3, " +
                "Heavy1 en ambas capas, los parámetros del Animator y los dos colliders de manos.", this);
            return false;
        }

        return true;
    }
}
