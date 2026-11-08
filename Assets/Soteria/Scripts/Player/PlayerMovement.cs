using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 10f;
    [SerializeField] private Transform cameraRig;
    [SerializeField] private float rotationSpeed = 540f;
    [SerializeField] private float jumpSpeed = 7f;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayers;
    [SerializeField] private float risingGravityMultiplier = 2.5f;
    [SerializeField] private float fallingGravityMultiplier = 5f;

    private InputAction jumpAction;
    private bool jumpRequested;

    private Rigidbody body;
    private InputAction moveAction;
    private Vector2 moveInput;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();

        PlayerInput playerInput = GetComponent<PlayerInput>();
        moveAction = playerInput.actions.FindAction("Player/Move", true);
        jumpAction = playerInput.actions.FindAction("Player/Jump", true);
    }

    private void Update()
    {
        moveInput = moveAction.ReadValue<Vector2>();
        if (jumpAction.WasPressedThisFrame())
        {
            jumpRequested = true;
        }
    }

    private void FixedUpdate()
    {
        Vector3 moveDirection =
            cameraRig.right * moveInput.x +
            cameraRig.forward * moveInput.y;

        Vector3 velocity = body.linearVelocity;

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(
                moveDirection,
                Vector3.up
            );

            Quaternion nextRotation = Quaternion.RotateTowards(
                body.rotation,
                targetRotation,
                rotationSpeed * Time.fixedDeltaTime
            );

            body.MoveRotation(nextRotation);
        }
        velocity.x = moveDirection.x * moveSpeed;
        velocity.z = moveDirection.z * moveSpeed;

        bool isGrounded = Physics.CheckSphere(
            groundCheck.position,
            groundCheckRadius,
            groundLayers,
            QueryTriggerInteraction.Ignore
        );

        if (jumpRequested && isGrounded && velocity.y <= 0.1f)
        {
            velocity.y = jumpSpeed;
        }

        jumpRequested = false;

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
}