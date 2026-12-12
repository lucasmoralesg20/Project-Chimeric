using DG.Tweening;
using UnityEngine;

public class DroneBody : MonoBehaviour
{
    [SerializeField] private Collider bodyCollider;
    [SerializeField] private Material standardFadeMaterial;
    [SerializeField] private float lifetimeAfterDeath = 4f;

    private Rigidbody body;
    private Tween hoverTween;
    private void Start()
    {
        Transform model = bodyCollider.transform;

        hoverTween = model.DOLocalMoveY(model.localPosition.y + 0.25f, 0.65f)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetLink(gameObject);
    }
    private void Awake()
    {
        body = GetComponent<Rigidbody>();
    }

    public void FallAndFade()
    {
        hoverTween?.Kill();
        bodyCollider.enabled = true;
        body.isKinematic = false;
        body.useGravity = true;

        RendererFade fade = bodyCollider.gameObject.AddComponent<RendererFade>();
        fade.Play(lifetimeAfterDeath, RendererFade.DefaultDuration, null, standardFadeMaterial);

        Destroy(gameObject, lifetimeAfterDeath);
    }
}