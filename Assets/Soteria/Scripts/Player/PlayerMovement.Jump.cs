using UnityEngine;

public partial class PlayerMovement
{
    [Header("Suelo y salto")]
    [SerializeField] private float jumpSpeed = 7f;
    [SerializeField, Min(0f)] private float jumpWindupDuration = 0.4f;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundLayers;
    [SerializeField] private float risingGravityMultiplier = 2.5f;
    [SerializeField] private float fallingGravityMultiplier = 5f;

    [Header("Tolerancia del salto")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.12f;
    [SerializeField, Min(0f)] private float jumpPreparationGroundGrace = 0.18f;
    [SerializeField, Min(0f)] private float jumpBufferDuration = 0.15f;

    [Header("Salto durante sprint")]
    [SerializeField, Min(1f)] private float sprintJumpSpeedMultiplier = 1.25f;
    [SerializeField, Min(0f)] private float sprintJumpAirAcceleration = 8f;

    [Header("Salto de pared")]
    [SerializeField] private bool wallJumpUnlocked;
    [SerializeField] private float wallSlideSpeed = 2f;
    [SerializeField] private float wallJumpPushSpeed = 20f;
    [SerializeField] private float wallJumpPushDuration = 0.18f;
    [SerializeField] private float wallJumpAirAcceleration = 28f;

    private float jumpRequestExpiresAt = float.NegativeInfinity;
    private float lastGroundedTime = float.NegativeInfinity;
    private bool jumpConsumedUntilGrounded;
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

    // PlayerFeedback y PlayerAerialCombat reciben la velocidad de caída y el tiempo en el aire.
    public event System.Action<float, float> Landed;

    public bool IsGrounded { get; private set; }
    public Vector3 GroundPosition => groundCheck.position;
    public float GroundProbeRadius => groundCheckRadius * transform.lossyScale.y;
    public bool IsPreparingJump { get; private set; }
    public bool HasLaunchedJump { get; private set; }
    public bool IsSprintJump { get; private set; }
    public bool IsWallJump { get; private set; }
    public bool IsSlidingOnWall { get; private set; }
    public bool WallJumpUnlocked => wallJumpUnlocked;
    public bool IsJumping => IsPreparingJump || !IsGrounded;
    // Aumenta al aceptar un salto. PlayerAnimation detecta el cambio para iniciar su clip.
    public int JumpSequence { get; private set; }
    public float VerticalVelocity => body.linearVelocity.y;
    public float JumpPreparationProgress => jumpWindupDuration > 0f
        ? Mathf.Clamp01(jumpWindupElapsed / jumpWindupDuration) : 1f;
    public float JumpAscentProgress => jumpLaunchSpeed > 0f
        ? Mathf.Clamp01(1f - Mathf.Max(0f, VerticalVelocity) / jumpLaunchSpeed) : 1f;

    private bool HasGroundSupport()
    {
        return Physics.CheckSphere(GroundPosition, GroundProbeRadius, groundLayers, QueryTriggerInteraction.Ignore);
    }

    private void UpdateGrounding(bool hasSupport, float verticalSpeed)
    {
        bool wasGrounded = IsGrounded;
        // El sensor puede seguir tocando el suelo al empezar a subir.
        IsGrounded = hasSupport && verticalSpeed <= 0.1f;
        if (!IsGrounded)
        {
            airborneTime += Time.fixedDeltaTime;
            peakFallSpeed = Mathf.Max(peakFallSpeed, -verticalSpeed);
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
                peakFallSpeed = Mathf.Max(peakFallSpeed, -verticalSpeed);
                Landed?.Invoke(peakFallSpeed, airborneTime);
            }
            airborneTime = 0f;
            peakFallSpeed = 0f;
        }
    }

    private Vector3 SteerJump(Vector3 planarVelocity, Vector3 velocity)
    {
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
        return planarVelocity;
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

    private void ResetJumpState()
    {
        jumpRequestExpiresAt = float.NegativeInfinity;
        lastGroundedTime = float.NegativeInfinity;
        jumpConsumedUntilGrounded = true;
        IsPreparingJump = false;
        HasLaunchedJump = false;
        IsSprintJump = false;
        IsWallJump = false;
        sprintJumpVelocity = Vector3.zero;
        IsSlidingOnWall = false;
        wallCollider = null;
        lastWallContactTime = float.NegativeInfinity;
        wallJumpPushEndTime = float.NegativeInfinity;
    }

    public bool TryGetGroundBelow(float distance, out RaycastHit hit)
    {
        return TryGetGroundBelow(GroundPosition, distance, out hit);
    }

    public bool TryGetGroundBelow(Vector3 groundProbe, float distance, out RaycastHit hit)
    {
        float probeRadius = GroundProbeRadius;
        Vector3 origin = groundProbe + Vector3.up * probeRadius;
        return Physics.Raycast(origin, Vector3.down, out hit, distance + probeRadius,
            groundLayers, QueryTriggerInteraction.Ignore);
    }

    public void IncreaseJumpPower(float amount)
    {
        jumpSpeed += amount;
    }

    public void UnlockWallJump()
    {
        wallJumpUnlocked = true;
    }
}
