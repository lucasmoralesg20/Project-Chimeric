using System;
using UnityEngine;

// Escucha golpes confirmados y aterrizajes para coordinar particulas, sonido,
// reaccion visual de la quimera y sacudida de camara.
[DisallowMultipleComponent]
public class PlayerFeedback : MonoBehaviour
{
    [Header("Fuentes y presentacion")]
    [SerializeField] private PlayerAttack attack;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerVisualFeedback visual;
    [SerializeField] private ImpactEffectPool effects;

    [Header("Intensidad de camara")]
    [SerializeField, Min(0f)] private float hitImpulse = 1f;
    [SerializeField, Min(0f)] private float breakImpulse = 1.35f;
    [Tooltip("Intensidad adicional de la cámara al conectar el remate Heavy 3.")]
    [SerializeField, Min(1f)] private float heavy3ImpulseMultiplier = 1.15f;

    [Header("Filtro e intensidad del aterrizaje")]
    [SerializeField, Min(0f)] private float minimumAirTime = 0.12f;
    [SerializeField, Min(0f)] private float minimumLandingSpeed = 4f;
    [SerializeField, Min(0.1f)] private float fullLandingSpeed = 25f;

    private int lastHitWindow = -1;
    private bool brokeInWindow;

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

    // Al habilitarse, reinicia el registro del ultimo golpe y empieza a escuchar
    // HitConfirmed de PlayerAttack y Landed de PlayerMovement.
    private void OnEnable()
    {
        lastHitWindow = -1;
        brokeInWindow = false;
        if (attack != null)
        {
            attack.HitConfirmed += OnHitConfirmed;
        }
        if (movement != null)
        {
            movement.Landed += OnLanded;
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
            brokeInWindow = false;
        }

        // Un barrido puede tocar muchos objetos. Reacciona una vez y permite
        // otra reaccion mas fuerte si despues aparece la primera destruccion.
        bool pulse = firstHit || (result.Destroyed && !brokeInWindow);
        brokeInWindow |= result.Destroyed;
        if (effects != null)
        {
            effects.Play(damage.Point, -damage.Direction,
                result.Destroyed ? ImpactKind.Break : ImpactKind.Hit, pulse);
        }
        if (!pulse)
        {
            return;
        }

        if (visual != null)
        {
            visual.PlayHit(result.Destroyed);
        }

        // Los primeros golpes recuperan el ritmo antes. El remate acentúa la cámara.
        float impulse = result.Destroyed ? breakImpulse : hitImpulse;
        float duration = result.Destroyed ? breakHitStopDuration : hitStopDuration;
        switch (attack.CurrentAttack)
        {
            case PlayerAttack.AttackStep.Light1:
            case PlayerAttack.AttackStep.Light2:
                duration *= lightHitStopMultiplier;
                break;
            case PlayerAttack.AttackStep.Heavy3:
                impulse *= heavy3ImpulseMultiplier;
                break;
        }

        CameraImpulse?.Invoke(impulse);
        pendingHitStop = Mathf.Max(pendingHitStop, duration);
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
        if (visual != null)
        {
            visual.PlayLanding(strength);
        }
        CameraImpulse?.Invoke(Mathf.Lerp(0.45f, 1.15f, strength));
        if (effects != null)
        {
            effects.Play(movement.GroundPosition, Vector3.up, ImpactKind.Landing, true);
        }
    }

    // Al deshabilitarse, deja de escuchar golpes y aterrizajes y cancela la reaccion
    // visual que estuviera activa para no dejar al personaje deformado o pausado.
    private void OnDisable()
    {
        pendingHitStop = 0f;
        EndHitStop();
        if (attack != null)
        {
            attack.HitConfirmed -= OnHitConfirmed;
        }
        if (movement != null)
        {
            movement.Landed -= OnLanded;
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
