using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Aumenta la presion con el tiempo: permite mas enemigos vivos y reduce la espera
// entre apariciones. Cada enemigo sigue necesitando espacio y una ruta al jugador.
[DisallowMultipleComponent]
public class EnemySpawner : MonoBehaviour
{
    private enum EnemyKind { Soldier, Drone, Tank }

    [System.Serializable]
    private sealed class SpawnSchedule
    {
        public EnemyHealth prefab;
        [Tooltip("Minuto de partida en el que empieza a aparecer este grupo.")]
        [Min(0f)] public float startMinute;
        [Min(0)] public int maxAlive = 1;
        [Min(0.1f)] public float initialInterval = 20f;
        [Min(0.1f)] public float finalInterval = 8f;
        [Tooltip("Minutos desde el inicio del grupo hasta el ritmo final.")]
        [Min(0.1f)] public float rampMinutes = 4f;

        [System.NonSerialized] public float nextSpawnAt;
    }

    [Header("Referencias")]
    [SerializeField] private EnemyHealth enemyPrefab;
    [Tooltip("Si esta vacio, busca el objeto con tag Player.")]
    [SerializeField] private Transform player;

    [Header("Cantidad al inicio y al final")]
    [Tooltip("Enemigos iniciales y limite de vivos al comenzar. Los ya colocados tambien cuentan.")]
    [SerializeField, Min(0)] private int initialEnemyCount = 2;
    [Tooltip("Limite de enemigos vivos cuando se alcanza la presion maxima.")]
    [SerializeField, Min(1)] private int maximumAliveEnemies = 15;

    [Header("Aumento del spawn durante la partida")]
    [Tooltip("Segundos de juego hasta alcanzar el limite y el ritmo finales. Despues se mantienen; no termina la partida.")]
    [SerializeField, Min(1f)] private float timeToMaximumSpawn = 300f;
    [Tooltip("Segundos entre intentos al inicio. Una espera mayor produce menos apariciones.")]
    [SerializeField, Min(0.1f)] private float spawnInterval = 3f;
    [Tooltip("Segundos entre intentos al llegar a la presion maxima. Debe ser menor o igual que el intervalo inicial.")]
    [SerializeField, Min(0.1f)] private float minimumSpawnInterval = 0.5f;

    [Header("Drones y tanques")]
    [SerializeField] private SpawnSchedule drones = new SpawnSchedule
    {
        startMinute = 4f,
        maxAlive = 3
    };
    [SerializeField] private SpawnSchedule tanks = new SpawnSchedule
    {
        startMinute = 6f,
        maxAlive = 2,
        initialInterval = 30f,
        finalInterval = 14f
    };

    [Header("Zona de aparicion alrededor del jugador")]
    [SerializeField, Min(1f)] private float minimumSpawnDistance = 12f;
    [SerializeField, Min(1f)] private float maximumSpawnDistance = 20f;
    [SerializeField, Min(0.1f)] private float minimumSpawnSeparation = 2f;
    [SerializeField, Min(1)] private int placementAttempts = 24;
    [SerializeField] private LayerMask blockingLayers = 1;

    [Header("Enemigos que quedan atras")]
    [Tooltip("Los enemigos mas lejanos se retiran sin contar como una muerte. Liberan cupos para aparecer cerca de la posicion actual del jugador.")]
    [SerializeField, Min(1f)] private float despawnDistance = 90f;

    private readonly List<EnemyHealth> aliveEnemies = new List<EnemyHealth>();
    private NavMeshPath spawnPath;
    private float elapsedTime;
    private float spawnTimer;
    private int currentAliveLimit;
    private float currentSpawnInterval;
    private float nextPlayerSearchTime;

    public int AliveCount => aliveEnemies.Count;
    public float ElapsedTime => elapsedTime;

    // Prepara la ruta reutilizable y calcula el limite y el intervalo iniciales.
    // Asi TrySpawnEnemy conoce el cupo incluso antes de que se ejecute Start.
    private void Awake()
    {
        spawnPath = new NavMeshPath();
        UpdateSpawnDifficulty();
    }

