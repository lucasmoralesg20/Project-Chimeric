using System;
using UnityEngine;
using UnityEngine.AI;

// Recibe los golpes del jugador y decide si dañan el escudo o la vida del enemigo.
// Tambien coordina el empuje, la interrupcion del ataque y la muerte.
[DisallowMultipleComponent]
public class EnemyHealth : MonoBehaviour, IDamageable
{
    [SerializeField, Min(1f)] private float maxHealth = 20f;
    [SerializeField, Range(0f, 1f)] private float guardedKnockbackMultiplier = 0.25f;
    [SerializeField, Min(1f)] private float shieldBreakKnockbackMultiplier = 1.4f;

    private EnemyChase chase;
    private NavMeshAgent agent;
    private EnemyShield shield;
    private EnemyKnockback knockback;
    private EnemyAttack attack;
    private EnemyAnimation enemyAnimation;
    private Collider[] bodyColliders;

    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public bool IsDead { get; private set; }

    // Avisa que este enemigo ha muerto. EnemySpawner lo escucha para dejar de contarlo.
    public event Action<EnemyHealth> Died;

    // Unity lo llama una vez para reunir los componentes que intervienen al recibir
    // un golpe y guardar los colliders que habra que apagar cuando el enemigo muera.
    private void Awake()
    {
        chase = GetComponent<EnemyChase>();
        agent = GetComponent<NavMeshAgent>();
        shield = GetComponent<EnemyShield>();
        knockback = GetComponent<EnemyKnockback>();
        attack = GetComponent<EnemyAttack>();
        enemyAnimation = GetComponent<EnemyAnimation>();
        bodyColliders = GetComponentsInChildren<Collider>(true);
    }

    // Al habilitarse, empieza con toda la vida y sin la marca de muerto.
    private void OnEnable()
    {
        CurrentHealth = maxHealth;
        IsDead = false;
    }

    // PlayerAttack la llama a traves de IDamageable cuando confirma un contacto.
    // Primero ofrece el golpe al escudo. Si no lo bloquea, resta vida y aplica
    // interrupcion/empuje; si mata, detiene al enemigo, avisa y elimina el objeto.
    // Devuelve el daño real aceptado, distinguiendo vida, escudo y rotura.
    public DamageResult TakeDamage(DamageInfo damage)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || IsDead || !damage.HasValidAmount)
        {
            return default;
        }

        if (!damage.IsBurn && shield != null &&
            shield.TryAbsorb(damage, out DamageResult blocked))
        {
            if (enemyAnimation != null)
            {
                enemyAnimation.PlayImpact();
            }

            if (knockback != null)
            {
                float shieldMultiplier = blocked.ShieldBroken
                    ? shieldBreakKnockbackMultiplier
                    : (damage.IsDash ? 1f : guardedKnockbackMultiplier);

                knockback.Apply(
                    damage.Direction,
                    damage.KnockbackMultiplier * shieldMultiplier,
                    damage.IsDash);
            }

            return blocked;
        }

        float applied = Mathf.Min(CurrentHealth, damage.Amount);
        CurrentHealth = Mathf.Max(0f, CurrentHealth - applied);

        // La voz corresponde al soldado y a un daño directo en su vida.
        if (!damage.IsBurn && enemyAnimation != null)
        {
            AudioManager.PlaySfx("EnemyGruntHit", damage.Point);
        }

        if (CurrentHealth > 0f)
        {
            if (!damage.IsBurn)
            {
                if (enemyAnimation != null)
                {
                    enemyAnimation.PlayImpact();
                }

                if (attack != null)
                {
                    attack.Interrupt();
                }

                if (knockback != null)
                {
                    knockback.Apply(
                        damage.Direction,
                        damage.KnockbackMultiplier,
                        damage.IsDash);
                }
            }

            return new DamageResult(applied, false);
        }

        Die();
        return new DamageResult(applied, true);
    }

    private void Die()
    {
        // Cada tipo de enemigo tiene distintos componentes de movimiento y ataque.
        IsDead = true;
        if (shield != null)
        {
            shield.enabled = false;
        }
        if (attack != null)
        {
            attack.enabled = false;
        }
        if (knockback != null)
        {
            knockback.enabled = false;
        }
        if (chase != null)
        {
            chase.enabled = false;
        }
        // OnDisable detiene la carga y cancela el proyectil antes del fundido.
        var tank = GetComponent<TankAttack>();
        if (tank != null)
        {
            tank.enabled = false;
        }
        if (agent != null)
        {
            agent.enabled = false;
        }
        foreach (Collider bodyCollider in bodyColliders)
        {
            bodyCollider.enabled = false;
        }

        Died?.Invoke(this);
        PlayDeath(tank);
    }

    private void PlayDeath(TankAttack tank)
    {
        DroneBody droneBody = GetComponent<DroneBody>();

        if (enemyAnimation != null)
        {
            enemyAnimation.PlayDeath();
            Destroy(gameObject, enemyAnimation.DeathDuration + 0.15f);
        }
        else if (droneBody != null)
        {
            droneBody.FallAndFade();
        }
        else if (tank != null)
        {
            // El tanque no tiene clip de muerte. El fundido empieza al recibir el golpe.
            const float duration = RendererFade.DefaultDuration;
            gameObject.AddComponent<RendererFade>().Play(duration, duration, null);
            Destroy(gameObject, duration);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}
