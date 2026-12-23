using System;
using UnityEngine;
using UnityEngine.Serialization;

// Escucha golpes dados, golpes recibidos y aterrizajes para coordinar particulas, sonido,
// reaccion visual de la quimera y sacudida de camara.
[DisallowMultipleComponent]
public class PlayerFeedback : MonoBehaviour
{
    [Header("Fuentes y presentacion")]
    [SerializeField] private PlayerAttack attack;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerVisualFeedback visual;
    [SerializeField] private ImpactEffectPool effects;

    [Header("Peso de los golpes")]
    [SerializeField, Min(0f)] private float hitImpulse = 1f;
    [SerializeField, Min(0f)] private float breakImpulse = 1.35f;
    [Tooltip("Multiplica el hit-stop, la sacudida de cámara y el retroceso visual de Heavy 1 y Heavy 2.")]
    [SerializeField, Min(1f)] private float heavyHitWeight = 1.18f;
    [FormerlySerializedAs("heavy3ImpulseMultiplier")]
    [Tooltip("Multiplica el hit-stop, la sacudida de cámara y el retroceso visual de Heavy 3.")]
    [SerializeField, Min(1f)] private float heavyFinisherWeight = 1.35f;

    [Header("Reacción al recibir daño")]
    [SerializeField, Min(0f)] private float damageTakenImpulse = 0.6f;

    [Header("Filtro e intensidad del aterrizaje")]
    [SerializeField, Min(0f)] private float minimumAirTime = 0.12f;
    [SerializeField, Min(0f)] private float minimumLandingSpeed = 4f;
    [SerializeField, Min(0.1f)] private float fullLandingSpeed = 25f;

    private int lastHitWindow = -1;
    private bool destroyedInWindow;
    private PlayerAerialCombat aerialCombat;
    private PlayerHealth health;

    [Header("Hit-stop")]
    public float hitStopDuration = 0.05f;
    public float breakHitStopDuration = 0.08f;
    public float slowDownHitstop = 0.35f;
    [Tooltip("Fracción de la pausa de impacto que usan Light 1 y Light 2.")]
    [SerializeField, Range(0f, 1f)] private float lightHitStopMultiplier = 0.65f;

    private float pendingHitStop;
    private float hitStopEndsAt;
    private float previousTimeScale;
    private bool hitStopActive;

    // Pide una sacudida con una intensidad. CameraImpactFeedback escucha este aviso.
    public event Action<float> CameraImpulse;

    private void Awake()
    {
        aerialCombat = attack.GetComponent<PlayerAerialCombat>();
        health = GetComponent<PlayerHealth>();
    }

    // Al habilitarse, reinicia el registro del ultimo golpe y empieza a escuchar
    // HitConfirmed de PlayerAttack, Landed de PlayerMovement y DamageTaken de PlayerHealth.
    private void OnEnable()
    {
        lastHitWindow = -1;
        destroyedInWindow = false;
        attack.HitConfirmed += OnHitConfirmed;
        movement.Landed += OnLanded;
        if (health)
        {
            health.DamageTaken += OnDamageTaken;
        }
    }

    private void OnDamageTaken(DamageInfo damage)
    {
        if (visual)
        {
            visual.PlayDamageReaction(damage.Direction);
        }

        if (effects)
        {
            effects.Play(damage.Point, -damage.Direction, ImpactKind.DamageTaken);
        }

        if (damageTakenImpulse > 0f)
        {
            CameraImpulse?.Invoke(damageTakenImpulse);
        }
    }

