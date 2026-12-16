using DG.Tweening;
using UnityEngine;
using UnityEngine.AI;

public class DroneFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float followDistance = 5f;
    [SerializeField] private float orbitArc = 90f;
    [SerializeField] private float orbitLegDuration = 2.5f;

    private NavMeshAgent agent;
    private EnemyHealth droneHealth;
    private DroneBody droneBody;
    private float nextDestinationTime;

    private Vector3 orbitStartDirection;
    private float orbitAngle;
    private Tween orbitTween;

    public Transform Target => target;
    public CapsuleCollider TargetBody { get; private set; }
    public bool IsStill => agent.velocity.sqrMagnitude <= 0.05f;
    public bool IsOrbiting => orbitTween != null;

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        TargetBody = target != null ? target.GetComponent<CapsuleCollider>() : null;
        if (TargetBody != null && droneBody != null)
        {
            // Coloca al dron en altura en el mismo momento en que aparece.
            droneBody.PositionForPlayer(TargetBody, agent.baseOffset);
        }
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        droneHealth = GetComponent<EnemyHealth>();
        droneBody = GetComponent<DroneBody>();
        SetTarget(target);
    }

    private void Update()
    {
        if (droneHealth.IsDead || TargetBody == null)
        {
            StopOrbit();
            return;
        }

        droneBody.PositionForPlayer(TargetBody, agent.baseOffset);
        Vector3 fromPlayer = transform.position - target.position;
        fromPlayer.y = 0f;

        float distance = fromPlayer.magnitude;
        Vector3 direction = fromPlayer.normalized;

        if (distance < 0.1f)
        {
            direction = Vector3.right;
        }

        if (!IsOrbiting && distance <= followDistance + 1f)
        {
            StartOrbit(direction);
        }
        else if (IsOrbiting && distance > followDistance + 3f)
        {
            StopOrbit();
        }

        if (IsOrbiting || IsStill)
        {
            FacePlayer();
        }

        if (Time.time < nextDestinationTime)
        {
            return;
        }

        nextDestinationTime = Time.time + 0.2f;

        if (IsOrbiting)
        {
            direction = Quaternion.AngleAxis(orbitAngle, Vector3.up)
                * orbitStartDirection;
        }

        Vector3 destination = target.position + direction * followDistance;
        // El salto puede dejar al jugador varios metros por encima del NavMesh.
        destination.y = transform.position.y - agent.baseOffset;
        float searchDistance = IsOrbiting ? 2f : 4f;

        if (NavMesh.SamplePosition(destination, out NavMeshHit floor,
            searchDistance, agent.areaMask))
        {
            agent.SetDestination(floor.position);
        }
    }

    private void StartOrbit(Vector3 direction)
    {
        orbitStartDirection = direction;
        orbitAngle = 0f;
        agent.updateRotation = false;

        orbitTween = DOTween.To(
                () => orbitAngle, value => orbitAngle = value,
                orbitArc, orbitLegDuration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetLink(gameObject);
    }

    private void StopOrbit()
    {
        if (!IsOrbiting)
        {
            return;
        }

        orbitTween.Kill();
        orbitTween = null;
        agent.updateRotation = true;
    }

    private void FacePlayer()
    {
        Vector3 direction = target.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        Quaternion desiredRotation = Quaternion.LookRotation(direction);
        float turnStep = agent.angularSpeed * Time.deltaTime;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, desiredRotation, turnStep);
    }

    private void OnDisable()
    {
        StopOrbit();
    }
}
