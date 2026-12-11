using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Guarda la vida del jugador, recibe daño y reinicia la escena al morir.
// Avisa a la interfaz mediante HealthChanged en lugar de dibujar la barra aqui.
[DisallowMultipleComponent]
public class PlayerHealth : MonoBehaviour, IDamageable
{
    [SerializeField, Min(1f)] private float maxHealth = 100f;
    [Tooltip("Breve margen entre impactos recibidos de varios enemigos.")]
    [SerializeField, Min(0f)] private float damageCooldown = 0.35f;

    private PlayerMovement movement;
    private PlayerAttack attack;
    private Rigidbody body;
    private Animator animator;
    private float nextDamageTime;
    private bool restoreMovement;
    private bool restoreAttack;
    private float animatorSpeedBeforeDeath = 1f;

    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public bool IsDead { get; private set; }

    // Envia vida actual y maxima a quien necesite mostrarlas, como PlayerHealthBar.
    public event Action<float, float> HealthChanged;
    // Se emite cuando un golpe deja la vida a cero.
    public event Action Died;
    private float healthRegenPerSecond;
    private float healthPerDestroyedObject;

    // Unity lo llama al cargar el componente. Localiza las acciones que debera
    // parar al morir y establece la vida inicial en el maximo configurado.
    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        attack = GetComponentInChildren<PlayerAttack>(true);
        body = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>(true);
        CurrentHealth = maxHealth;
    }
    private void Update()
    {
        Heal(healthRegenPerSecond * Time.deltaTime);
    }

    public void IncreaseHealthRegen(float amount)
    {
        healthRegenPerSecond += amount;
    }

    public void IncreaseHealingOnDestruction(float amount)
    {
        healthPerDestroyedObject += amount;
    }

    public void HealOnDestruction()
    {
        Heal(healthPerDestroyedObject);
    }

    private void Heal(float amount)
    {
        if (amount <= 0f || IsDead || CurrentHealth >= maxHealth)
        {
            return;
        }

        CurrentHealth = Mathf.Min(CurrentHealth + amount, maxHealth);
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
    }


    // Al habilitarse, comunica la vida actual para que la interfaz pueda dibujarla.
    private void OnEnable()
    {
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    // Los ataques enemigos llaman a esta funcion para intentar quitar vida.
    // Rechaza golpes durante la breve inmunidad entre impactos, estando muerto
    // o con el juego pausado. Si llega a cero, para las acciones, avisa de la muerte
    // y recarga la escena para empezar una partida nueva.
    // Devuelve cuanto daño acepto y si ese golpe mato al jugador.
    public DamageResult TakeDamage(DamageInfo damage)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || IsDead || Time.timeScale <= 0f ||
            Time.time < nextDamageTime || damage.Amount <= 0f ||
            float.IsNaN(damage.Amount) || float.IsInfinity(damage.Amount))
        {
            return default;
        }

        float applied = Mathf.Min(CurrentHealth, damage.Amount);
        CurrentHealth = Mathf.Max(0f, CurrentHealth - applied);
        nextDamageTime = Time.time + damageCooldown;
        IsDead = CurrentHealth <= 0f;
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
        if (IsDead)
        {
            StopGameplay();
            Died?.Invoke();
            RestartScene();
        }
        return new DamageResult(applied, IsDead);
    }

    // Permite que una mejora aumente la vida maxima y la actual en la misma cantidad.
    // Ejemplo: de 140/200 con una mejora de 100 pasa a 240/300; siguen faltando 60.
    // Devuelve true si aplico la mejora y false si el valor o el estado no lo permiten.
    public bool IncreaseMaxHealth(float amount)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || IsDead || amount <= 0f ||
            float.IsNaN(amount) || float.IsInfinity(amount) || float.IsInfinity(maxHealth + amount))
        {
            return false;
        }

        maxHealth += amount;
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
        return true;
    }

    // TakeDamage la llama al morir. Deshabilita movimiento y ataque, frena el avance
    // horizontal y congela la pose del Animator. Guarda que debe restaurarse despues.
    private void StopGameplay()
    {
        restoreMovement = movement != null && movement.enabled;
        restoreAttack = attack != null && attack.enabled;
        if (restoreMovement)
        {
            movement.enabled = false;
        }
        if (restoreAttack)
        {
            attack.enabled = false;
        }
        if (body != null)
        {
            Vector3 velocity = body.linearVelocity;
            velocity.x = 0f;
            velocity.z = 0f;
            body.linearVelocity = velocity;
        }
        if (animator != null)
        {
            animatorSpeedBeforeDeath = animator.speed;
            animator.speed = 0f;
        }
    }

    // Al morir, vuelve a cargar la escena actual. Esto devuelve al jugador,
    // los enemigos y los objetos a su estado inicial y reinicia el spawner.
    private void RestartScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Rellena la vida y, si estaba muerto, restaura las acciones y la animacion.
    // Se puede ejecutar desde el menu del componente durante Play para recuperar
    // al jugador; no recarga la escena ni reinicia los demas sistemas.
    [ContextMenu("Restore Full Health")]
    public void RestoreFullHealth()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        if (IsDead)
        {
            if (restoreMovement && movement != null)
            {
                movement.enabled = true;
            }
            if (restoreAttack && attack != null)
            {
                attack.enabled = true;
            }
            if (animator != null)
            {
                animator.speed = animatorSpeedBeforeDeath;
            }
        }
        restoreMovement = false;
        restoreAttack = false;
        IsDead = false;
        CurrentHealth = maxHealth;
        nextDamageTime = 0f;
        HealthChanged?.Invoke(CurrentHealth, maxHealth);
    }
}
