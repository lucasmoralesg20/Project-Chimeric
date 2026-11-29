using UnityEngine;
using UnityEngine.InputSystem;

// Controla el movimiento fisico de la quimera: caminar, correr, saltar y hacer dash.
// Lee los controles en Update y cambia el Rigidbody en FixedUpdate.
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 10f;
    [SerializeField] private float sprintSpeed = 16f;
    [SerializeField] private Transform cameraRig;
    [SerializeField] private float rotationSpeed = 540f;
    [SerializeField] private float jumpSpeed = 7f;
    [SerializeField, Min(0f)] private float jumpWindupDuration = 0.4f;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayers;
    [SerializeField] private float risingGravityMultiplier = 2.5f;
    [SerializeField] private float fallingGravityMultiplier = 5f;
    [SerializeField] private float dashSpeed = 40f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashCooldown = 0.8f;

    [Header("Stamina")]
    [SerializeField, Min(0f)] private float sprintStaminaPerSecond = 20f;
    [SerializeField, Min(0f)] private float dashStaminaCost = 25f;
    [SerializeField, Min(1f)] private float sprintRecoveryStamina = 20f;

    [Header("Tolerancia del salto")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.12f;
    [SerializeField, Min(0f)] private float jumpPreparationGroundGrace = 0.18f;
    [SerializeField, Min(0f)] private float jumpBufferDuration = 0.15f;

    [Header("Salto durante sprint")]
    [SerializeField, Min(1f)] private float sprintJumpSpeedMultiplier = 1.25f;
    [SerializeField, Min(0f)] private float sprintJumpAirAcceleration = 8f;

    private InputAction jumpAction;
    private float jumpRequestExpiresAt = float.NegativeInfinity;
    private float lastGroundedTime = float.NegativeInfinity;
    private bool jumpConsumedUntilGrounded;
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
    private PlayerStamina stamina;
    private bool sprintExhausted;
    private float jumpWindupElapsed;
    private float jumpLaunchSpeed;
    private float airborneTime;
    private float peakFallSpeed;
    private Vector3 sprintJumpVelocity;

    // Avisa al aterrizar e indica la mayor velocidad de caida y el tiempo en el aire.
    // PlayerFeedback escucha este aviso para producir la reaccion del aterrizaje.
    public event System.Action<float, float> Landed;

    // Velocidad horizontal elegida por los controles. PlayerAnimation la usa para
    // decidir si mostrar reposo o movimiento sin confundirlo con el avance de un golpe.
    public Vector3 MovementVelocity { get; private set; }
    public bool HasMovementInput => moveAction != null && moveAction.ReadValue<Vector2>().sqrMagnitude > 0.001f;

    // Indica que realmente se esta corriendo tras comprobar la stamina;
    // no basta con mantener pulsado el boton de sprint.
    public bool SprintRequested { get; private set; }
    public bool IsGrounded { get; private set; }
    public Vector3 GroundPosition => groundCheck.position;
    public bool IsPreparingJump { get; private set; }
    public bool HasLaunchedJump { get; private set; }
    public bool IsSprintJump { get; private set; }
    public bool IsDashing => Time.time < dashEndTime;
    public bool IsJumping => IsPreparingJump || !IsGrounded;
    // Aumenta al aceptar un salto. PlayerAnimation detecta el cambio para iniciar su clip.
    public int JumpSequence { get; private set; }
    public float VerticalVelocity => body.linearVelocity.y;
    public float JumpPreparationProgress => jumpWindupDuration > 0f
        ? Mathf.Clamp01(jumpWindupElapsed / jumpWindupDuration) : 1f;
    public float JumpAscentProgress => jumpLaunchSpeed > 0f
        ? Mathf.Clamp01(1f - Mathf.Max(0f, VerticalVelocity) / jumpLaunchSpeed) : 1f;

    // Unity lo llama una vez al cargar el componente. Busca el Rigidbody, el ataque,
    // la stamina y las acciones de entrada; tambien comprueba si empieza sobre suelo.
    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        playerAttack = GetComponentInChildren<PlayerAttack>(true);
        stamina = GetComponent<PlayerStamina>();
        IsGrounded = Physics.CheckSphere(groundCheck.position, groundCheckRadius,
            groundLayers, QueryTriggerInteraction.Ignore) && body.linearVelocity.y <= 0.1f;
        lastGroundedTime = IsGrounded ? Time.time : float.NegativeInfinity;
        jumpConsumedUntilGrounded = !IsGrounded;

        PlayerInput playerInput = GetComponent<PlayerInput>();
        moveAction = playerInput.actions.FindAction("Player/Move", true);
        jumpAction = playerInput.actions.FindAction("Player/Jump", true);
        sprintAction = playerInput.actions.FindAction("Player/Sprint", true);
        dashAction = playerInput.actions.FindAction("Player/Dash", true);
    }

    // Cada frame lee la direccion y los botones, sin mover todavia el personaje.
    // Guarda el salto durante un breve margen y deja el dash pendiente para que
    // FixedUpdate los procese en el siguiente paso de fisica.
    private void Update()
    {
        moveInput = moveAction.ReadValue<Vector2>();
        sprintHeld = sprintAction.IsPressed();
        if (jumpAction.WasPressedThisFrame() && Time.timeScale > 0f)
        {
            jumpRequestExpiresAt = Time.time + jumpBufferDuration;
        }
        if (dashAction.WasPressedThisFrame())
        {
            dashRequested = true;
        }
    }

    // Unity lo ejecuta en cada paso de fisica. Comprueba suelo, aterrizaje, dash,
    // sprint y salto; despues gira al personaje y aplica su velocidad y gravedad.
    // Aqui se realiza el movimiento real; Update solo recoge lo que pide el jugador.
    private void FixedUpdate()
    {
        bool isAttacking = playerAttack != null && playerAttack.IsAttacking;

        if (isAttacking)
        {
            dashEndTime = Mathf.Min(dashEndTime, Time.time);
        }

        // Convierte los controles en una direccion relativa a la camara:
        // avanzar sigue su frente y moverse de lado sigue su derecha.
        Vector3 moveDirection =
            cameraRig.right * moveInput.x +
            cameraRig.forward * moveInput.y;

        Vector3 velocity = body.linearVelocity;

        // Busca suelo alrededor de Ground Check e ignora los colliders de tipo trigger.
        bool isGrounded = Physics.CheckSphere(
            groundCheck.position,
            groundCheckRadius,
            groundLayers,
            QueryTriggerInteraction.Ignore
        );
        bool wasGrounded = IsGrounded;
        IsGrounded = isGrounded && velocity.y <= 0.1f;
        if (!IsGrounded)
        {
            airborneTime += Time.fixedDeltaTime;
            peakFallSpeed = Mathf.Max(peakFallSpeed, -velocity.y);
        }
        else
        {
            lastGroundedTime = Time.time;
            jumpConsumedUntilGrounded = false;
            IsSprintJump = false;
            sprintJumpVelocity = Vector3.zero;
            // Solo avisa al pasar del aire al suelo, no en todos los pasos sobre suelo.
            if (!wasGrounded)
            {
                peakFallSpeed = Mathf.Max(peakFallSpeed, -velocity.y);
                Landed?.Invoke(peakFallSpeed, airborneTime);
            }
            airborneTime = 0f;
            peakFallSpeed = 0f;
        }

        // El dash necesita direccion, apoyo, tiempo de espera cumplido y stamina
        // suficiente para pagar su coste completo. No puede empezar atacando.
        if (dashRequested &&
            !isAttacking &&
            !IsPreparingJump &&
            Time.time >= nextDashTime &&
            isGrounded &&
            velocity.y <= 0.1f &&
            moveDirection.sqrMagnitude > 0.001f &&
            (stamina == null || stamina.TrySpend(dashStaminaCost)))
        {
            dashDirection = moveDirection.normalized;

            dashEndTime = Time.time + dashDuration;
            nextDashTime = dashEndTime + dashCooldown;
        }

        dashRequested = false;

        UpdateSprint(isAttacking);
        UpdateJump(ref velocity, isGrounded, isAttacking, moveDirection);

        bool isDashing = IsDashing;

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

        // Elige la velocidad segun la accion actual. Un ataque puede reducirla.
        float currentSpeed = moveSpeed;

        if (SprintRequested)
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

        Vector3 planarVelocity = moveDirection * currentSpeed;
        // El salto de sprint conserva impulso horizontal y se adapta poco a poco
        // a la nueva direccion; evita perder toda la velocidad al soltar el control.
        if (IsSprintJump && !IsGrounded)
        {
            sprintJumpVelocity = Vector3.MoveTowards(sprintJumpVelocity, planarVelocity,
                sprintJumpAirAcceleration * Time.fixedDeltaTime);
            planarVelocity = sprintJumpVelocity;
        }
        velocity.x = planarVelocity.x;
        velocity.z = planarVelocity.z;
        MovementVelocity = planarVelocity;

        body.linearVelocity = velocity;

        // La gravedad extra permite ajustar por separado la subida y la caida.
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

    // FixedUpdate la llama para decidir si se puede correr y cobrar la stamina
    // de este paso de fisica. Si se agota, exige recuperar una reserva minima
    // antes de volver a correr, aunque el jugador siga pulsando sprint.
    private void UpdateSprint(bool isAttacking)
    {
        if (sprintExhausted && (stamina == null ||
            stamina.CurrentStamina >= Mathf.Min(sprintRecoveryStamina, stamina.MaxStamina)))
        {
            sprintExhausted = false;
        }

        SprintRequested = sprintHeld && moveInput.sqrMagnitude > 0.001f &&
            !IsDashing && (!isAttacking || playerAttack.IsMovingAttack) && !sprintExhausted;
        if (SprintRequested && stamina != null &&
            !stamina.TryDrain(sprintStaminaPerSecond * Time.fixedDeltaTime))
        {
            SprintRequested = false;
            sprintExhausted = true;
        }
    }

    // Procesa el salto pendiente desde FixedUpdate y espera su preparacion antes
    // de llamar a LaunchJump. Tolera perder el suelo brevemente al salir de un borde.
    // hasSupport indica apoyo fisico; ref permite modificar la velocidad del llamador.
    private void UpdateJump(ref Vector3 velocity, bool hasSupport, bool isAttacking, Vector3 moveDirection)
    {
        // coyoteTime deja iniciar un salto justo despues de abandonar el borde.
        bool recentSupport = Time.time <= lastGroundedTime + coyoteTime;
        bool canStart = !jumpConsumedUntilGrounded && (hasSupport || recentSupport);
        if (Time.time <= jumpRequestExpiresAt && !isAttacking && !IsDashing && !IsPreparingJump && canStart)
        {
            jumpRequestExpiresAt = float.NegativeInfinity;
            jumpWindupElapsed = 0f;
            jumpLaunchSpeed = 0f;
            HasLaunchedJump = false;
            JumpSequence++;

            if (!hasSupport)
            {
                LaunchJump(ref velocity, moveDirection);
            }
            else
            {
                IsPreparingJump = true;
            }
        }

        if (!IsPreparingJump)
        {
            return;
        }
        // Este segundo margen permite terminar una preparacion ya iniciada
        // aunque Ground Check pierda el apoyo durante un pequeño desnivel.
        bool preparationHasSupport = hasSupport || Time.time <= lastGroundedTime + jumpPreparationGroundGrace;
        if (isAttacking || !preparationHasSupport)
        {
            IsPreparingJump = false;
            return;
        }

        jumpWindupElapsed += Time.fixedDeltaTime;
        if (jumpWindupElapsed + 0.0001f >= jumpWindupDuration)
        {
            LaunchJump(ref velocity, moveDirection);
        }
    }

    // UpdateJump la llama cuando toca despegar. Da velocidad hacia arriba y bloquea
    // otro salto hasta aterrizar. Si estaba corriendo, añade impulso horizontal
    // al salto; el dash mantiene su funcionamiento independiente.
    private void LaunchJump(ref Vector3 velocity, Vector3 moveDirection)
    {
        velocity.y = jumpSpeed;
        jumpLaunchSpeed = jumpSpeed;
        IsGrounded = false;
        IsPreparingJump = false;
        HasLaunchedJump = true;
        jumpConsumedUntilGrounded = true;
        lastGroundedTime = float.NegativeInfinity;
        IsSprintJump = SprintRequested;
        sprintJumpVelocity = IsSprintJump
            ? Vector3.ProjectOnPlane(moveDirection, Vector3.up) * sprintSpeed * sprintJumpSpeedMultiplier
            : Vector3.zero;
    }

    // Al deshabilitar el componente, Unity llama a esta funcion para cancelar
    // las peticiones y estados pendientes de sprint, salto y dash.
    private void OnDisable()
    {
        SprintRequested = false;
        jumpRequestExpiresAt = float.NegativeInfinity;
        lastGroundedTime = float.NegativeInfinity;
        jumpConsumedUntilGrounded = true;
        IsPreparingJump = false;
        HasLaunchedJump = false;
        IsSprintJump = false;
        sprintJumpVelocity = Vector3.zero;
        dashEndTime = float.NegativeInfinity;
        dashRequested = false;
    }

    // PlayerRootMotion envia el desplazamiento producido por el clip de animacion.
    // Lo convierte en velocidad horizontal adicional para el Rigidbody. Lo ignora
    // en saltos de sprint y ataques en movimiento, que ya controlan su propio avance.
    public void ApplyAnimationRootMotion(Vector3 displacement)
    {
        if (!isActiveAndEnabled || body == null || IsSprintJump || (playerAttack != null && playerAttack.IsMovingAttack))
        {
            return;
        }
        Vector3 velocity = body.linearVelocity;
        velocity.x += displacement.x / Time.fixedDeltaTime;
        velocity.z += displacement.z / Time.fixedDeltaTime;
        body.linearVelocity = velocity;
    }
}
