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
    [SerializeField, Min(0.01f)] private float recoilDuration = 0.14f;
    [SerializeField, Min(0f)] private float recoilDistance = 0.01f;
    [SerializeField, Min(0f)] private float hitStopDuration = 0.035f;
    [SerializeField, Min(0f)] private float breakHitStopDuration = 0.055f;

    [Header("Aterrizaje sutil, sin modificar huesos")]
    [SerializeField, Range(0f, 0.05f)] private float maximumSquash = 0.02f;
    [SerializeField, Min(0.05f)] private float landingDuration = 0.1f;

    private Animator animator;
    private static readonly int AttackPlaybackRateId = Animator.StringToHash("AttackPlaybackRate");
    private bool hasAttackPlaybackRate;
    private Vector3 restPosition;
    private Vector3 restScale;
    private Vector3 bodyPositionKick;
    private Vector3 squash = Vector3.one;
    private Tween recoilTween;
    private Tween hitStopTween;
    private Sequence landingTween;
    private bool animationPaused;
    private float attackPlaybackRateBeforePause;
    private bool initialized;
    private bool visualOffsetApplied;

    public bool IsHitStopped => animationPaused;
    public Vector3 VisualScaleMultiplier => squash;

    // Unity lo llama una vez para buscar el Animator, comprobar si admite cambiar
    // la velocidad del ataque y guardar la posicion y escala originales del visual.
    // Si falta el contenedor visual, informa del problema y deshabilita el script.
    private void Awake()
    {
        animator = GetComponent<Animator>();
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == AttackPlaybackRateId && parameter.type == AnimatorControllerParameterType.Float)
            {
                hasAttackPlaybackRate = true;
                break;
            }
        }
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
        if (bodyPositionKick.sqrMagnitude < 0.0000000001f &&
            (squash - Vector3.one).sqrMagnitude < 0.0000000001f)
        {
            RestoreVisualTransform();
            return;
        }

        // La reaccion cambia un poco el contenedor externo del modelo mientras dura;
        // los huesos siguen recibiendo exclusivamente la pose del Animator.
        visualRoot.localPosition = restPosition + bodyPositionKick;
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

    // PlayerFeedback la llama al conectar un golpe. Prepara un pequeño retroceso
    // visual y una pausa breve del ataque para que el impacto se perciba con mas peso.
    // destroyed aumenta la intensidad y la pausa cuando el objetivo muere o se rompe.
    public void PlayHit(bool destroyed)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !initialized || Time.timeScale <= 0f)
        {
            return;
        }

        recoilTween?.Kill();
        bodyPositionKick = Vector3.zero;
        float strength = destroyed ? 1.35f : 1f;
        recoilTween = Own(DOTween.Punch(() => bodyPositionKick, v => bodyPositionKick = v,
            Vector3.back * recoilDistance * strength, recoilDuration, 5, 0.2f));
        PauseAnimation(destroyed ? breakHitStopDuration : hitStopDuration);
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

    // PlayHit la llama para pausar la reproduccion del golpe durante duration segundos.
    // Guarda su velocidad y programa ResumeAnimation; las piernas pueden seguir
    // con la animacion de caminar/correr porque cambia solo AttackPlaybackRate.
    private void PauseAnimation(float duration)
    {
        if (duration <= 0f || !hasAttackPlaybackRate)
        {
            return;
        }

        hitStopTween?.Kill();
        if (!animationPaused)
        {
            attackPlaybackRateBeforePause = animator.GetFloat(AttackPlaybackRateId);
        }
        animationPaused = true;
        // AttackPlaybackRate controla el golpe; no pausa el Animator completo.
        animator.SetFloat(AttackPlaybackRateId, 0f);
        hitStopTween = Own(DOVirtual.DelayedCall(duration, ResumeAnimation, false));
    }

    // Se ejecuta al acabar la espera o al cancelar el efecto. Recupera la velocidad
    // que tenia el ataque antes de la pausa y borra la marca de pausa activa.
    private void ResumeAnimation()
    {
        if (animationPaused && animator != null)
        {
            animator.SetFloat(AttackPlaybackRateId, attackPlaybackRateBeforePause);
        }
        animationPaused = false;
    }

    // Detiene las animaciones de retroceso, compresion y pausa. Recupera la velocidad
    // del ataque y la forma del visual para dejar al personaje en su estado normal.
    public void CancelFeedback()
    {
        recoilTween?.Kill();
        landingTween?.Kill();
        hitStopTween?.Kill();
        bodyPositionKick = Vector3.zero;
        squash = Vector3.one;
        ResumeAnimation();
        RestoreVisualTransform();
    }

    // Unity lo llama al deshabilitar el componente y limpia todos sus efectos activos.
    private void OnDisable()
    {
        CancelFeedback();
    }
}
