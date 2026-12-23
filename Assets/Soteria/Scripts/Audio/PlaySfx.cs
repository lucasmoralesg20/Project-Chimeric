using UnityEngine;

// Permite elegir un SFX para un botón, un trigger o un evento de animación desde el Inspector.
[AddComponentMenu("Chimeric/Audio/Play SFX")]
public sealed class PlaySfx : MonoBehaviour
{
    [SerializeField] private string soundId;

    public void Play()
    {
        PlaySound(soundId);
    }

    public void PlaySound(string id)
    {
        AudioManager.PlaySfx(id, transform.position);
    }
}