    // Empieza el reloj de este spawner, cuenta los enemigos colocados e intenta
    // completar la cantidad inicial. No elimina enemigos para ajustar esa cantidad.
    private void Start()
    {
        elapsedTime = 0f;
        spawnTimer = 0f;
        drones.nextSpawnAt = 0f;
        tanks.nextSpawnAt = 0f;
        UpdateSpawnDifficulty();

        // Tambien cuenta las capsulas que ya se colocaron bajo este spawner.
        foreach (EnemyHealth enemy in GetComponentsInChildren<EnemyHealth>())
        {
            RegisterEnemy(enemy);
        }
        FindPlayerIfNeeded();
        int missing = currentAliveLimit - CountAlive(EnemyKind.Soldier);
        for (int i = 0; i < missing; i++)
        {
            TrySpawnEnemy(out _);
        }
    }

    // Cada frame avanza el tiempo de juego y actualiza la presion. Al cumplirse
    // la espera actual intenta crear uno. Reinicia la espera aunque no haya cupo
    // o posicion valida, evitando acumular apariciones pendientes de golpe.
    private void Update()
    {
        RemoveMissingEnemies();
        FindPlayerIfNeeded();
        if (Time.timeScale <= 0f)
        {
            return;
        }

        RemoveDistantEnemies();
        elapsedTime += Time.deltaTime;
        UpdateSpawnDifficulty();

        spawnTimer += Time.deltaTime;
        if (spawnTimer >= currentSpawnInterval)
        {
            spawnTimer = 0f;
            TrySpawnEnemy(out _);
        }

        UpdateTimedSpawn(drones);
        UpdateTimedSpawn(tanks);
    }

    // Convierte el tiempo transcurrido en un avance de 0 (inicio) a 1 (maximo).
    // Con ese avance sube el limite de vivos y baja la espera entre apariciones.
    // El limite aumenta por numeros enteros; al llegar al tiempo final ambos valores
    // quedan estables. La cantidad realmente presente tambien depende de las bajas y del espacio.
    private void UpdateSpawnDifficulty()
    {
        float duration = Mathf.Max(1f, timeToMaximumSpawn);
        float progress = Mathf.Clamp01(elapsedTime / duration);

        int finalLimit = Mathf.Max(1, maximumAliveEnemies);
        int initialLimit = Mathf.Clamp(initialEnemyCount, 0, finalLimit);
        currentAliveLimit = Mathf.FloorToInt(Mathf.Lerp(initialLimit, finalLimit, progress));

        float initialInterval = Mathf.Max(0.1f, spawnInterval);
        float finalInterval = Mathf.Clamp(minimumSpawnInterval, 0.1f, initialInterval);
        currentSpawnInterval = Mathf.Lerp(initialInterval, finalInterval, progress);
    }

    // Al llegar a su minuto, el grupo intenta aparecer y empieza a acelerar.
    private void UpdateTimedSpawn(SpawnSchedule group)
    {
        float startAt = group.startMinute * 60f;
        if (group.prefab == null || group.maxAlive <= 0 ||
            elapsedTime < startAt || elapsedTime < group.nextSpawnAt)
        {
            return;
        }

        float rampSeconds = Mathf.Max(0.1f, group.rampMinutes * 60f);
        float progress = Mathf.Clamp01((elapsedTime - startAt) / rampSeconds);
        float interval = Mathf.Max(0.1f, Mathf.Lerp(group.initialInterval, group.finalInterval, progress));

        group.nextSpawnAt = elapsedTime + interval;
        TrySpawnPrefab(group.prefab, group.maxAlive, out _);
    }

    // Intenta crear un enemigo si hay jugador, prefab y cupo disponible.
    // Prueba posiciones aleatorias, exige suelo navegable, espacio y ruta completa.
    // Devuelve true y entrega el nuevo enemigo en spawned si lo consigue;
    // si no encuentra una posicion valida tras los intentos, devuelve false.
    public bool TrySpawnEnemy(out EnemyHealth spawned)
    {
        return TrySpawnPrefab(enemyPrefab, currentAliveLimit, out spawned);
    }

