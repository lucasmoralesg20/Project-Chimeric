using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerAttack))]
public sealed class PlayerAerialCombat : MonoBehaviour
{
    [Header("Ataques ligeros en el aire")]
    [Tooltip("Tiempo total de caída lenta que se puede gastar entre dos aterrizajes.")]
    [SerializeField, Min(0f)] private float airHoldSeconds = 0.45f;
    [SerializeField, Min(0f)] private float airAttackFallSpeed = 1.4f;

    [SerializeField] private DroneAttackAssist droneAssist = new DroneAttackAssist();
    public DroneAttackAssist DroneAssist => droneAssist;

    [Header("Ground Pound")]
    [SerializeField] private AreaImpactProfile groundPoundImpact;
    [SerializeField, Min(0.1f)] private float groundPoundFallSpeed = 19f;
    [SerializeField, Min(0.01f)] private float groundPoundBlendSeconds = 0.06f;

    private static readonly int ActiveId = Animator.StringToHash("GroundPoundActive");
    private static readonly int DiveTimeId = Animator.StringToHash("GroundPoundDiveTime");
    private static readonly int DiveStateId = Animator.StringToHash("Base Layer.GroundPound_Dive");
    private static readonly int LandStateId = Animator.StringToHash("Base Layer.GroundPound_Land");

    private enum PoundPhase { None, Diving, Recovering }
    private PoundPhase phase;
    private PlayerMovement movement;
    private PlayerAttack attacks;
    private Animator animator;
    private float airHoldRemaining;
    private float diveStartHeight;
    private float diveDistance;
    private float recoveryDeadline;
    private bool recoveryEntered;

    public bool IsGroundPounding => phase != PoundPhase.None;
    public bool CanAttackInAir => isActiveAndEnabled && movement != null &&
        !movement.IsGrounded && !movement.IsPreparingJump && !movement.IsDashing;

    private void Awake()
    {
        movement = GetComponentInParent<PlayerMovement>();
        attacks = GetComponent<PlayerAttack>();
        animator = GetComponent<Animator>();
    }

    private void OnEnable()
    {
        airHoldRemaining = airHoldSeconds;
        if (movement != null)
        {
            movement.Landed += OnLanded;
        }
    }

    private void OnDisable()
    {
        droneAssist.Clear();
        if (movement != null)
        {
            movement.Landed -= OnLanded;
        }
        FinishGroundPound();
    }

    public bool TryStartGroundPound(PlayerStamina stamina, float cost)
    {
        if (!CanAttackInAir || IsGroundPounding || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null ||
            !animator.HasState(0, DiveStateId) || !animator.HasState(0, LandStateId) ||
            !stamina.TrySpendUpTo(cost))
        {
            return false;
        }

        phase = PoundPhase.Diving;
        diveStartHeight = movement.GroundPosition.y;
        diveDistance = movement.TryGetGroundBelow(60f, out RaycastHit floor)
            ? Mathf.Max(0.15f, diveStartHeight - floor.point.y - movement.GroundProbeRadius)
            : groundPoundFallSpeed * 0.5f;
        animator.SetBool(ActiveId, true);
        animator.SetFloat(DiveTimeId, 0f);
        animator.CrossFadeInFixedTime(DiveStateId, groundPoundBlendSeconds, 0, 0f);
        AudioManager.PlaySfx("QuimeraGrunt", movement.transform.position);
        AudioManager.PlaySfx("QuimeraWhoosh", movement.transform.position);
        return true;
    }

    // FixedUpdate de PlayerMovement llama una vez por cada paso de física.
    public void AdjustAirVelocity(ref Vector3 velocity, float deltaTime)
    {
        if (phase == PoundPhase.Diving && !movement.IsGrounded)
        {
            velocity.y = Mathf.Min(velocity.y, -groundPoundFallSpeed);
            float dropped = diveStartHeight - movement.GroundPosition.y;
            animator.SetFloat(DiveTimeId, Mathf.Clamp01(dropped / diveDistance));
            return;
        }

        if (CanAttackInAir && attacks.IsAerialLightAttack && velocity.y <= 0f && airHoldRemaining > 0f)
        {
            velocity.y = Mathf.Max(velocity.y, -airAttackFallSpeed);
            airHoldRemaining = Mathf.Max(0f, airHoldRemaining - deltaTime);
        }
    }

    // El mismo aterrizaje que mide PlayerMovement inicia el clip y aplica el área.
    private void OnLanded(float fallSpeed, float timeInAir)
    {
        droneAssist.Clear();
        airHoldRemaining = airHoldSeconds;
        if (phase != PoundPhase.Diving)
        {
            return;
        }

        if (!attacks.isActiveAndEnabled || !animator.isActiveAndEnabled)
        {
            FinishGroundPound();
            return;
        }

        phase = PoundPhase.Recovering;
        recoveryEntered = false;
        recoveryDeadline = Time.time + 0.5f;
        animator.CrossFadeInFixedTime(LandStateId, groundPoundBlendSeconds, 0, 0f);
        bool foundFloor = movement.TryGetGroundBelow(2f, out RaycastHit floor);
        Vector3 contact = foundFloor
            ? floor.point
            : movement.GroundPosition - Vector3.up * movement.GroundProbeRadius;
        Vector3 groundNormal = foundFloor ? floor.normal : Vector3.up;
        attacks.ApplyAreaImpactFrom(groundPoundImpact, contact);
        attacks.LeaveGroundPoundFire(contact, groundNormal, groundPoundImpact.Radius);
    }

    private void Update()
    {
        if (!IsGroundPounding)
        {
            return;
        }

        if (!attacks.isActiveAndEnabled || !movement.isActiveAndEnabled || !animator.isActiveAndEnabled)
        {
            FinishGroundPound();
            return;
        }

        if (phase != PoundPhase.Recovering)
        {
            return;
        }

        bool playingRecovery = animator.GetCurrentAnimatorStateInfo(0).fullPathHash == LandStateId ||
            (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == LandStateId);
        if (playingRecovery)
        {
            recoveryEntered = true;
        }
        else if (recoveryEntered || Time.time >= recoveryDeadline)
        {
            FinishGroundPound();
        }
    }

    private void FinishGroundPound()
    {
        if (phase == PoundPhase.None)
        {
            return;
        }

        phase = PoundPhase.None;
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.SetBool(ActiveId, false);
        }
    }
}
