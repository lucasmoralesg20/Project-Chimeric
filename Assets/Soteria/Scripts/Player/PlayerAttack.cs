using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class PlayerAttack : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Collider leftHandCollider;
    [SerializeField] private Collider rightHandCollider;

    [Header("Control durante el ataque")]
    [Tooltip("Fraccion de la velocidad base de movimiento. No modifica el root motion.")]
    [SerializeField, Range(0f, 1f)] private float movementSpeedMultiplier = 0.15f;
    [Tooltip("Fraccion de la velocidad normal de giro mientras dura el ataque.")]
    [SerializeField, Range(0f, 1f)] private float rotationSpeedMultiplier = 0.2f;

    private static readonly int AttackTriggerId = Animator.StringToHash("Attack");
    private static readonly int AttackStateId = Animator.StringToHash("Base Layer.Attack");
    private static readonly int AttackTagId = Animator.StringToHash("Attack");
    private const float AttackStartTimeout = 1f;

    private Animator animator;
    private InputAction attackAction;
    private PlayerMovement movement;
    private bool isAttacking;
    private bool attackStateEntered;
    private float attackStartDeadline;

    public bool IsAttacking => isAttacking;
    public float MovementSpeedMultiplier => movementSpeedMultiplier;
    public float RotationSpeedMultiplier => rotationSpeedMultiplier;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        movement = GetComponentInParent<PlayerMovement>();

        if (playerInput == null)
        {
            playerInput = GetComponentInParent<PlayerInput>();
        }

        attackAction = playerInput != null && playerInput.actions != null
            ? playerInput.actions.FindAction("Player/Attack")
            : null;

        if (!HasValidSetup())
        {
            enabled = false;
            return;
        }

        DisableHandColliders();
    }

    private void OnEnable()
    {
        DisableHandColliders();
        isAttacking = false;
        attackStateEntered = false;
    }

    private void Update()
    {
        UpdateAttackState();

        // PlayerInput owns the action map, just as it does for PlayerMovement.
        if (attackAction.WasPressedThisFrame())
        {
            TryAttack();
        }
    }

    public bool TryAttack()
    {
        if (!isActiveAndEnabled || isAttacking || Time.timeScale <= 0f ||
            (movement != null && movement.IsJumping) ||
            animator == null || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null || IsAttackStateActive())
        {
            return false;
        }

        DisableHandColliders();
        isAttacking = true;
        attackStateEntered = false;
        attackStartDeadline = Time.time + AttackStartTimeout;
        animator.ResetTrigger(AttackTriggerId);
        animator.SetTrigger(AttackTriggerId);
        return true;
    }

    private void UpdateAttackState()
    {
        if (!isAttacking)
        {
            return;
        }

        if (animator.isActiveAndEnabled && IsAttackStateActive())
        {
            attackStateEntered = true;
        }
        else if (!animator.isActiveAndEnabled || attackStateEntered ||
                 Time.time >= attackStartDeadline)
        {
            FinishAttack();
        }
    }

    private bool IsAttackStateActive()
    {
        if (animator.GetCurrentAnimatorStateInfo(0).tagHash == AttackTagId)
        {
            return true;
        }

        return animator.IsInTransition(0) &&
               animator.GetNextAnimatorStateInfo(0).tagHash == AttackTagId;
    }

    private void FinishAttack()
    {
        DisableHandColliders();
        isAttacking = false;
        attackStateEntered = false;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.ResetTrigger(AttackTriggerId);
        }
    }

    // These public, parameterless methods appear in the Animation Event menu.
    public void EnableLeftHandCollider()
    {
        if (isActiveAndEnabled && isAttacking && leftHandCollider != null)
        {
            leftHandCollider.enabled = true;
        }
    }

    public void DisableLeftHandCollider()
    {
        if (leftHandCollider != null)
        {
            leftHandCollider.enabled = false;
        }
    }

    public void EnableRightHandCollider()
    {
        if (isActiveAndEnabled && isAttacking && rightHandCollider != null)
        {
            rightHandCollider.enabled = true;
        }
    }

    public void DisableRightHandCollider()
    {
        if (rightHandCollider != null)
        {
            rightHandCollider.enabled = false;
        }
    }

    public void EnableHandColliders()
    {
        EnableLeftHandCollider();
        EnableRightHandCollider();
    }

    public void DisableHandColliders()
    {
        DisableLeftHandCollider();
        DisableRightHandCollider();
    }

    private void OnDisable()
    {
        FinishAttack();
    }

    private bool HasValidSetup()
    {
        bool hasTrigger = false;
        if (animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == AttackTriggerId &&
                    parameter.type == AnimatorControllerParameterType.Trigger)
                {
                    hasTrigger = true;
                    break;
                }
            }
        }

        if (attackAction == null || !hasTrigger || !animator.HasState(0, AttackStateId) ||
            leftHandCollider == null || rightHandCollider == null ||
            leftHandCollider == rightHandCollider ||
            !leftHandCollider.isTrigger || !rightHandCollider.isTrigger)
        {
            Debug.LogError(
                "PlayerAttack necesita Player/Attack, el Trigger Attack, el estado " +
                "Base Layer.Attack y dos colliders distintos de manos con Is Trigger.", this);
            return false;
        }

        return true;
    }
}
