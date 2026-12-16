using UnityEngine;

// PlayerAerialCombat guarda estos ajustes. Cada ligero aéreo puede elegir un solo dron.
// El movimiento sigue a cargo de PlayerMovement y el daño lo decide PlayerAttack.
[System.Serializable]
public sealed class DroneAttackAssist
{
    [Tooltip("Distancia horizontal máxima al empezar el golpe, en metros.")]
    [SerializeField, Min(0f)] private float range = 6.5f;
    [Tooltip("Ángulo permitido a cada lado del frente de la Quimera.")]
    [SerializeField, Range(0f, 85f)] private float halfAngle = 55f;
    [Tooltip("Margen vertical por encima y por debajo del cuerpo al pulsar.")]
    [SerializeField, Min(0f)] private float heightMargin = 1.8f;
    [Tooltip("Velocidad máxima del acercamiento horizontal en metros por segundo.")]
    [SerializeField, Min(0f)] private float approachSpeed = 13f;
    [Tooltip("Margen en metros entre la mano activa y el dron. Crece con la Quimera.")]
    [SerializeField, Min(0f)] private float handTolerance = 1.25f;
    [Tooltip("Suspensión extra al conectar Light 1 para dar tiempo a Light 2.")]
    [SerializeField, Min(0f)] private float comboHoldSeconds = 0.55f;

    private const float ApproachSeconds = 0.42f;
    private CapsuleCollider player;
    private EnemyHealth targetHealth;
    private float assistUntil;
    private float holdUntil;
    private bool connected;

    public Collider Target { get; private set; }
    public bool Holding => Target != null && Time.time < holdUntil;
    private float PlayerScale => Mathf.Abs(player.transform.lossyScale.y);

    // Se llama una sola vez al iniciar un golpe válido. El centro del collider
    // está en el modelo que vuela. El objeto raíz del dron navega cerca del suelo.
    public void BeginAttack(CapsuleCollider playerBody, LayerMask damageLayers)
    {
        Clear();
        player = playerBody;
        if (player == null || range <= 0f)
        {
            return;
        }

        float bestScore = float.PositiveInfinity;
        float maxHeight = player.bounds.extents.y + heightMargin;
        var halfSize = new Vector3(range, maxHeight, range);
        foreach (Collider candidate in Physics.OverlapBox(player.bounds.center, halfSize,
            Quaternion.identity, damageLayers, QueryTriggerInteraction.Ignore))
        {
            var drone = candidate.GetComponentInParent<DroneBody>();
            if (drone == null || !drone.isActiveAndEnabled)
            {
                continue;
            }

            var health = drone.GetComponent<EnemyHealth>();
            float heightDifference = candidate.bounds.center.y - player.bounds.center.y;
            if (health == null || health.IsDead || Mathf.Abs(heightDifference) > maxHeight)
            {
                continue;
            }

            Vector3 offset = HorizontalOffset(candidate);
            float distance = offset.magnitude;
            float angle = Vector3.Angle(player.transform.forward, offset);
            if (distance > range || angle > halfAngle || !HasClearPath(candidate))
            {
                continue;
            }

            // Entre dos drones, 20 grados más centrado compensan un metro de distancia.
            float score = distance + angle / 20f;
            if (score < bestScore)
            {
                bestScore = score;
                Target = candidate;
                targetHealth = health;
            }
        }

        assistUntil = Time.time + ApproachSeconds;
    }

    // El centro de los límites de la malla varía al girar. El pivote del modelo es estable.
    private Vector3 HorizontalOffset(Collider drone)
    {
        Vector3 offset = drone.transform.position - player.bounds.center;
        offset.y = 0f;
        return offset;
    }

    private bool HasClearPath(Collider drone)
    {
        int obstacles = Physics.DefaultRaycastLayers & ~(1 << player.gameObject.layer);
        return !Physics.Linecast(player.bounds.center, drone.bounds.center, out RaycastHit hit,
            obstacles, QueryTriggerInteraction.Ignore) || hit.collider == drone;
    }

    private bool CanTrack()
    {
        if (Target == null || !Target.enabled || !Target.gameObject.activeInHierarchy ||
            targetHealth == null || targetHealth.IsDead || Time.time >= assistUntil)
        {
            return false;
        }

        // Un metro de margen evita perder el objetivo por un pequeño movimiento de su órbita.
        Vector3 offset = HorizontalOffset(Target);
        return offset.magnitude <= range + 1f && Vector3.Dot(player.transform.forward, offset) > 0f &&
            HasClearPath(Target);
    }

    // Solo corrige el plano horizontal. Empujar en dirección contraria suelta al dron.
    public bool GuideMovement(Vector3 input, ref Vector3 velocity, ref Vector3 facing)
    {
        if (!CanTrack())
        {
            Clear();
            return false;
        }

        Vector3 offset = HorizontalOffset(Target);
        if (Vector3.Dot(input, offset.normalized) < -0.5f)
        {
            Clear();
            return false;
        }

        // Frena a distancia de manotazo, incluso si el salto empezó corriendo.
        float stopDistance = 2.2f * PlayerScale;
        float speed = Mathf.Clamp((offset.magnitude - stopDistance) * 10f, 0f, approachSpeed);
        facing = offset.normalized;
        velocity = facing * speed;
        return true;
    }

    // Solo se amplía el margen de una mano abierta por su Animation Event.
    public bool InReach(Collider hand)
    {
        if (connected || hand == null || !hand.enabled || !CanTrack())
        {
            return false;
        }

        Vector3 onDrone = Target.ClosestPoint(hand.bounds.center);
        return Vector3.Distance(hand.ClosestPoint(onDrone), onDrone) <= handTolerance * PlayerScale;
    }

    public void ConfirmHit(Collider other, bool firstLight)
    {
        if (other != Target || connected)
        {
            return;
        }

        connected = true;
        if (firstLight)
        {
            holdUntil = Time.time + comboHoldSeconds;
            assistUntil = holdUntil;
        }
    }

    public void Clear()
    {
        Target = null;
        targetHealth = null;
        connected = false;
        holdUntil = 0f;
    }
}
