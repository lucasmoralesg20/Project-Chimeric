using UnityEngine;
using Unity.Cinemachine;

// Convierte los avisos de impacto de PlayerFeedback en una sacudida breve
// usando Cinemachine. El impulso se suma al seguimiento y a la colision.
public class CameraImpactFeedback : MonoBehaviour
{
    [SerializeField] private PlayerFeedback playerFeedback;
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float duration = 0.16f;
    [SerializeField] private Vector3 positionStrength = new Vector3(0.07f, 0.05f, 0f);
    [SerializeField] private float maximumImpulse = 1.6f;

    // Al habilitarse, empieza a escuchar las peticiones CameraImpulse de PlayerFeedback.
    private void OnEnable()
    {
        playerFeedback.CameraImpulse += PlayImpulse;
    }

    // PlayerFeedback llama mediante su evento CameraImpulse. Cinemachine recibe
    // la intensidad y aplica una sacudida sin mover directamente el Transform.
    public void PlayImpulse(float strength)
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }

        strength = Mathf.Clamp(strength, 0f, maximumImpulse);
        impulseSource.ImpulseDefinition.ImpulseDuration = duration;
        impulseSource.GenerateImpulseWithVelocity(positionStrength * strength);
    }

    // Al deshabilitarse, deja de escuchar los impactos del jugador.
    private void OnDisable()
    {
        playerFeedback.CameraImpulse -= PlayImpulse;
    }
}
