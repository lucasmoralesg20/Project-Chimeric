using UnityEngine;
using UnityEngine.InputSystem;

// Lee los controles en Update y mueve el Rigidbody de la Quimera en FixedUpdate.
public partial class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 10f;
    [SerializeField] private float sprintSpeed = 16f;
    [SerializeField] private Transform cameraRig;
    [SerializeField] private float rotationSpeed = 540f;

    [Header("Dash")]
    [SerializeField] private float dashSpeed = 40f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashCooldown = 0.8f;

    [Header("Stamina")]
    [SerializeField, Min(0f)] private float sprintStaminaPerSecond = 20f;
    [SerializeField, Min(0f)] private float dashStaminaCost = 25f;
    [SerializeField, Min(1f)] private float sprintRecoveryStamina = 20f;

    private Rigidbody body;
    private InputAction moveAction;
    private InputAction jumpAction;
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

    // Velocidad horizontal elegida por los controles. PlayerAnimation la usa para
    // decidir si mostrar reposo o movimiento sin confundirlo con el avance de un golpe.
    public Vector3 MovementVelocity { get; private set; }
    public bool HasMovementInput => moveAction.ReadValue<Vector2>().sqrMagnitude > 0.001f;

    // Indica que realmente se esta corriendo tras comprobar la stamina;
    // no basta con mantener pulsado el boton de sprint.
    public bool SprintRequested { get; private set; }

    public bool IsDashing => Time.time < dashEndTime;
    public float DashCooldownRemaining => Mathf.Max(0f, nextDashTime - Time.time);
    public bool HasDashStamina => stamina.CurrentStamina >= dashStaminaCost;
    // Estado del ultimo paso fisico: comparte instante con MovementVelocity y
    // SprintRequested para que la animacion elija bien la salida del dash.
    public bool IsDashMovementActive { get; private set; }
    // Solo cambia cuando se acepta un dash; la animacion no se activa si falta stamina.
    public int DashSequence { get; private set; }
    public float CurrentDashDuration { get; private set; }
    public float DashElapsedTime => Mathf.Clamp(Time.time - dashStartTime, 0f, CurrentDashDuration);

    // Unity lo llama una vez al cargar el componente. Busca el Rigidbody, el ataque,
    // la stamina y las acciones de entrada; tambien comprueba si empieza sobre suelo.
    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        playerAttack = GetComponentInChildren<PlayerAttack>(true);
        aerialCombat = GetComponentInChildren<PlayerAerialCombat>(true);
        stamina = GetComponent<PlayerStamina>();
        IsGrounded = HasGroundSupport() && body.linearVelocity.y <= 0.1f;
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
        if (dashAction.WasPressedThisFrame() && Time.timeScale > 0f)
        {
            dashRequested = true;
        }
    }

    // Unity lo ejecuta en cada paso de fisica. Comprueba suelo, aterrizaje, dash,
    // sprint y salto; despues gira al personaje y aplica su velocidad y gravedad.
    // Aqui se realiza el movimiento real; Update solo recoge lo que pide el jugador.
    private void FixedUpdate()
    {
        bool groundPounding = aerialCombat.IsGroundPounding;
        bool isAttacking = groundPounding || playerAttack.IsAttacking;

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

        bool hasSupport = HasGroundSupport();
        UpdateGrounding(hasSupport, velocity.y);

        StartDashIfReady(hasSupport, isAttacking, velocity.y, moveDirection);
        dashRequested = false;

        UpdateSprint(isAttacking);
        UpdateJump(ref velocity, hasSupport, isAttacking, moveDirection);
        UpdateWallJump(ref velocity, hasSupport, isAttacking, moveDirection);

        bool isDashing = IsDashing;
        IsDashMovementActive = isDashing;

        if (isDashing)
        {
            moveDirection = dashDirection;
        }

        // Elige la velocidad segun la accion actual. Un ataque puede reducirla.
        float currentSpeed = SprintRequested ? sprintSpeed : moveSpeed;

        if (isDashing)
        {
            currentSpeed = dashSpeed;
            playerAttack.TryLeaveDashFire();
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
        planarVelocity = SteerJump(planarVelocity, velocity);

        // En el salto de pared mira hacia su movimiento real. Mantener el boton
        // hacia el edificio no gira el modelo antes de que cambie la trayectoria.
        Vector3 facingDirection = IsWallJump ? planarVelocity : moveDirection;
        bool holdingDroneHit = false;
        if (aerialCombat.CanAttackInAir && playerAttack.IsAerialLightAttack &&
            (!IsWallJump || Time.time >= wallJumpPushEndTime))
        {
            DroneAttackAssist assist = aerialCombat.DroneAssist;
            if (assist.GuideMovement(moveDirection, ref planarVelocity, ref facingDirection))
            {
                // Al soltar al dron no se recupera de golpe el impulso inicial del sprint.
                sprintJumpVelocity = planarVelocity;
            }

            // Tras Light 2 puedes dirigir la caída aunque ya no sigas al dron.
            holdingDroneHit = assist.Holding && velocity.y <= 0f;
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
        else if (aerialCombat.isActiveAndEnabled)
        {
            aerialCombat.AdjustAirVelocity(ref velocity, Time.fixedDeltaTime);
        }

        body.linearVelocity = velocity;

        // La gravedad extra permite ajustar por separado la subida y la caida.
        if (IsSlidingOnWall || holdingDroneHit)
        {
            body.AddForce(-Physics.gravity, ForceMode.Acceleration);
        }
        else if (!hasSupport || velocity.y > 0f)
        {
            float gravityMultiplier = velocity.y > 0f ? risingGravityMultiplier : fallingGravityMultiplier;
            body.AddForce(Physics.gravity * (gravityMultiplier - 1f), ForceMode.Acceleration);
        }
    }

    private void StartDashIfReady(bool hasSupport, bool isAttacking, float verticalSpeed, Vector3 moveDirection)
    {
        if (dashRequested &&
            !isAttacking &&
            !IsPreparingJump &&
            Time.time >= nextDashTime &&
            hasSupport &&
            verticalSpeed <= 0.1f &&
            moveDirection.sqrMagnitude > 0.001f &&
            stamina.TrySpend(dashStaminaCost))
        {
            dashDirection = moveDirection.normalized;

            CurrentDashDuration = dashDuration;
            DashSequence++;
            dashStartTime = Time.time;
            dashEndTime = dashStartTime + CurrentDashDuration;
            nextDashTime = dashEndTime + dashCooldown;
            playerAttack.BeginDashDamage();
        }
    }

    // FixedUpdate la llama para decidir si se puede correr y cobrar la stamina
    // de este paso de fisica. Si se agota, exige recuperar una reserva minima
    // antes de volver a correr, aunque el jugador siga pulsando sprint.
    private void UpdateSprint(bool isAttacking)
    {
        if (sprintExhausted && stamina.CurrentStamina >= Mathf.Min(sprintRecoveryStamina, stamina.MaxStamina))
        {
            sprintExhausted = false;
        }

        SprintRequested = sprintHeld && moveInput.sqrMagnitude > 0.001f &&
            !IsDashing && (!isAttacking || playerAttack.IsMovingAttack) && !sprintExhausted;
        if (SprintRequested && !stamina.TryDrain(sprintStaminaPerSecond * Time.fixedDeltaTime))
        {
            SprintRequested = false;
            sprintExhausted = true;
        }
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
        if (isActiveAndEnabled && IsDashing)
        {
            playerAttack.TryDamageDashContact(collision, dashDirection);
        }
    }

    // Al deshabilitar el componente, Unity llama a esta funcion para cancelar
    // las peticiones y estados pendientes de sprint, salto y dash.
    private void OnDisable()
    {
        SprintRequested = false;
        ResetJumpState();
        dashEndTime = float.NegativeInfinity;
        IsDashMovementActive = false;
        dashRequested = false;
    }

    public void ReturnToSafePosition(Pose pose)
    {
        body.position = pose.position;
        body.rotation = pose.rotation;
        transform.SetPositionAndRotation(pose.position, pose.rotation);
        Physics.SyncTransforms();
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;

        moveInput = Vector2.zero;
        sprintHeld = false;
        MovementVelocity = Vector3.zero;
        airborneTime = 0f;
        peakFallSpeed = 0f;
        IsGrounded = HasGroundSupport();
        lastGroundedTime = IsGrounded ? Time.time : float.NegativeInfinity;
        jumpConsumedUntilGrounded = !IsGrounded;
    }

    // PlayerRootMotion envia el desplazamiento producido por el clip de animacion.
    // Lo convierte en velocidad horizontal adicional para el Rigidbody. Lo ignora
    // durante dash, saltos de sprint y ataques en movimiento, que controlan su avance.
    public void ApplyAnimationRootMotion(Vector3 displacement)
    {
        if (!isActiveAndEnabled || IsDashing || IsSprintJump || IsWallJump ||
            IsSlidingOnWall || playerAttack.IsMovingAttack || aerialCombat.IsGroundPounding)
        {
            return;
        }
        Vector3 velocity = body.linearVelocity;
        velocity.x += displacement.x / Time.fixedDeltaTime;
        velocity.z += displacement.z / Time.fixedDeltaTime;
        body.linearVelocity = velocity;
    }

    public void IncreaseDashDuration(float amount)
    {
        dashDuration += amount;
    }

    public void MakeDashFree()
    {
        dashStaminaCost = 0f;
    }
}