    // PlayerAttack la llama mediante HitConfirmed tras un daño aceptado.
    // Crea particulas en cada impacto, pero limita sonido, reaccion y camara
    // al primer impacto y a la primera destruccion de ese mismo tramo de golpe.
    // Recibe la mano usada en rightHandHit, aunque aqui ambas tienen la misma reaccion.
    private void OnHitConfirmed(DamageInfo damage, DamageResult result, bool rightHandHit)
    {
        bool firstHit = lastHitWindow != attack.HitWindowSequence;
        if (firstHit)
        {
            lastHitWindow = attack.HitWindowSequence;
            destroyedInWindow = false;
        }

        // Un barrido puede tocar muchos objetos. Reacciona una vez y permite
        // otra reaccion mas fuerte si despues aparece la primera destruccion.
        bool playFullFeedback = firstHit || (result.Destroyed && !destroyedInWindow);
        destroyedInWindow |= result.Destroyed;
        effects.Play(damage.Point, -damage.Direction,
            result.Destroyed ? ImpactKind.Break : ImpactKind.Hit);
        if (!playFullFeedback)
        {
            return;
        }

        if (result.Destroyed)
        {
            AudioManager.PlaySfx("ImpactBreak", damage.Point);
        }

        // Los golpes ligeros recuperan el ritmo antes. Los pesados acentúan el contacto.
        float impulse = result.Destroyed ? breakImpulse : hitImpulse;
        float duration = result.Destroyed ? breakHitStopDuration : hitStopDuration;
        float impactWeight = 1f;
        switch (attack.CurrentAttack)
        {
            case PlayerAttack.AttackStep.Light1:
            case PlayerAttack.AttackStep.Light2:
                duration *= lightHitStopMultiplier;
                break;
            case PlayerAttack.AttackStep.Heavy1:
            case PlayerAttack.AttackStep.Heavy2:
                impactWeight = heavyHitWeight;
                break;
            case PlayerAttack.AttackStep.Heavy3:
                impactWeight = heavyFinisherWeight;
                break;
        }

        visual.PlayHit(result.Destroyed, impactWeight);
        CameraImpulse?.Invoke(impulse * impactWeight);
        pendingHitStop = Mathf.Max(pendingHitStop, duration * impactWeight);
    }

    private void LateUpdate()
    {
        if (hitStopActive)
        {
            if (Time.unscaledTime >= hitStopEndsAt)
            {
                EndHitStop();
            }

            return;
        }

        if (pendingHitStop > 0f && Time.timeScale > 0f)
        {
            previousTimeScale = Time.timeScale;
            hitStopEndsAt = Time.unscaledTime + pendingHitStop;
            hitStopActive = true;
            Time.timeScale = previousTimeScale * slowDownHitstop;
        }

        pendingHitStop = 0f;
    }

    private void EndHitStop()
    {
        if (hitStopActive)
        {
            Time.timeScale = previousTimeScale;
            hitStopActive = false;
        }
    }

    // PlayerMovement la llama mediante Landed al tocar suelo. Ignora caidas muy
    // breves o lentas; en las demas calcula intensidad segun la velocidad de caida
    // y pide compresion visual, sacudida, particulas y sonido de aterrizaje.
    private void OnLanded(float impactSpeed, float airTime)
    {
        if (airTime < minimumAirTime || impactSpeed < minimumLandingSpeed)
        {
            return;
        }

        float strength = Mathf.InverseLerp(minimumLandingSpeed,
            Mathf.Max(minimumLandingSpeed + 0.1f, fullLandingSpeed), impactSpeed);
        visual.PlayLanding(strength);
        CameraImpulse?.Invoke(Mathf.Lerp(0.45f, 1.15f, strength));
        effects.Play(movement.GroundPosition, Vector3.up, ImpactKind.Landing);
        if (aerialCombat == null || !aerialCombat.IsGroundPounding)
        {
            AudioManager.PlaySfx("Landing", movement.GroundPosition);
        }
    }

    // Al deshabilitarse, deja de escuchar impactos y aterrizajes y cancela la reaccion
    // visual que estuviera activa para no dejar al personaje deformado o pausado.
    private void OnDisable()
    {
        CancelHitStop();
        if (attack != null)
        {
            attack.HitConfirmed -= OnHitConfirmed;
        }
        if (movement != null)
        {
            movement.Landed -= OnLanded;
        }
        if (health)
        {
            health.DamageTaken -= OnDamageTaken;
        }
        if (visual != null)
        {
            visual.CancelFeedback();
        }
    }
    public void CancelHitStop()
    {
        pendingHitStop = 0f;
        EndHitStop();
    }
}
