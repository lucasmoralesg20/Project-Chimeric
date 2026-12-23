using UnityEngine;
using UnityEngine.SceneManagement;

// Mantiene una cantidad fija de efectos de partículas reutilizables.
// Un pool guarda esas copias para usarlas varias veces en lugar de crear una por golpe.
[DisallowMultipleComponent]
public class ImpactEffectPool : MonoBehaviour
{
    [Header("Particulas reutilizadas")]
    [SerializeField] private ParticleSystem effectPrefab;
    [SerializeField, Range(1, 24)] private int capacity = 12;
    [SerializeField, Min(0f)] private float surfaceOffset = 0.08f;

    private GameObject poolRoot;
    private ParticleSystem[] particles;
    private int nextParticle;

    public int Capacity => capacity;
    // Cuenta cuantos efectos de particulas siguen vivos, incluyendo sus hijos.
    // Consultarla recorre el pool; no crea efectos ni reproduce sonidos.
    public int ActiveEffectCount
    {
        get
        {
            int count = 0;
            if (particles != null)
            {
                foreach (ParticleSystem particle in particles)
                {
                    if (particle != null && particle.IsAlive(true)) count++;
                }
            }
            return count;
        }
    }

    // Unity lo llama una vez. Crea el grupo de efectos en la misma escena,
    // prepara las copias de particulas apagadas.
    // Si falta el prefab de particulas, informa del error y deshabilita el componente.
    private void Awake()
    {
        if (effectPrefab == null)
        {
            Debug.LogError("ImpactEffectPool necesita su prefab de particulas.", this);
            enabled = false;
            return;
        }

        poolRoot = new GameObject("Impact Effects - " + name);
        SceneManager.MoveGameObjectToScene(poolRoot, gameObject.scene);
        particles = new ParticleSystem[capacity];
        for (int i = 0; i < particles.Length; i++)
        {
            particles[i] = Instantiate(effectPrefab, poolRoot.transform);
            particles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles[i].gameObject.SetActive(false);
        }
    }

    // PlayerFeedback la llama para mostrar un impacto en point, orientado segun normal.
    // El tipo kind elige tamaño y color. Devuelve true si pudo reutilizar una particula.
    public bool Play(Vector3 point, Vector3 normal, ImpactKind kind)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Time.timeScale <= 0f)
        {
            return false;
        }

        for (int i = 0; i < particles.Length; i++)
        {
            int index = (nextParticle + i) % particles.Length;
            ParticleSystem particle = particles[index];
            if (particle.IsAlive(true))
            {
                continue;
            }

            nextParticle = (index + 1) % particles.Length;
            float size = kind switch
            {
                ImpactKind.Hit => 0.7f,
                ImpactKind.Break => 1f,
                ImpactKind.DamageTaken => 1f,
                _ => 1.15f
            };
            normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            particle.transform.SetPositionAndRotation(point + normal * surfaceOffset,
                Quaternion.LookRotation(normal));
            particle.transform.localScale = Vector3.one * size;
            var main = particle.main;
            main.startColor = kind switch
            {
                ImpactKind.Break => new Color(1f, 0.8f, 0.25f, 1f),
                ImpactKind.DamageTaken => new Color(1f, 0.32f, 0.27f, 1f),
                _ => new Color(1f, 0.92f, 0.65f, 0.85f)
            };
            particle.gameObject.SetActive(true);
            particle.Play(true);
            return true;
        }

        // Si no queda un efecto libre, se omiten estas particulas para respetar el limite.
        return false;
    }

    // Al deshabilitarse, detiene y vacia las particulas.
    private void OnDisable()
    {
        if (particles != null)
        {
            foreach (ParticleSystem particle in particles)
            {
                if (particle != null) particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    // Unity lo llama al destruir el componente. Elimina tambien el grupo de efectos
    // que creo Awake, porque ese grupo no es hijo de este objeto.
    private void OnDestroy()
    {
        if (poolRoot != null)
        {
            Destroy(poolRoot);
        }
    }
}
