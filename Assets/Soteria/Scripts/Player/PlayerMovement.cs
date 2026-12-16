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

    // Se desbloquea mediante una mejora y limita la velocidad de caida en fachadas.
    [SerializeField] private bool wallJumpUnlocked;
    [SerializeField] private float wallSlideSpeed = 2f;
    [SerializeField] private float wallJumpPushSpeed = 20f;
    [SerializeField] private float wallJumpPushDuration = 0.18f;
    [SerializeField] private float wallJumpAirAcceleration = 28f;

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
    private float dashStartTime;
    private float dashEndTime;
    private float nextDashTime;
    private PlayerAttack playerAttack;
    private PlayerAerialCombat aerialCombat;
    private PlayerStamina stamina;
    private bool sprintExhausted;
    private float jumpWindupElapsed;
    private float jumpLaunchSpeed;
    private float airborneTime;
    private float peakFallSpeed;
    private Vector3 sprintJumpVelocity;
    private bool wallJumpUsed;
    private Collider wallCollider;
    private Vector3 wallNormal;
    private float lastWallContactTime = float.NegativeInfinity;
    private Vector3 wallJumpVelocity;
    private float wallJumpPushEndTime = float.NegativeInfinity;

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
    public float GroundProbeRadius => groundCheckRadius * transform.lossyScale.y;
    public bool IsPreparingJump { get; private set; }
    public bool HasLaunchedJump { get; private set; }
    public bool IsSprintJump { get; private set; }
    public bool IsWallJump { get; private set; }
    public bool IsSlidingOnWall { get; private set; }
    public bool WallJumpUnlocked => wallJumpUnlocked;
    public bool IsDashing => Time.time < dashEndTime;
    // Estado del ultimo paso fisico: comparte instante con MovementVelocity y
    // SprintRequested para que la animacion elija bien la salida del dash.
    public bool IsDashMovementActive { get; private set; }
    // Solo cambia cuando se acepta un dash; la animacion no se activa si falta stamina.
    public int DashSequence { get; private set; }
    public float CurrentDashDuration { get; private set; }
    public float DashElapsedTime => Mathf.Clamp(Time.time - dashStartTime, 0f, CurrentDashDuration);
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
        aerialCombat = GetComponentInChildren<PlayerAerialCombat>(true);
        stamina = GetComponent<PlayerStamina>();
        IsGrounded = Physics.CheckSphere(groundCheck.position, GroundProbeRadius,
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
        bool groundPounding = aerialCombat != null && aerialCombat.IsGroundPounding;
        bool isAttacking = groundPounding || (playerAttack != null && playerAttack.IsAttacking);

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
            GroundProbeRadius,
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
            wallJumpUsed = false;
            IsSprintJump = false;
            IsWallJump = false;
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

            CurrentDashDuration = dashDuration;
            DashSequence++;
            dashStartTime = Time.time;
            dashEndTime = dashStartTime + CurrentDashDuration;
            nextDashTime = dashEndTime + dashCooldown;
            if (playerAttack != null)
            {
                playerAttack.BeginDashDamage();
            }
        }

        dashRequested = false;

        UpdateSprint(isAttacking);
        UpdateJump(ref velocity, isGrounded, isAttacking, moveDirection);
        UpdateWallJump(ref velocity, isGrounded, isAttacking, moveDirection);

        bool isDashing = IsDashing;
        IsDashMovementActive = isDashing;

        if (isDashing)
        {
            moveDirection = dashDirection;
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

        if (groundPounding)
        {
            currentSpeed = 0f;
        }
        else if (isAttacking)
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
        // Primero asegura la salida de la pared. Despues conserva la velocidad
        // y permite corregirla con aceleracion, sin invertirla de golpe al pulsar.
        if (IsWallJump && !IsGrounded)
        {
            if (Time.time < wallJumpPushEndTime)
            {
                planarVelocity = wallJumpVelocity;
            }
            else
            {
                Vector3 currentAirVelocity = new Vector3(velocity.x, 0f, velocity.z);
                planarVelocity = Vector3.MoveTowards(currentAirVelocity, planarVelocity,
                    wallJumpAirAcceleration * Time.fixedDeltaTime);
            }
        }

        // En el salto de pared mira hacia su movimiento real. Mantener el boton
        // hacia el edificio no gira el modelo antes de que cambie la trayectoria.
        Vector3 facingDirection = IsWallJump ? planarVelocity : moveDirection;
        bool holdingDroneHit = false;
        if (aerialCombat != null && aerialCombat.CanAttackInAir && playerAttack.IsAerialLightAttack &&
            (!IsWallJump || Time.time >= wallJumpPushEndTime))
        {
            DroneAttackAssist assist = aerialCombat.DroneAssist;
            if (assist.GuideMovement(moveDirection, ref planarVelocity, ref facingDirection))
            {
                // Al soltar al dron no se recupera de golpe el impulso inicial del sprint.
                sprintJumpVelocity = planarVelocity;
                holdingDroneHit = assist.Holding && velocity.y <= 0f;
            }
        }

        if (!groundPounding && facingDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(facingDirection, Vector3.up);
            if (isDashing || (IsWallJump && Time.time < wallJumpPushEndTime))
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
        if (groundPounding)
        {
            planarVelocity = Vector3.zero;
        }
        velocity.x = planarVelocity.x;
        velocity.z = planarVelocity.z;
        MovementVelocity = planarVelocity;

        if (holdingDroneHit)
        {
            // Conserva la altura ganada con el golpe sin gastar la caída lenta normal.
            velocity.y = 0f;
        }
        else if (aerialCombat != null && aerialCombat.isActiveAndEnabled)
        {
            aerialCombat.AdjustAirVelocity(ref velocity, Time.fixedDeltaTime);
        }

        body.linearVelocity = velocity;

        // La gravedad extra permite ajustar por separado la subida y la caida.
        if (IsSlidingOnWall || holdingDroneHit)
        {
            body.AddForce(-Physics.gravity, ForceMode.Acceleration);
        }
        else if (!isGrounded || velocity.y > 0f)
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
        IsWallJump = false;
        jumpConsumedUntilGrounded = true;
        lastGroundedTime = float.NegativeInfinity;
        IsSprintJump = SprintRequested;
        sprintJumpVelocity = IsSprintJump
            ? Vector3.ProjectOnPlane(moveDirection, Vector3.up) * sprintSpeed * sprintJumpSpeedMultiplier
            : Vector3.zero;
    }

    // OnCollisionEnter y OnCollisionStay tambien detectan un dash que empieza en contacto.
    private void OnCollisionEnter(Collision collision)
    {
        CheckContact(collision);
    }

    private void OnCollisionStay(Collision collision)
    {
        CheckContact(collision);
    }

    private void CheckContact(Collision collision)
    {
        CheckWallContact(collision);
        if (isActiveAndEnabled && IsDashing && playerAttack != null)
        {
            playerAttack.TryDamageDashContact(collision, dashDirection);
        }
    }

    private void CheckWallContact(Collision collision)
    {
        if (collision.collider.GetComponent<WallJumpSurface>() == null)
        {
            return;
        }

        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (Mathf.Abs(normal.y) < 0.2f)
            {
                wallCollider = collision.collider;
                wallNormal = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
                lastWallContactTime = Time.time;
                return;
            }
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        if (collision.collider == wallCollider)
        {
            wallCollider = null;
            lastWallContactTime = float.NegativeInfinity;
        }
    }

    // FixedUpdate comprueba el contacto, el desbloqueo y si queda el salto extra.
    // Soltar la direccion conserva el deslizamiento y el salto disponible.
    // Una direccion activa que no apunta hacia la pared permite soltarse.
    private void UpdateWallJump(ref Vector3 velocity, bool hasSupport,
        bool isAttacking, Vector3 moveDirection)
    {
        bool touchingWall = wallCollider != null && wallCollider.enabled &&
            wallCollider.gameObject.activeInHierarchy &&
            Time.time <= lastWallContactTime + Time.fixedDeltaTime * 1.5f;

        bool hasMoveInput = moveDirection.sqrMagnitude > 0.001f;
        bool wantsToLeaveWall = hasMoveInput &&
            Vector3.Dot(moveDirection.normalized, wallNormal) >= -0.1f;
        bool canWallJump = wallJumpUnlocked && !wallJumpUsed && !hasSupport &&
            touchingWall && !wantsToLeaveWall && !isAttacking && !IsDashing && !IsPreparingJump;

        IsSlidingOnWall = canWallJump && velocity.y <= 0f;

        if (!canWallJump)
        {
            return;
        }

        if (Time.time <= jumpRequestExpiresAt)
        {
            jumpRequestExpiresAt = float.NegativeInfinity;
            JumpSequence++;
            LaunchJump(ref velocity, wallNormal);
            IsSprintJump = false;
            IsWallJump = true;
            sprintJumpVelocity = Vector3.zero;
            wallJumpUsed = true;
            wallJumpVelocity = wallNormal * wallJumpPushSpeed;
            wallJumpPushEndTime = Time.time + wallJumpPushDuration;
            IsSlidingOnWall = false;
        }
        else if (IsSlidingOnWall)
        {
            velocity.y = -wallSlideSpeed;
        }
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
        IsWallJump = false;
        sprintJumpVelocity = Vector3.zero;
        dashEndTime = float.NegativeInfinity;
        IsDashMovementActive = false;
        dashRequested = false;
        IsSlidingOnWall = false;
        wallCollider = null;
        lastWallContactTime = float.NegativeInfinity;
        wallJumpPushEndTime = float.NegativeInfinity;
    }

    // PlayerRootMotion envia el desplazamiento producido por el clip de animacion.
    // Lo convierte en velocidad horizontal adicional para el Rigidbody. Lo ignora
    // durante dash, saltos de sprint y ataques en movimiento, que controlan su avance.
    public void ApplyAnimationRootMotion(Vector3 displacement)
    {
        if (!isActiveAndEnabled || body == null || IsDashing || IsSprintJump || IsWallJump ||
            IsSlidingOnWall || (playerAttack != null && playerAttack.IsMovingAttack) ||
            (aerialCombat != null && aerialCombat.IsGroundPounding))
        {
            return;
        }
        Vector3 velocity = body.linearVelocity;
        velocity.x += displacement.x / Time.fixedDeltaTime;
        velocity.z += displacement.z / Time.fixedDeltaTime;
        body.linearVelocity = velocity;
    }

    public bool TryGetGroundBelow(float distance, out RaycastHit hit)
    {
        Vector3 origin = GroundPosition + Vector3.up * GroundProbeRadius;
        return Physics.Raycast(origin, Vector3.down, out hit, distance + GroundProbeRadius,
            groundLayers, QueryTriggerInteraction.Ignore);
    }
    public void IncreaseJumpPower(float amount)
    {
        jumpSpeed += amount;
    }
    public void IncreaseDashDuration(float amount)
    {
        dashDuration += amount;
    }
    public void MakeDashFree()
    {
        dashStaminaCost = 0f;
    }

    public void UnlockWallJump()
    {
        wallJumpUnlocked = true;
    }
}
