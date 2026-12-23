using DG.Tweening;
using UnityEngine;

public class DroneBody : MonoBehaviour
{
    [SerializeField] private Collider bodyCollider;
    [SerializeField] private Material standardFadeMaterial;
    [SerializeField] private float lifetimeAfterDeath = 4f;

    [Header("Vuelo")]
    [Tooltip("Metros sobre la altura de la Quimera. El dron sigue su crecimiento y mantiene la altura durante el salto.")]
    [SerializeField, Min(0f)] private float heightAbovePlayer = 4.45f;

    private Rigidbody body;
    private AudioSource flightAudio;
    private Tween hoverTween;
    private float hoverOffset;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        flightAudio = bodyCollider.gameObject.AddComponent<AudioSource>();
        flightAudio.playOnAwake = false;
        flightAudio.dopplerLevel = 0f;
        flightAudio.rolloffMode = AudioRolloffMode.Linear;
        flightAudio.minDistance = 3f;
        flightAudio.maxDistance = 27f;
    }

    private void OnEnable()
    {
        AudioManager.PlayLoop("DroneBuzz", flightAudio);
    }

    private void OnDisable()
    {
        if (flightAudio != null)
        {
            flightAudio.Stop();
        }
    }

    private void Start()
    {
        // El vaivén se suma a la altura de vuelo, incluso al subir de nivel.
        hoverTween = DOTween.To(() => hoverOffset, value => hoverOffset = value, 0.25f, 0.65f)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetLink(gameObject);
    }

    // La cápsula mide el tamaño de la Quimera incluso cuando está en el aire.
    private float FlightHeight(CapsuleCollider player)
    {
        return player.height * Mathf.Abs(player.transform.lossyScale.y) + heightAbovePlayer;
    }

    public bool HasFlightSpace(Vector3 floor, CapsuleCollider player, LayerMask obstacles)
    {
        // El modelo mide 3,15 m de ancho. Se reserva espacio para girar y flotar.
        Vector3 center = floor + Vector3.up * (FlightHeight(player) + 0.5f);
        return !Physics.CheckSphere(center, 1.65f, obstacles, QueryTriggerInteraction.Ignore);
    }

    public void PositionForPlayer(CapsuleCollider player, float agentOffset)
    {
        // El agente ya está elevado sobre el NavMesh. El modelo lleva el collider y el punto de disparo.
        Transform model = bodyCollider.transform;
        Vector3 position = model.localPosition;
        position.y = FlightHeight(player) - agentOffset + hoverOffset;
        model.localPosition = position;
    }

    public void FallAndFade()
    {
        flightAudio.Stop();
        hoverTween?.Kill();
        bodyCollider.enabled = true;
        body.isKinematic = false;
        body.useGravity = true;

        RendererFade fade = bodyCollider.gameObject.AddComponent<RendererFade>();
        fade.Play(lifetimeAfterDeath, RendererFade.DefaultDuration, null, standardFadeMaterial);

        Destroy(gameObject, lifetimeAfterDeath);
    }
}
