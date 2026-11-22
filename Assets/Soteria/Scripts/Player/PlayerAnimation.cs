using UnityEngine;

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
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int JumpingId = Animator.StringToHash("Jumping");
    private static readonly int FallingId = Animator.StringToHash("Falling");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int JumpStartTimeId = Animator.StringToHash("JumpStartTime");
    private static readonly int JumpFallTimeId = Animator.StringToHash("JumpFallTime");
    private PlayerMovement movement;
    private int observedJumpSequence;
    private bool jumpAnimationActive;
    private bool fallAnimationActive;
    private float jumpStartTime;
    private float jumpFallTime;
    private float unsupportedTime;
    private float lastSupportedHeight;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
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

    private void Update()
    {
        UpdateMovementAnimation();
        UpdateJumpAnimation();
    }

    private void UpdateJumpAnimation()
    {
        if (movement == null)
        {
            return;
        }

        if (movement.IsGrounded || movement.IsPreparingJump)
        {
            unsupportedTime = 0f;
            lastSupportedHeight = body.position.y;
        }
        else
        {
            unsupportedTime += Time.deltaTime;
        }

        bool confirmedDrop = !movement.IsGrounded &&
            unsupportedTime >= fallAnimationDelay &&
            lastSupportedHeight - body.position.y >= minimumFallDistance;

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
            // Intentional jumps switch at the apex. Walking off a ledge must first
            // exceed both filters so brief ground-check gaps do not raise the arms.
            jumpFallTime = 0f;
            jumpAnimationActive = true;
            fallAnimationActive = true;
            jumpStartTime = 1f;
        }

        if (fallAnimationActive)
        {
            float limit = movement.IsGrounded ? 1f : landingHoldNormalizedTime;
            jumpFallTime = Mathf.MoveTowards(jumpFallTime, limit, Time.deltaTime / fallClipDuration);
            if (movement.IsGrounded &&
                (jumpFallTime >= 1f || movement.MovementVelocity.sqrMagnitude > 0.01f))
            {
                // Moving on landing blends straight into locomotion instead of sliding
                // across the ground during the stationary recovery pose.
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

    private void UpdateMovementAnimation()
    {
        // A lunge belongs to Attack; it must not request Walk by itself.
        Vector3 velocity = movement != null ? movement.MovementVelocity : body.linearVelocity;
        float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        animator.SetBool(SprintingId, movement != null && movement.SprintRequested);

        if (horizontalSpeed <= 0.1f)
        {
            // Stopping must release locomotion immediately, including from Sprint.
            animator.SetFloat(SpeedId, 0f);
        }
        else
        {
            animator.SetFloat(SpeedId, horizontalSpeed, dampTime, Time.deltaTime);
        }
    }
}