    private bool TrySpawnPrefab(EnemyHealth prefab, int aliveLimit, out EnemyHealth spawned)
    {
        spawned = null;
        RemoveMissingEnemies();
        if (!Application.isPlaying || !isActiveAndEnabled || Time.timeScale <= 0f ||
            prefab == null || player == null || !player.gameObject.activeInHierarchy ||
            CountAlive(GetEnemyKind(prefab)) >= aliveLimit)
        {
            return false;
        }

        NavMeshAgent prefabAgent = prefab.GetComponent<NavMeshAgent>();
        DroneBody droneBody = prefab.GetComponent<DroneBody>();
        CapsuleCollider playerBody = droneBody != null ? player.GetComponent<CapsuleCollider>() : null;
        if (droneBody != null && playerBody == null)
        {
            return false;
        }
        var filter = new NavMeshQueryFilter
        {
            agentTypeID = prefabAgent.agentTypeID,
            areaMask = prefabAgent.areaMask
        };
        if (!TryFindPlayerFloor(droneBody != null, filter, out NavMeshHit playerFloor))
        {
            return false;
        }

        float minimum = Mathf.Max(1f, minimumSpawnDistance);
        float maximum = Mathf.Max(minimum, maximumSpawnDistance);
        // Cada vuelta prueba otro punto en el anillo permitido alrededor del jugador.
        for (int attempt = 0; attempt < placementAttempts; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float distance = Mathf.Sqrt(Random.Range(minimum * minimum, maximum * maximum));
            Vector3 candidate = playerFloor.position +
                new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * distance;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, filter))
            {
                continue;
            }
            Vector3 fromPlayer = hit.position - playerFloor.position;
            fromPlayer.y = 0f;
            if (fromPlayer.sqrMagnitude < minimum * minimum ||
                fromPlayer.sqrMagnitude > maximum * maximum ||
                !HasSpace(hit.position, prefabAgent) ||
                !NavMesh.CalculatePath(hit.position, playerFloor.position, filter, spawnPath) ||
                spawnPath.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            // Una calle libre puede tener un puente o una cornisa a la altura del dron.
            if (droneBody != null && !droneBody.HasFlightSpace(hit.position, playerBody, blockingLayers))
            {
                continue;
            }

            Vector3 position = hit.position + Vector3.up * prefabAgent.baseOffset;
            spawned = SpawnAt(prefab, position, -fromPlayer);
            RegisterEnemy(spawned);
            return true;
        }
        return false;
    }

    private bool TryFindPlayerFloor(bool spawningDrone, NavMeshQueryFilter filter, out NavMeshHit playerFloor)
    {
        // Al saltar, la Quimera puede superar los 4 m de búsqueda del NavMesh.
        Vector3 searchOrigin = player.position;
        if (spawningDrone && player.TryGetComponent<PlayerMovement>(out PlayerMovement movement) &&
            !movement.IsGrounded && movement.TryGetGroundBelow(60f, out RaycastHit ground))
        {
            searchOrigin = ground.point;
        }
        return NavMesh.SamplePosition(searchOrigin, out playerFloor, 4f, filter);
    }

    private EnemyHealth SpawnAt(EnemyHealth prefab, Vector3 position, Vector3 lookDirection)
    {
        EnemyHealth spawned = Instantiate(prefab, position, Quaternion.LookRotation(lookDirection), transform);
        if (spawned.TryGetComponent<DroneFollow>(out DroneFollow drone))
        {
            drone.SetTarget(player);
        }
        if (spawned.TryGetComponent<TankAttack>(out TankAttack tank))
        {
            tank.SetTarget(player.GetComponent<PlayerHealth>());
        }
        return spawned;
    }

    // Comprueba que una posible aparicion no quede pegada a otro enemigo ni
    // dentro de un obstaculo. Usa una capsula del tamaño del agente para probarlo.
    // Devuelve true si la posicion tiene espacio suficiente.
    private bool HasSpace(Vector3 floor, NavMeshAgent prefabAgent)
    {
        foreach (EnemyChase other in EnemyChase.ActiveEnemies)
        {
            if (other == null)
            {
                continue;
            }
            Vector3 delta = other.transform.position - floor;
            delta.y = 0f;
            float spacing = Mathf.Max(minimumSpawnSeparation, other.MinimumSeparation);
            if (delta.sqrMagnitude < spacing * spacing)
            {
                return false;
            }
        }

        float radius = prefabAgent.radius;
        float height = Mathf.Max(prefabAgent.height, radius * 2f);
        Vector3 bottom = floor + Vector3.up * (radius + 0.12f);
        Vector3 top = floor + Vector3.up * (height - radius + 0.12f);
        return !Physics.CheckCapsule(bottom, top, radius, blockingLayers,
            QueryTriggerInteraction.Ignore);
    }

    // Busca el objeto con etiqueta Player solo si la referencia falta o esta inactiva.
    // Limita la busqueda a una vez por segundo mientras no lo encuentra.
    private void FindPlayerIfNeeded()
    {
        if ((player != null && player.gameObject.activeInHierarchy) ||
            Time.time < nextPlayerSearchTime)
        {
            return;
        }
        nextPlayerSearchTime = Time.time + 1f;
        GameObject found = GameObject.FindGameObjectWithTag("Player");
        player = found != null ? found.transform : null;
    }

    private static EnemyKind GetEnemyKind(EnemyHealth enemy)
    {
        if (enemy.TryGetComponent<DroneFollow>(out _))
        {
            return EnemyKind.Drone;
        }
        if (enemy.TryGetComponent<TankAttack>(out _))
        {
            return EnemyKind.Tank;
        }

        return EnemyKind.Soldier;
    }

    private int CountAlive(EnemyKind kind)
    {
        int count = 0;
        foreach (EnemyHealth enemy in aliveEnemies)
        {
            if (enemy != null && GetEnemyKind(enemy) == kind)
            {
                count++;
            }
        }
        return count;
    }

    // Añade un enemigo vivo a la cuenta una sola vez y escucha su evento Died.
    // Sirve tanto para enemigos ya colocados como para los creados durante la partida.
    private void RegisterEnemy(EnemyHealth enemy)
    {
        if (enemy == null || enemy.IsDead || aliveEnemies.Contains(enemy))
        {
            return;
        }
        aliveEnemies.Add(enemy);
        enemy.Died += OnEnemyDied;
    }

    // EnemyHealth la llama mediante Died. Deja de escuchar al enemigo muerto
    // y lo elimina de la cuenta para que quede un hueco para otra aparicion.
    private void OnEnemyDied(EnemyHealth enemy)
    {
        enemy.Died -= OnEnemyDied;
        aliveEnemies.Remove(enemy);
    }

    // Si el jugador escapa, retira los enemigos que quedan demasiado lejos.
    // No emite Died: es una retirada por distancia, no una baja causada por el jugador.
    // Asi quedan cupos para nuevas apariciones alrededor de la posicion actual.
    private void RemoveDistantEnemies()
    {
        if (player == null || !player.gameObject.activeInHierarchy)
        {
            return;
        }

        // La retirada siempre queda fuera del anillo donde pueden aparecer enemigos.
        float outerSpawnDistance = Mathf.Max(minimumSpawnDistance, maximumSpawnDistance);
        float distanceLimit = Mathf.Max(despawnDistance,
            outerSpawnDistance + Mathf.Max(1f, minimumSpawnSeparation));
        for (int i = aliveEnemies.Count - 1; i >= 0; i--)
        {
            EnemyHealth enemy = aliveEnemies[i];
            Vector3 offset = enemy.transform.position - player.position;
            offset.y = 0f;
            if (offset.sqrMagnitude <= distanceLimit * distanceLimit)
            {
                continue;
            }

            enemy.Died -= OnEnemyDied;
            aliveEnemies.RemoveAt(i);
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }
    }

    // Quita de la cuenta los enemigos eliminados, inactivos o muertos que aun
    // permanezcan registrados. Recorre la lista al reves para poder borrar entradas.
    private void RemoveMissingEnemies()
    {
        for (int i = aliveEnemies.Count - 1; i >= 0; i--)
        {
            EnemyHealth enemy = aliveEnemies[i];
            if (enemy != null && enemy.gameObject.activeInHierarchy && !enemy.IsDead)
            {
                continue;
            }
            if (enemy != null)
            {
                enemy.Died -= OnEnemyDied;
            }
            aliveEnemies.RemoveAt(i);
        }
    }

    // Unity lo llama al destruir el spawner. Retira sus escuchas de los enemigos
    // que quedan para que no intenten avisar a un spawner que ya no existe.
    private void OnDestroy()
    {
        foreach (EnemyHealth enemy in aliveEnemies)
        {
            if (enemy != null)
            {
                enemy.Died -= OnEnemyDied;
            }
        }
    }
}
