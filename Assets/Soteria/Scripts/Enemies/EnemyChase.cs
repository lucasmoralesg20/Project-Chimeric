using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Persigue al jugador repartiendo a los enemigos en puestos a su alrededor.
// Usa NavMeshAgent para seguir rutas sobre el NavMesh, el suelo marcado como navegable.
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyChase : MonoBehaviour
{
    [Tooltip("Objetivo opcional. Si esta vacio, busca un objeto con el tag Player.")]
    [SerializeField] private Transform target;
    [SerializeField, Min(0.05f)] private float destinationUpdateInterval = 0.2f;
    [Tooltip("Distancia maxima para encontrar suelo navegable cerca del jugador, incluso al saltar.")]
    [SerializeField, Min(0.1f)] private float targetProjectionDistance = 4f;

    [Header("Posiciones alrededor del jugador")]
    [SerializeField, Min(1f)] private float surroundDistance = 3f;
    [SerializeField, Range(3, 16)] private int positionsPerRing = 8;
    [SerializeField, Min(0.1f)] private float approachProjectionDistance = 1.5f;

    [Header("Separacion entre enemigos")]
    [SerializeField, Min(0.1f)] private float minimumSeparation = 2f;
    [SerializeField, Min(0f)] private float separationStrength = 1.5f;

    private const float TargetSearchInterval = 1f;
    private static readonly List<EnemyChase> activeEnemies = new List<EnemyChase>();

    private NavMeshAgent agent;
    private EnemyKnockback knockback;
    private EnemyAttack attack;
    private NavMeshPath approachPath;
    private float nextDestinationUpdateTime;
    private float nextTargetSearchTime;
    private Transform slotTarget;
    private int approachSlot = -1;

    // Lista compartida de enemigos habilitados. Sirve para repartir puestos,
    // mantener separacion y comprobar espacios libres al crear mas enemigos.
    public static IReadOnlyList<EnemyChase> ActiveEnemies => activeEnemies;
    public float MinimumSeparation => minimumSeparation;
    public Transform Target => target;
    public int ApproachSlot => approachSlot;
    public Vector3 ApproachPosition { get; private set; }

    // Unity limpia esta lista compartida al inicializar la partida, incluso si
    // el Editor conserva las variables estaticas entre entradas a Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        activeEnemies.Clear();
    }

    // Unity lo llama una vez. Busca navegacion, empuje y ataque, prepara la ruta
    // reutilizable y asegura un radio de agente acorde a la separacion deseada.
    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        knockback = GetComponent<EnemyKnockback>();
        attack = GetComponent<EnemyAttack>();
        approachPath = new NavMeshPath();
        agent.radius = Mathf.Max(agent.radius, minimumSeparation * 0.5f);
    }

    // Al habilitarse, añade este enemigo a la lista compartida y deja pendientes
    // una nueva busqueda de objetivo y la eleccion de un puesto de aproximacion.
    private void OnEnable()
    {
        nextDestinationUpdateTime = 0f;
        nextTargetSearchTime = 0f;
        approachSlot = -1;
        slotTarget = null;
        if (!activeEnemies.Contains(this))
        {
            activeEnemies.Add(this);
        }
    }

    // Cada frame comprueba si puede perseguir. Cede el movimiento al ataque
    // o al empuje, busca al jugador si hace falta y elige un puesto libre.
    // Solo recalcula el destino cada cierto intervalo, no en todos los frames.
    private void Update()
    {
        if (!agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        if ((knockback != null && knockback.IsActive) ||
            (attack != null && attack.BlocksMovement))
        {
            StopChasing();
            agent.isStopped = true;
            return;
        }
        if (agent.isStopped)
        {
            agent.isStopped = false;
        }

        if (target == null || !target.gameObject.activeInHierarchy)
        {
            StopChasing();
            if (Time.time < nextTargetSearchTime)
            {
                return;
            }

            FindPlayer();
            if (target == null)
            {
                return;
            }
        }

        if (slotTarget != target || approachSlot < 0)
        {
            approachSlot = -1;
            slotTarget = target;
            approachSlot = ChooseApproachSlot();
            agent.avoidancePriority = 50 - approachSlot % 40;
        }

        FacePlayerWhenStopped();
        if (Time.time < nextDestinationUpdateTime)
        {
            return;
        }

        nextDestinationUpdateTime = Time.time + destinationUpdateInterval;
        UpdateDestination();
    }

    // Update la llama al cumplirse el intervalo de ruta. Busca una posicion
    // navegable cerca del siguiente paso hacia su puesto y pide una ruta completa.
    // Si no puede llegar al puesto, intenta acercarse al suelo bajo el jugador.
    private void UpdateDestination()
    {
        var filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };

        Vector3 desired = GetApproachWaypoint() + GetSeparationOffset();
        if (NavMesh.SamplePosition(desired, out NavMeshHit approach,
                approachProjectionDistance, filter) &&
            agent.CalculatePath(approach.position, approachPath) &&
            approachPath.status == NavMeshPathStatus.PathComplete)
        {
            ApproachPosition = approach.position;
            if (!agent.SetPath(approachPath))
            {
                StopChasing();
            }
            return;
        }

        // Si una pared bloquea el puesto, se acerca por la ruta disponible.
        if (!NavMesh.SamplePosition(target.position, out NavMeshHit hit,
                targetProjectionDistance, filter) || !agent.SetDestination(hit.position))
        {
            StopChasing();
        }
    }

    // Devuelve el numero del puesto libre mas cercano en el primer anillo disponible.
    // Consulta los puestos ocupados por otros enemigos del mismo objetivo para
    // evitar que todos intenten pararse exactamente en el mismo punto.
    private int ChooseApproachSlot()
    {
        // Se ocupa el anillo interior antes de crear puestos en otro mas lejano.
        for (int ring = 0; ring <= activeEnemies.Count / positionsPerRing; ring++)
        {
            int bestSlot = -1;
            float bestDistance = float.PositiveInfinity;
            for (int position = 0; position < positionsPerRing; position++)
            {
                int candidate = ring * positionsPerRing + position;
                bool occupied = false;
                foreach (EnemyChase other in activeEnemies)
                {
                    if (other != this && other != null && other.slotTarget == target &&
                        other.approachSlot == candidate)
                    {
                        occupied = true;
                        break;
                    }
                }
                if (occupied)
                {
                    continue;
                }

                Vector3 offset = GetSlotPosition(candidate) - transform.position;
                offset.y = 0f;
                if (offset.sqrMagnitude < bestDistance)
                {
                    bestDistance = offset.sqrMagnitude;
                    bestSlot = candidate;
                }
            }
            if (bestSlot >= 0)
            {
                return bestSlot;
            }
        }
        return activeEnemies.Count;
    }

    // Convierte el numero de puesto en una posicion del mundo alrededor del jugador.
    // Reparte los puestos por angulo y aleja los anillos exteriores lo suficiente
    // para respetar la separacion minima entre vecinos.
    private Vector3 GetSlotPosition(int slot)
    {
        int ring = slot / positionsPerRing;
        float angle = slot % positionsPerRing * Mathf.PI * 2f / positionsPerRing;
        // La cuerda entre dos puestos vecinos tambien debe respetar la separacion.
        float radius = Mathf.Max(surroundDistance,
            minimumSeparation / (2f * Mathf.Sin(Mathf.PI / positionsPerRing)));
        radius += ring * minimumSeparation;
        return target.position + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
    }

    // Calcula el siguiente punto de aproximacion, que puede ser distinto del puesto.
    // Primero acerca al enemigo por fuera del grupo y despues lo rodea poco a poco
    // hasta alinearlo con su puesto, evitando cruzar directamente entre sus vecinos.
    private Vector3 GetApproachWaypoint()
    {
        Vector3 slot = GetSlotPosition(approachSlot);
        Vector3 fromPlayer = transform.position - target.position;
        fromPlayer.y = 0f;
        Vector3 slotDirection = slot - target.position;
        slotDirection.y = 0f;
        float outsideRadius = slotDirection.magnitude + minimumSeparation * 1.5f;
        if (fromPlayer.sqrMagnitude < 0.001f)
        {
            return slot;
        }

        Vector3 direction = fromPlayer.normalized;
        if (fromPlayer.magnitude > outsideRadius + 1f)
        {
            return target.position + direction * outsideRadius;
        }

        // Se alinea por fuera del grupo antes de entrar a su puesto.
        float angle = Vector3.SignedAngle(direction, slotDirection, Vector3.up);
        if (Mathf.Abs(angle) > 15f)
        {
            Vector3 around = Quaternion.AngleAxis(Mathf.Clamp(angle, -25f, 25f),
                Vector3.up) * direction;
            return target.position + around * outsideRadius;
        }
        return slot;
    }

    // Calcula una correccion de destino para alejarse de enemigos demasiado cercanos.
    // Suma direcciones de separacion y limita su tamaño; UpdateDestination añade
    // esta correccion al punto al que iba a caminar.
    private Vector3 GetSeparationOffset()
    {
        Vector3 separation = Vector3.zero;
        foreach (EnemyChase other in activeEnemies)
        {
            if (other == null || other == this ||
                Mathf.Abs(other.transform.position.y - transform.position.y) > agent.height)
            {
                continue;
            }

            Vector3 away = transform.position - other.transform.position;
            away.y = 0f;
            float distance = away.magnitude;
            if (distance >= minimumSeparation)
            {
                continue;
            }
            if (distance < 0.001f)
            {
                float angle = approachSlot * Mathf.PI * 2f / positionsPerRing;
                away = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            }
            else
            {
                away /= distance;
            }
            separation += away * (minimumSeparation - distance);
        }
        return Vector3.ClampMagnitude(separation, minimumSeparation) * separationStrength;
    }

    // Update la llama para mantener al enemigo mirando al jugador al quedarse quieto.
    // Si esta caminando, deja que la navegacion controle su orientacion.
    private void FacePlayerWhenStopped()
    {
        if (agent.velocity.sqrMagnitude > 0.05f)
        {
            return;
        }
        Vector3 direction = target.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), agent.angularSpeed * Time.deltaTime);
        }
    }

    // Busca el objeto con la etiqueta Player y lo guarda como objetivo.
    // Programa una espera antes de repetir la busqueda si aun no existe.
    private void FindPlayer()
    {
        nextTargetSearchTime = Time.time + TargetSearchInterval;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        target = player != null ? player.transform : null;
    }

    // Borra la ruta pendiente si el agente esta sobre el NavMesh.
    // Se usa al perder al objetivo, no encontrar ruta o ceder el control del movimiento.
    private void StopChasing()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh &&
            (agent.hasPath || agent.pathPending))
        {
            agent.ResetPath();
        }
    }

    // Al deshabilitarse, sale de la lista compartida, libera su puesto y borra la ruta.
    // Asi otros enemigos pueden utilizar ese sitio y no cuentan a este como vecino.
    private void OnDisable()
    {
        activeEnemies.Remove(this);
        approachSlot = -1;
        slotTarget = null;
        StopChasing();
    }
}
