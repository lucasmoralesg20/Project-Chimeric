using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

// Recibe los controles e inicia y termina los ataques de la Quimera.
// Los archivos PlayerAttack.*.cs forman parte de este mismo componente.
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public partial class PlayerAttack : MonoBehaviour
{
    public enum AttackStep { None, Light1, Light2, Light3, Heavy1, Heavy2, Heavy3 }

    [Header("Referencias")]
    [SerializeField] private PlayerInput playerInput;
    public PlayerDestructionPoints playerPoints;
    public PlayerHealth playerHealth;

    [Header("Stamina")]
    [FormerlySerializedAs("staminaCost")]
    [SerializeField, Min(0f)] private float heavyStaminaCost = 10f;
    [SerializeField, Min(0f)] private float lightStaminaCost = 5f;

    [Header("Control durante el ataque")]
    [Tooltip("Fracción de la velocidad de movimiento por input mientras dura el ataque.")]
    [SerializeField, Range(0f, 1f)] private float movementSpeedMultiplier = 0.15f;
    [Tooltip("Fracción de la velocidad normal de giro mientras dura el ataque.")]
    [SerializeField, Range(0f, 1f)] private float rotationSpeedMultiplier = 0.2f;

    [Header("Ataque en movimiento")]
    [SerializeField, Range(0f, 1f)] private float movingAttackSpeedMultiplier = 0.8f;
    [SerializeField, Range(0f, 1f)] private float movingAttackRotationMultiplier = 0.6f;

    private Animator animator;
    private InputAction lightAttackAction;
    private InputAction heavyAttackAction;
    private PlayerMovement movement;
    private PlayerStamina stamina;
    private PlayerAerialCombat aerialCombat;
    private bool movingAttack;
    private bool aerialLightAttack;
    private AttackStep currentAttack;

    public AttackStep CurrentAttack => currentAttack;
    public bool IsAttacking => currentAttack != AttackStep.None;
    public bool IsMovingAttack => IsAttacking && movingAttack;
    public bool IsAerialLightAttack => IsAttacking && aerialLightAttack;

    public float MovementSpeedMultiplier => IsMovingAttack
        ? movingAttackSpeedMultiplier : movementSpeedMultiplier;
    public float RotationSpeedMultiplier => IsMovingAttack
        ? movingAttackRotationMultiplier : rotationSpeedMultiplier;
    public float LocomotionAnimationRate => IsMovingAttack ? movingAttackSpeedMultiplier : 1f;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        upperBodyLayer = animator.GetLayerIndex(UpperBodyLayerName);
        movement = GetComponentInParent<PlayerMovement>();
        stamina = GetComponentInParent<PlayerStamina>();
        aerialCombat = GetComponent<PlayerAerialCombat>();
        // El prefab del modelo recibe PlayerInput de la Quimera que lo contiene.
        if (playerInput == null)
        {
            playerInput = GetComponentInParent<PlayerInput>();
        }

        if (playerInput == null)
        {
            Debug.LogError("PlayerAttack necesita el PlayerInput de la Quimera.", this);
            enabled = false;
            return;
        }
        if (!HasValidAttackSetup())
        {
            enabled = false;
            return;
        }

        lightAttackAction = playerInput.actions.FindAction("Player/Attack", throwIfNotFound: true);
        heavyAttackAction = playerInput.actions.FindAction("Player/HeavyAttack", throwIfNotFound: true);

        damageSource = movement.transform;
        initialPlayerScale = Mathf.Max(0.001f, Mathf.Abs(damageSource.lossyScale.y));

        if (playerPoints == null)
        {
            playerPoints = GetComponentInParent<PlayerDestructionPoints>();
        }
        if (playerHealth == null)
        {
            playerHealth = GetComponentInParent<PlayerHealth>();
        }

        DisableHandColliders();
    }

    private void OnEnable()
    {
        DisableHandColliders();
        attackStateEntered = false;
        movingAttack = false;
        aerialLightAttack = false;
        currentAttack = AttackStep.None;
        queuedAttack = default;
        lastComboAttack = AttackStep.None;
        handHitTargets.Clear();
        if (upperBodyLayer >= 0)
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

        if (lightAttackAction.WasPressedThisFrame())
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
            aerialCombat.IsGroundPounding || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null)
        {
            return false;
        }

        bool inAir = movement.IsJumping;
        if (inAir && !aerialCombat.CanAttackInAir)
        {
            return false;
        }

        if (inAir && heavy)
        {
            if (!aerialCombat.TryStartGroundPound(stamina, heavyStaminaCost))
            {
                return false;
            }

            FinishAttack(blendOutUpperBody: true);
            return true;
        }

        if (IsAttacking)
        {
            return TryQueueAttack(heavy, inAir);
        }

        return !IsAttackStateActive() && StartComboOrFirstAttack(heavy, inAir);
    }

    private bool StartAttack(AttackStep step, float blendSeconds)
    {
        bool inAir = movement.IsJumping;
        bool hasUpperState = upperBodyLayer >= 0 && animator.HasState(upperBodyLayer, StateId(step, upperBody: true));
        if (inAir && (!CanUseInAir(step) || !aerialCombat.CanAttackInAir || !hasUpperState))
        {
            return false;
        }

        float cost = IsLight(step) ? lightStaminaCost : heavyStaminaCost;
        if (!animator.HasState(0, StateId(step)) || !stamina.TrySpendUpTo(cost))
        {
            return false;
        }

        DisableHandColliders();
        handHitTargets.Clear();
        areaEventUsed = false;
        currentAttack = step;
        queuedAttack = default;
        lastComboAttack = AttackStep.None;
        aerialLightAttack = inAir;
        movingAttack = hasUpperState && (aerialLightAttack || movement.HasMovementInput);
        attackStateEntered = false;
        attackStartDeadline = Time.time + AttackStartTimeout;
        animator.SetBool(MovingAttackId, movingAttack);

        if (aerialLightAttack)
        {
            aerialCombat.DroneAssist.BeginAttack(movement.GetComponent<CapsuleCollider>(), damageLayers,
                secondLight: step == AttackStep.Light2);
        }

        PlayAttackAnimation(step, blendSeconds);
        AudioManager.PlaySfx("QuimeraGrunt", damageSource.position);
        return true;
    }

    private void FinishAttack(bool allowLateCombo = false, bool blendOutUpperBody = false)
    {
        if (aerialCombat != null)
        {
            aerialCombat.DroneAssist.Clear();
        }

        lastComboAttack = allowLateCombo ? currentAttack : AttackStep.None;
        comboInputDeadline = Time.time + comboInputGraceSeconds;
        DisableHandColliders();
        attackStateEntered = false;
        movingAttack = false;
        aerialLightAttack = false;
        currentAttack = AttackStep.None;
        queuedAttack = default;

        FinishAttackAnimation(blendOutUpperBody);
    }

    private void OnDisable()
    {
        FinishAttack();
    }
}
