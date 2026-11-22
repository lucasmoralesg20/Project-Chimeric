using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 10f;
    [SerializeField] private float sprintSpeed = 16f;
    [SerializeField] private Transform cameraRig;
    [SerializeField] private float rotationSpeed = 540f;
    [SerializeField] private float jumpSpeed = 7f;
    [Tooltip("Preparacion antes del impulso. Debe coincidir con el windup del clip exportado.")]
    [SerializeField, Min(0f)] private float jumpWindupDuration = 0.4f;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayers;
    [SerializeField] private float risingGravityMultiplier = 2.5f;
    [SerializeField] private float fallingGravityMultiplier = 5f;
    [SerializeField] private float dashSpeed = 40f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashCooldown = 0.8f;

    private InputAction jumpAction;
    private bool jumpRequested;
    private Rigidbody body;
    private InputAction moveAction;
    private Vector2 moveInput;
    private InputAction sprintAction;
    private bool sprintHeld;
    private InputAction dashAction;
    private bool dashRequested;
    private Vector3 dashDirection;
    private float dashEndTime;
    private float nextDashTime;
    private PlayerAttack playerAttack;
    private float jumpWindupElapsed;
    private float jumpLaunchSpeed;

    // The Animator uses input movement separately from an attack's root motion.
    public Vector3 MovementVelocity { get; private set; }
    public bool SprintRequested => sprintHeld && moveInput.sqrMagnitude > 0.001f;
    public bool IsGrounded { get; private set; }
    public bool IsPreparingJump { get; private set; }
    public bool IsJumping => IsPreparingJump || !IsGrounded;
    public int JumpSequence { get; private set; }
    public float VerticalVelocity => body.linearVelocity.y;
    public float JumpPreparationProgress => jumpWindupDuration > 0f
        ? Mathf.Clamp01(jumpWindupElapsed / jumpWindupDuration) : 1f;
    public float JumpAscentProgress => jumpLaunchSpeed > 0f
        ? Mathf.Clamp01(1f - Mathf.Max(0f, VerticalVelocity) / jumpLaunchSpeed) : 1f;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        playerAttack = GetComponentInChildren<PlayerAttack>(true);
        IsGrounded = Physics.CheckSphere(groundCheck.position, groundCheckRadius,
            groundLayers, QueryTriggerInteraction.Ignore) && body.linearVelocity.y <= 0.1f;

        PlayerInput playerInput = GetComponent<PlayerInput>();
        moveAction = playerInput.actions.FindAction("Player/Move", true);
        jumpAction = playerInput.actions.FindAction("Player/Jump", true);
        sprintAction = playerInput.actions.FindAction("Player/Sprint", true);
        dashAction = playerInput.actions.FindAction("Player/Dash", true);
    }

    private void Update()
    {
        moveInput = moveAction.ReadValue<Vector2>();
        sprintHeld = sprintAction.IsPressed();
        if (jumpAction.WasPressedThisFrame())
        {
            jumpRequested = true;
        }
        if (dashAction.WasPressedThisFrame())
        {
            dashRequested = true;
        }
    }

    private void FixedUpdate()
    {
        bool isAttacking = playerAttack != null && playerAttack.IsAttacking;

        if (isAttacking)
        {
            // Starting an attack also ends a dash already in progress.
            dashEndTime = Mathf.Min(dashEndTime, Time.time);
        }

        Vector3 moveDirection =
            cameraRig.right * moveInput.x +
            cameraRig.forward * moveInput.y;

        Vector3 velocity = body.linearVelocity;

        bool isGrounded = Physics.CheckSphere(
            groundCheck.position,
            groundCheckRadius,
            groundLayers,
            QueryTriggerInteraction.Ignore
        );
        IsGrounded = isGrounded && velocity.y <= 0.1f;

        if (dashRequested &&
            !isAttacking &&
            !IsPreparingJump &&
            Time.time >= nextDashTime &&
            isGrounded &&
            velocity.y <= 0.1f &&
            moveDirection.sqrMagnitude > 0.001f)
        {
            dashDirection = moveDirection.normalized;

            dashEndTime = Time.time + dashDuration;
            nextDashTime = dashEndTime + dashCooldown;
        }

        dashRequested = false;

        bool isDashing = Time.time < dashEndTime;

        if (isDashing)
        {
            moveDirection = dashDirection;
        }

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(
                moveDirection,
                Vector3.up
            );

            if (isDashing)
            {
                body.MoveRotation(targetRotation);
            }
            else
            {
                Quaternion nextRotation = Quaternion.RotateTowards(
                    body.rotation,
                    targetRotation,
                    rotationSpeed * (isAttacking ? playerAttack.RotationSpeedMultiplier : 1f)
                        * Time.fixedDeltaTime
                );

                body.MoveRotation(nextRotation);
            }
        }

        float currentSpeed = moveSpeed;

        if (sprintHeld && !isAttacking)
        {
            currentSpeed = sprintSpeed;
        }

        if (isDashing)
        {
            currentSpeed = dashSpeed;
        }

        if (isAttacking)
        {
            currentSpeed *= playerAttack.MovementSpeedMultiplier;
        }

        velocity.x = moveDirection.x * currentSpeed;
        velocity.z = moveDirection.z * currentSpeed;
        MovementVelocity = new Vector3(velocity.x, 0f, velocity.z);

        if (jumpRequested &&
            !isDashing &&
            !isAttacking &&
            !IsPreparingJump &&
            isGrounded &&
            velocity.y <= 0.1f)
        {
            IsPreparingJump = true;
            jumpWindupElapsed = 0f;
            JumpSequence++;
        }

        jumpRequested = false;

        if (IsPreparingJump)
        {
            if (!isGrounded || isAttacking)
            {
                IsPreparingJump = false;
            }
            else
            {
                jumpWindupElapsed += Time.fixedDeltaTime;
                if (jumpWindupElapsed + 0.0001f >= jumpWindupDuration)
                {
                    // Physics owns the jump height; the animation follows its progress.
                    velocity.y = jumpSpeed;
                    jumpLaunchSpeed = jumpSpeed;
                    IsGrounded = false;
                    IsPreparingJump = false;
                }
            }
        }

        body.linearVelocity = velocity;

        if (!isGrounded || velocity.y > 0f)
        {
            float gravityMultiplier;

            if (velocity.y > 0f)
            {
                gravityMultiplier = risingGravityMultiplier;
            }
            else
            {
                gravityMultiplier = fallingGravityMultiplier;
            }

            body.AddForce(
                Physics.gravity * (gravityMultiplier - 1f),
                ForceMode.Acceleration
            );
        }
    }

    public void ApplyAnimationRootMotion(Vector3 displacement)
    {
        if (!isActiveAndEnabled || body == null)
        {
            return;
        }

        // OnAnimatorMove runs after FixedUpdate, before the physics simulation.
        // Add the animation's horizontal travel to this step's input velocity.
        Vector3 velocity = body.linearVelocity;
        velocity.x += displacement.x / Time.fixedDeltaTime;
        velocity.z += displacement.z / Time.fixedDeltaTime;
        body.linearVelocity = velocity;
    }
}
