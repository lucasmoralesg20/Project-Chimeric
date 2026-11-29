using DG.Tweening;
using UnityEngine;

// Convierte los avisos de impacto de PlayerFeedback en una sacudida breve
// de posicion y giro de la camara usando DOTween.
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraImpactFeedback : MonoBehaviour
{
    [SerializeField] private PlayerFeedback playerFeedback;
    [SerializeField, Min(0.01f)] private float duration = 0.16f;
    [SerializeField] private Vector3 positionStrength = new Vector3(0.07f, 0.05f, 0f);
    [SerializeField] private Vector3 rotationStrength = new Vector3(0.25f, 0.2f, 0.4f);
    [SerializeField, Range(1, 30)] private int vibrato = 12;
    [SerializeField, Min(0f)] private float maximumImpulse = 1.6f;

    private Camera targetCamera;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private Tween positionTween;
    private Tween rotationTween;
    private bool initialized;

    // Unity lo llama una vez. Guarda la camara y su posicion y giro locales
    // para devolverla exactamente al mismo sitio despues de cada sacudida.
    private void Awake()
    {
        targetCamera = GetComponent<Camera>();
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
        initialized = true;
    }

    // Al habilitarse, empieza a escuchar las peticiones CameraImpulse de PlayerFeedback.
    private void OnEnable()
    {
        if (playerFeedback != null)
        {
            playerFeedback.CameraImpulse += PlayImpulse;
        }
    }

    // Se ejecuta cuando llega CameraImpulse. Cancela la sacudida anterior,
    // limita la intensidad y anima posicion y giro durante el tiempo configurado.
    // Al terminar cada animacion, devuelve ese valor a su estado original.
    public void PlayImpulse(float strength)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !initialized || Time.timeScale <= 0f)
        {
            return;
        }

        CancelFeedback();
        strength = Mathf.Clamp(strength, 0f, maximumImpulse);
        positionTween = targetCamera.DOShakePosition(duration, positionStrength * strength,
                vibrato, 90f, true, ShakeRandomnessMode.Harmonic)
            .SetEase(Ease.Linear)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => transform.localPosition = restPosition);
        rotationTween = targetCamera.DOShakeRotation(duration, rotationStrength * strength,
                vibrato, 90f, true, ShakeRandomnessMode.Harmonic)
            .SetEase(Ease.Linear)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => transform.localRotation = restRotation);
    }

    // Detiene las dos animaciones de sacudida y restaura posicion y giro locales.
    // Se usa antes de otra sacudida y al deshabilitar el componente.
    public void CancelFeedback()
    {
        positionTween?.Kill();
        rotationTween?.Kill();
        if (initialized)
        {
            transform.SetLocalPositionAndRotation(restPosition, restRotation);
        }
    }

    // Al deshabilitarse, deja de escuchar a PlayerFeedback y restaura la camara.
    private void OnDisable()
    {
        if (playerFeedback != null)
        {
            playerFeedback.CameraImpulse -= PlayImpulse;
        }
        CancelFeedback();
    }
}
