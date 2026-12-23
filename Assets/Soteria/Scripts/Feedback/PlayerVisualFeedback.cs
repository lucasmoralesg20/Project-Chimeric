using DG.Tweening;
using UnityEngine;

// Da peso visual a impactos y aterrizajes mediante un pequeño retroceso,
// una pausa del golpe y una compresion del contenedor visual de la quimera.
// El Animator conserva el control de los huesos y PlayerMovement el de la fisica.
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public class PlayerVisualFeedback : MonoBehaviour
{
    [Header("Visual separado del Rigidbody")]
    [SerializeField] private Transform visualRoot;

    [Header("Reaccion al conectar")]
    [SerializeField, Min(0.01f)] private float recoilDuration = 0.17f;
    [SerializeField, Min(0f)] private float recoilDistance = 0.038f;

    [Header("Reacción al recibir daño")]
    [SerializeField, Min(0.01f)] private float damageRecoilDuration = 0.23f;
    [SerializeField, Min(0f)] private float damageRecoilDistance = 0.17f;

    [Header("Aterrizaje sutil, sin modificar huesos")]
    [SerializeField, Range(0f, 0.05f)] private float maximumSquash = 0.02f;
    [SerializeField, Min(0.05f)] private float landingDuration = 0.1f;

    private Animator animator;
    private bool hasAttackPlaybackRate;
    private Vector3 restPosition;
    private Vector3 restScale;
    private Vector3 bodyPositionKick;
    private Vector3 damagePositionKick;
    private Vector3 squash = Vector3.one;
    private Tween recoilTween;
    private Tween damageRecoilTween;
    private Sequence landingTween;
    private bool initialized;
    private bool visualOffsetApplied;

    public Vector3 VisualScaleMultiplier => squash;

    // Unity lo llama una vez para buscar el Animator, comprobar si admite cambiar
    // la velocidad del ataque y guardar la posicion y escala originales del visual.
    // Si falta el contenedor visual, informa del problema y deshabilita el script.
    private void Awake()
    {
        animator = GetComponent<Animator>();

        if (visualRoot == null)
        {
            Debug.LogError("PlayerVisualFeedback necesita el contenedor visual.", this);
            enabled = false;
            return;
        }

        restPosition = visualRoot.localPosition;
        restScale = visualRoot.localScale;
        initialized = true;
    }

    // En cada paso de fisica retira el efecto visual del frame anterior si
    // el Animator tambien trabaja en modo Fixed. Asi no acumula desplazamientos.
    private void FixedUpdate()
    {
        if (animator.updateMode == AnimatorUpdateMode.Fixed)
        {
            RestoreVisualTransform();
        }
    }

    // Hace la misma limpieza por frame cuando el Animator no trabaja en modo Fixed.
    // Solo una de estas dos rutas de limpieza se usa segun el modo del Animator.
    private void Update()
    {
        if (animator.updateMode != AnimatorUpdateMode.Fixed)
        {
            RestoreVisualTransform();
        }
    }

    // Despues de Update aplica al contenedor visual el retroceso y la compresion
    // calculados por DOTween. Cuando ya no queda efecto, restaura el estado original.
    // Esto permite ver la reaccion sin desplazar el Rigidbody del jugador.
    private void LateUpdate()
    {
        Vector3 visualKick = bodyPositionKick + damagePositionKick;
        if (visualKick.sqrMagnitude < 0.0000000001f &&
            (squash - Vector3.one).sqrMagnitude < 0.0000000001f)
        {
            RestoreVisualTransform();
            return;
        }

        // La reaccion cambia un poco el contenedor externo del modelo mientras dura;
        // los huesos siguen recibiendo exclusivamente la pose del Animator.
        visualRoot.localPosition = restPosition + visualKick;
        visualRoot.localScale = Vector3.Scale(restScale, squash);
        visualOffsetApplied = true;
    }

    // Devuelve el contenedor a su posicion y escala originales si habia un efecto
    // aplicado. Se usa antes de volver a animar y al cancelar una reaccion.
    private void RestoreVisualTransform()
    {
        if (!initialized || !visualOffsetApplied)
        {
            return;
        }

        // Retira el efecto anterior para que no se sume otra vez a la animacion.
        visualRoot.localPosition = restPosition;
        visualRoot.localScale = restScale;
        visualOffsetApplied = false;
    }

    // Aplica el retroceso visual al contacto y recupera la posición en un solo movimiento.
    public void PlayHit(bool destroyed, float impactWeight)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !initialized || Time.timeScale <= 0f)
        {
            return;
        }

        recoilTween?.Kill();
        float strength = (destroyed ? 1.35f : 1f) * impactWeight;
        bodyPositionKick = Vector3.back * (recoilDistance * strength);
        recoilTween = Own(DOTween.To(() => bodyPositionKick, v => bodyPositionKick = v,
            Vector3.zero, recoilDuration).SetEase(Ease.OutQuad));
    }

    public void PlayDamageReaction(Vector3 hitDirection)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !initialized || damageRecoilDistance <= 0f)
        {
            return;
        }

        hitDirection.y = 0f;
        Transform parent = visualRoot.parent;
        Vector3 localDirection = parent ? parent.InverseTransformDirection(hitDirection) : hitDirection;
        if (localDirection.sqrMagnitude < 0.0001f)
        {
            localDirection = Vector3.back;
        }

        damageRecoilTween?.Kill();
        damagePositionKick = localDirection.normalized * damageRecoilDistance;
        damageRecoilTween = Own(DOTween.To(() => damagePositionKick, offset => damagePositionKick = offset,
            Vector3.zero, damageRecoilDuration).SetEase(Ease.InOutSine).SetUpdate(true))
            .OnKill(() => damageRecoilTween = null);
    }

    // PlayerFeedback la llama al aterrizar con una intensidad entre 0 y 1.
    // Comprime un poco la altura del visual, compensa el ancho y recupera su forma
    // con una animacion corta de DOTween, sin cambiar la altura fisica del jugador.
    public void PlayLanding(float strength)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !initialized || Time.timeScale <= 0f)
        {
            return;
        }

        landingTween?.Kill();
        squash = Vector3.one;
        // La compresion por defecto llega al 2% y vuelve enseguida a su forma.
        // El limite del 5% evita deformaciones grandes con configuraciones antiguas.
        float compression = Mathf.Clamp(maximumSquash, 0f, 0.05f) *
            Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(strength));
        float height = 1f - compression;
        float width = 1f / Mathf.Sqrt(height);
        Vector3 compressed = new Vector3(width, height, width);
        landingTween = DOTween.Sequence()
            .Append(DOTween.To(() => squash, v => squash = v, compressed, landingDuration * 0.25f)
                .SetEase(Ease.OutSine))
            .Append(DOTween.To(() => squash, v => squash = v, Vector3.one, landingDuration * 0.75f)
                .SetEase(Ease.OutQuad))
            .SetTarget(this)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => squash = Vector3.one);
    }

    // Asocia una animacion corta de DOTween a este componente y a su objeto.
    // Devuelve esa animacion preparada para cancelarse si se deshabilita el objeto.
    private Tween Own(Tween tween)
    {
        return tween.SetTarget(this).SetLink(gameObject, LinkBehaviour.KillOnDisable);
    }

    // Detiene las animaciones de retroceso, compresion y pausa. Recupera la velocidad
    // del ataque y la forma del visual para dejar al personaje en su estado normal.
    public void CancelFeedback()
    {
        recoilTween?.Kill();
        damageRecoilTween?.Kill();
        landingTween?.Kill();
        bodyPositionKick = Vector3.zero;
        damagePositionKick = Vector3.zero;
        squash = Vector3.one;
        RestoreVisualTransform();
    }

    // Unity lo llama al deshabilitar el componente y limpia todos sus efectos activos.
    private void OnDisable()
    {
        CancelFeedback();
    }
}
