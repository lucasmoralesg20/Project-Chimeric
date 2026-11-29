using UnityEngine;
using UnityEngine.SceneManagement;

// Mantiene una cantidad fija de efectos de particulas y fuentes de audio reutilizables.
// Un pool guarda esas copias para usarlas varias veces en lugar de crear una por golpe.
[DisallowMultipleComponent]
public class ImpactEffectPool : MonoBehaviour
{
    [Header("Particulas reutilizadas")]
    [SerializeField] private ParticleSystem effectPrefab;
    [SerializeField, Range(1, 24)] private int capacity = 12;
    [SerializeField, Min(0f)] private float surfaceOffset = 0.08f;

    [Header("Audio de prototipo")]
    [SerializeField] private AudioClip hitSound;
    [SerializeField] private AudioClip breakSound;
    [SerializeField] private AudioClip landingSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.25f;
    [SerializeField, Range(1, 8)] private int voiceCount = 4;

    private GameObject poolRoot;
    private ParticleSystem[] particles;
    private AudioSource[] voices;
    private int nextParticle;
    private int nextVoice;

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
    // prepara las copias de particulas apagadas y las fuentes de audio reutilizables.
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

        voices = new AudioSource[voiceCount];
        for (int i = 0; i < voices.Length; i++)
        {
            var voice = new GameObject("Impact voice " + i);
            voice.transform.SetParent(poolRoot.transform, false);
            voices[i] = voice.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
            voices[i].spatialBlend = 0.65f;
            voices[i].minDistance = 4f;
            voices[i].maxDistance = 45f;
            voices[i].rolloffMode = AudioRolloffMode.Linear;
        }
    }

    // PlayerFeedback la llama para mostrar un impacto en point, orientado segun normal.
    // El tipo kind elige tamaño y color, y playSound decide si tambien debe sonar.
    // Busca una particula libre y la reutiliza. Devuelve true si la reproduce;
    // si estan todas ocupadas devuelve false, aunque el sonido puede haber sonado.
    public bool Play(Vector3 point, Vector3 normal, ImpactKind kind, bool playSound)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || particles == null || Time.timeScale <= 0f)
        {
            return false;
        }

        // El audio tiene sus propios cupos, independientes de las particulas ocupadas.
        if (playSound)
        {
            PlaySound(point, kind);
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
            float size = kind == ImpactKind.Hit ? 0.7f : kind == ImpactKind.Break ? 1f : 1.15f;
            normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
            particle.transform.SetPositionAndRotation(point + normal * surfaceOffset,
                Quaternion.LookRotation(normal));
            particle.transform.localScale = Vector3.one * size;
            var main = particle.main;
            main.startColor = kind == ImpactKind.Break
                ? new Color(1f, 0.8f, 0.25f, 1f)
                : new Color(1f, 0.92f, 0.65f, 0.85f);
            particle.gameObject.SetActive(true);
            particle.Play(true);
            return true;
        }

        // Si no queda un efecto libre, se omiten estas particulas para respetar el limite.
        return false;
    }

    // Elige el sonido de golpe, rotura o aterrizaje y lo coloca en el punto del impacto.
    // Reutiliza la siguiente fuente de audio, cortando su sonido anterior si lo habia,
    // y varia un poco el tono para que los impactos no suenen siempre identicos.
    private void PlaySound(Vector3 point, ImpactKind kind)
    {
        AudioClip clip = kind == ImpactKind.Hit ? hitSound : kind == ImpactKind.Break ? breakSound : landingSound;
        if (clip == null || voices.Length == 0)
        {
            return;
        }

        AudioSource voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        voice.Stop();
        voice.transform.position = point;
        voice.clip = clip;
        voice.volume = volume;
        voice.pitch = Random.Range(0.94f, 1.06f) * (kind == ImpactKind.Landing ? 0.8f : 1f);
        voice.Play();
    }

    // Al deshabilitarse, detiene y vacia las particulas y para todos los sonidos
    // para que los efectos del pool no sigan reproduciendose por su cuenta.
    private void OnDisable()
    {
        if (particles != null)
        {
            foreach (ParticleSystem particle in particles)
            {
                if (particle != null) particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        if (voices != null)
        {
            foreach (AudioSource voice in voices)
            {
                if (voice != null) voice.Stop();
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
