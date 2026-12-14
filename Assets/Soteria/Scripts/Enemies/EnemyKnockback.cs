using UnityEngine;
using UnityEngine.AI;

// Empuja al enemigo al recibir un golpe usando su NavMeshAgent.
// Respeta los bordes del suelo navegable y reduce el empuje de forma gradual.
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyKnockback : MonoBehaviour
{
    [SerializeField, Min(0f)] private float pushDistance = 1.8f;
    [SerializeField, Min(0.01f)] private float duration = 0.22f;
    [Tooltip("Alarga solo el empuje del dash para que sea menos brusco.")]
    [SerializeField, Min(1f)] private float dashDurationMultiplier = 1.2f;

    private NavMeshAgent agent;
    private Vector3 direction;
    private float distance;
    private float elapsed;
    private float activeDuration;

    public bool IsActive { get; private set; }

    // Unity lo llama una vez para guardar el agente que movera durante el empuje.
    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    // EnemyHealth la llama al recibir un golpe. Prepara un empuje horizontal
    // en pushDirection y multiplica la distancia segun bloqueo o rotura del escudo.
    // Detiene la ruta normal; Update realizara el desplazamiento durante varios frames.
    public void Apply(Vector3 pushDirection, float multiplier = 1f, bool isDash = false)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !agent.enabled ||
            !agent.isOnNavMesh || multiplier <= 0f)
        {
            return;
        }
        pushDirection.y = 0f;
        if (pushDirection.sqrMagnitude < 0.001f)
        {
            return;
        }

        direction = pushDirection.normalized;
        distance = pushDistance * multiplier;
        activeDuration = Mathf.Max(0.01f, duration * (isDash ? dashDurationMultiplier : 1f));
        elapsed = 0f;
        IsActive = distance > 0f;
        if (IsActive)
        {
            agent.ResetPath();
            agent.isStopped = true;
        }
    }

    // Mientras dura el empuje, mueve al enemigo una parte de la distancia cada frame.
    // Empieza rapido y termina frenando; recorta el avance si encuentra un borde
    // del NavMesh para que el golpe no lo expulse fuera del suelo navegable.
    private void Update()
    {
        if (!IsActive || !agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }
        float previous = elapsed / activeDuration;
        elapsed = Mathf.Min(activeDuration, elapsed + Time.deltaTime);
        float current = elapsed / activeDuration;
        // El impulso empieza fuerte y se frena; la distancia no depende de los FPS.
        float fraction = (2f * current - current * current) -
            (2f * previous - previous * previous);
        Vector3 offset = direction * (distance * fraction);
        if (agent.Raycast(agent.nextPosition + offset, out NavMeshHit edge))
        {
            Vector3 toEdge = edge.position - agent.nextPosition;
            toEdge.y = 0f;
            offset = Vector3.ClampMagnitude(offset, Mathf.Max(0f, toEdge.magnitude - 0.02f));
        }
        agent.Move(offset);
        IsActive = elapsed < activeDuration;
    }

    // Al deshabilitarse, cancela el empuje y borra su tiempo acumulado.
    private void OnDisable()
    {
        IsActive = false;
        elapsed = 0f;
    }
}
