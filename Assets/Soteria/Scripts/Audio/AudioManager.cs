using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class AudioManager : MonoBehaviour
{
    [Serializable]
    private sealed class SoundEffect
    {
        public string id;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 1f)] public float spatialBlend = 1f;
        [Range(0f, 0.3f)] public float pitchVariation = 0.04f;
        [Tooltip("Tiempo mínimo entre reproducciones de este sonido, en segundos.")]
        [Min(0f)] public float minimumInterval;

        [NonSerialized] public int lastClipIndex = -1;
        [NonSerialized] public float nextPlayTime;
    }

    [Serializable]
    private sealed class SceneMusic
    {
        public string sceneName;
        public AudioClip clip;
    }

    [Header("Música")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.34f;
    [SerializeField] private SceneMusic[] sceneMusic = Array.Empty<SceneMusic>();

    [Header("Efectos")]
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.85f;
    [SerializeField, Min(1)] private int voiceCount = 24;
    [SerializeField] private SoundEffect[] soundEffects = Array.Empty<SoundEffect>();

    private static AudioManager instance;
    private readonly Dictionary<string, SoundEffect> soundsById = new();
    private readonly HashSet<string> reportedMissingSounds = new();
    private AudioSource musicSource;
    private AudioSource[] voices;
    private int nextVoice;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadManager()
    {
        var prefab = Resources.Load<GameObject>("AudioManager");
        if (prefab == null)
        {
            Debug.LogError("Falta el prefab Resources/AudioManager.");
            return;
        }

        Instantiate(prefab);
    }

    private void Awake()
    {
        if (instance != null)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        foreach (SoundEffect sound in soundEffects)
        {
            if (string.IsNullOrWhiteSpace(sound.id) || sound.clips == null || sound.clips.Length == 0 ||
                Array.Exists(sound.clips, clip => clip == null))
            {
                Debug.LogWarning($"Revisa el ID y la lista de clips del SFX '{sound.id}'.", this);
                continue;
            }

            if (!soundsById.TryAdd(sound.id, sound))
            {
                Debug.LogWarning($"El ID de SFX '{sound.id}' está repetido.", this);
            }
            sound.lastClipIndex = -1;
        }

        musicSource = CreateSource("Music");
        musicSource.loop = true;
        musicSource.volume = musicVolume;
        musicSource.priority = 0;

        voices = new AudioSource[voiceCount];
        for (int i = 0; i < voices.Length; i++)
        {
            AudioSource voice = CreateSource($"SFX {i + 1}");
            voice.dopplerLevel = 0f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 5f;
            voice.maxDistance = 55f;
            voices[i] = voice;
        }

        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    private void Start()
    {
        if (instance == this)
        {
            PlaySceneMusic(SceneManager.GetActiveScene().name);
        }
    }

    public static void PlaySfx(string id, Vector3 position)
    {
        if (instance != null && !string.IsNullOrWhiteSpace(id))
        {
            instance.PlaySound(id, position);
        }
    }

    // El emisor vive en el objeto que se mueve y decide cuándo detener el loop.
    public static void PlayLoop(string id, AudioSource emitter)
    {
        if (instance == null || emitter == null || string.IsNullOrWhiteSpace(id) ||
            !instance.TryGetSound(id, out SoundEffect sound))
        {
            return;
        }

        emitter.loop = true;
        instance.SetSound(emitter, sound);
    }

    private void PlaySound(string id, Vector3 position)
    {
        if (!TryGetSound(id, out SoundEffect sound) || Time.unscaledTime < sound.nextPlayTime)
        {
            return;
        }

        sound.nextPlayTime = Time.unscaledTime + sound.minimumInterval;
        AudioSource voice = TakeVoice();
        voice.transform.position = position;
        SetSound(voice, sound);
    }

    private bool TryGetSound(string id, out SoundEffect sound)
    {
        if (soundsById.TryGetValue(id, out sound))
        {
            return true;
        }
        if (reportedMissingSounds.Add(id))
        {
            Debug.LogWarning($"No hay un SFX configurado con el ID '{id}'.", this);
        }
        return false;
    }

    private void SetSound(AudioSource voice, SoundEffect sound)
    {
        int clipIndex = 0;
        if (sound.clips.Length > 1)
        {
            // Sortea todos los clips salvo el que acaba de sonar.
            int previous = sound.lastClipIndex;
            clipIndex = UnityEngine.Random.Range(0, sound.clips.Length - (previous >= 0 ? 1 : 0));
            if (previous >= 0 && clipIndex >= previous)
            {
                clipIndex++;
            }
        }
        sound.lastClipIndex = clipIndex;

        voice.clip = sound.clips[clipIndex];
        voice.volume = sound.volume * sfxVolume;
        voice.pitch = 1f + UnityEngine.Random.Range(-sound.pitchVariation, sound.pitchVariation);
        voice.spatialBlend = sound.spatialBlend;
        voice.Play();
    }

    private AudioSource TakeVoice()
    {
        for (int i = 0; i < voices.Length; i++)
        {
            int index = (nextVoice + i) % voices.Length;
            if (!voices[index].isPlaying)
            {
                nextVoice = (index + 1) % voices.Length;
                return voices[index];
            }
        }

        // Si todas están ocupadas, recupera una fuente para el evento que acaba de ocurrir.
        AudioSource voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        voice.Stop();
        return voice;
    }

    private void OnActiveSceneChanged(Scene previous, Scene current)
    {
        foreach (AudioSource voice in voices)
        {
            voice.Stop();
            voice.clip = null;
        }
        foreach (SoundEffect sound in soundsById.Values)
        {
            sound.nextPlayTime = 0f;
        }

        PlaySceneMusic(current.name);
    }

    private void PlaySceneMusic(string sceneName)
    {
        AudioClip clip = Array.Find(sceneMusic, track => track.sceneName == sceneName)?.clip;
        if (musicSource.clip == clip)
        {
            return;
        }

        musicSource.Stop();
        musicSource.clip = clip;
        if (clip != null)
        {
            musicSource.Play();
        }
    }

    private AudioSource CreateSource(string sourceName)
    {
        var child = new GameObject(sourceName);
        child.transform.SetParent(transform, false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        return source;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            instance = null;
        }
    }
}
