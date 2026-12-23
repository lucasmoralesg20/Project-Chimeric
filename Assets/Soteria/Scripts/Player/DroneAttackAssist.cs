using UnityEngine;

// PlayerAerialCombat guarda estos ajustes. Cada ligero aéreo puede elegir un solo dron.
// El movimiento sigue a cargo de PlayerMovement y el daño lo decide PlayerAttack.
[System.Serializable]
public sealed class DroneAttackAssist
{
    [Tooltip("Distancia horizontal máxima al empezar el golpe, en metros.")]
    [SerializeField, Min(0f)] private float range = 7.25f;
    [Tooltip("Ángulo permitido a cada lado del frente de la Quimera.")]
    [SerializeField, Range(0f, 85f)] private float halfAngle = 55f;
    [Tooltip("Margen vertical por encima y por debajo del cuerpo al pulsar.")]
    [SerializeField, Min(0f)] private float heightMargin = 2.35f;
    [Tooltip("Velocidad máxima del acercamiento horizontal en metros por segundo.")]
    [SerializeField, Min(0f)] private float approachSpeed = 15.5f;
    [Tooltip("Margen en metros entre la mano activa y el dron. Crece con la Quimera.")]
    [SerializeField, Min(0f)] private float handTolerance = 1.5f;
    [Tooltip("Tiempo máximo tras acertar Light 1 para encadenar Light 2 sin perder altura.")]
    [SerializeField, Min(0f)] private float comboHoldSeconds = 0.8f;
    [Tooltip("Segundos de suspensión al acertar Light 2 a un dron para rematar con clic derecho.")]
    [SerializeField, Min(0f)] private float groundPoundHoldSeconds = 0.35f;

    private const float ApproachSeconds = 0.48f;
    private CapsuleCollider player;
    private EnemyHealth targetHealth;
    private float assistUntil;
    private float holdUntil;
    private bool connected;

    public Collider Target { get; private set; }
    public bool Holding => Time.time < holdUntil;
    private float PlayerScale => Mathf.Abs(player.transform.lossyScale.y);

    // Se llama una sola vez al iniciar un golpe válido. El centro del collider
    // está en el modelo que vuela. El objeto raíz del dron navega cerca del suelo.
    public void BeginAttack(CapsuleCollider playerBody, LayerMask damageLayers, bool secondLight)
    {
        // Light 2 tarda unos 0,27 s en abrir las manos. Conserva el dron de
        // Light 1 durante esa entrada y permite que reciba el nuevo golpe.
        if (secondLight && Holding && CanTrack())
        {
            connected = false;
            HoldTarget(ApproachSeconds);
            return;
        }

        Clear();
        player = playerBody;
        if (player == null || range <= 0f)
        {
            return;
        }

        float bestScore = float.PositiveInfinity;
        float maxHeight = player.bounds.extents.y + heightMargin;
        // Al subir, busca un poco más arriba: la mano de Light 1 se abre 0,23 s después.
        // Este margen solo sirve para elegir objetivo, nunca mueve a la Quimera en Y.
        float ascent = player.attachedRigidbody != null ? player.attachedRigidbody.linearVelocity.y : 0f;
        float extraHeight = Mathf.Clamp(ascent * 0.1f, 0f, 2.75f);
        var halfSize = new Vector3(range, maxHeight + extraHeight, range);
        foreach (Collider candidate in Physics.OverlapBox(player.bounds.center, halfSize,
            Quaternion.identity, damageLayers, QueryTriggerInteraction.Ignore))
        {
            EnemyHealth health = GetLivingDrone(candidate);
            float heightDifference = candidate.bounds.center.y - player.bounds.center.y;
            if (health == null || heightDifference > maxHeight + extraHeight || heightDifference < -maxHeight)
            {
                continue;
            }

            Vector3 offset = HorizontalOffset(candidate);
            float distance = offset.magnitude;
            float angle = Overhead(candidate, offset) ? 0f : Vector3.Angle(player.transform.forward, offset);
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

    private static EnemyHealth GetLivingDrone(Collider candidate)
    {
        var drone = candidate.GetComponentInParent<DroneBody>();
        if (drone == null || !drone.isActiveAndEnabled)
        {
            return null;
        }

        var health = drone.GetComponent<EnemyHealth>();
        return health != null && !health.IsDead ? health : null;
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

    // Justo sobre la cabeza, un pequeño vaivén del dron puede invertir el frente.
    private bool Overhead(Collider drone, Vector3 offset)
    {
        return offset.magnitude <= player.bounds.extents.x && drone.bounds.center.y > player.bounds.center.y;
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
        return offset.magnitude <= range + 1f &&
            (Overhead(Target, offset) || Vector3.Dot(player.transform.forward, offset) > 0f) &&
            HasClearPath(Target);
    }

    // Solo corrige el plano horizontal. Empujar en dirección contraria suelta al dron.
    public bool GuideMovement(Vector3 input, ref Vector3 velocity, ref Vector3 facing)
    {
        // Al acertar Light 2 se suelta el objetivo, pero se conserva la altura.
        if (Target == null)
        {
            return false;
        }

        if (!CanTrack())
        {
            Clear();
            return false;
        }

        Vector3 offset = HorizontalOffset(Target);
        Vector3 direction = Overhead(Target, offset) ? player.transform.forward : offset.normalized;
        if (Vector3.Dot(input, direction) < -0.5f)
        {
            Clear();
            return false;
        }

        // Frena a distancia de manotazo, incluso si el salto empezó corriendo.
        float stopDistance = 2.2f * PlayerScale;
        float speed = Mathf.Clamp((offset.magnitude - stopDistance) * 10f, 0f, approachSpeed);
        facing = direction;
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
        if (connected || player == null || range <= 0f || other == null)
        {
            return;
        }

        if (!firstLight)
        {
            // El remate también se puede hacer si Light 2 destruyó al dron.
            if (other.GetComponentInParent<DroneBody>() == null)
            {
                return;
            }

            Clear();
            connected = true;
            holdUntil = Time.time + groundPoundHoldSeconds;
            return;
        }

        // También cuenta un contacto físico de la mano al final de Light 1,
        // cuando ya terminó el acercamiento inicial.
        EnemyHealth health = GetLivingDrone(other);
        if (health == null)
        {
            return;
        }

        Target = other;
        targetHealth = health;
        connected = true;
        HoldTarget(comboHoldSeconds);
    }

    private void HoldTarget(float seconds)
    {
        holdUntil = Time.time + seconds;
        assistUntil = holdUntil;
    }

    public void Clear()
    {
        Target = null;
        targetHealth = null;
        connected = false;
        holdUntil = 0f;
    }
}
