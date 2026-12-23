using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

public partial class PlayerAttack
{
    [Header("Daño por golpe")]
    [FormerlySerializedAs("damage")]
    [SerializeField, Min(0f)] private float heavyDamage = 10f;
    [SerializeField, Min(0f)] private float lightDamage = 6f;
    [SerializeField, Min(0f)] private float dashDamage = 5f;
    [Tooltip("Multiplica la distancia de empuje al golpear con el dash.")]
    [SerializeField, Min(0f)] private float dashKnockbackMultiplier = 1.25f;
    [Tooltip("Parte del empuje del dash dirigida hacia el lado del enemigo para abrir camino.")]
    [SerializeField, Range(0f, 1f)] private float dashSidewaysBias = 0.75f;
    [SerializeField] private LayerMask damageLayers = 1;

    [Header("Impacto en área")]
    [SerializeField] private AreaImpactProfile light3AreaImpact;
    [SerializeField] private AreaImpactProfile heavy3AreaImpact;
    [Tooltip("Perfil de cada pulso de Erupción de Cristales.")]
    [SerializeField] private AreaImpactProfile crystalBurstAreaImpact;

    private Transform damageSource;
    private float initialPlayerScale;
    private bool areaEventUsed;
    private readonly HashSet<IDamageable> dashHitTargets = new HashSet<IDamageable>();
    private float punchKnockbackMultiplier = 1f;
    private float areaDamageMultiplier = 1f;
    private float aerialDamageBonus;
    private bool dashBreaksObjects;
    private bool objectDamageUpgradeUnlocked;
    private float lightDamageBonusAgainstObjects;

    // El feedback usa esta secuencia para agrupar los impactos de la misma ventana.
    public int HitWindowSequence { get; private set; }

    // Avisa si el objetivo aceptó daño en vida o escudo. El bool solo se activa para la mano derecha.
    public event Action<DamageInfo, DamageResult, bool> HitConfirmed;

    public void IncreasePunchKnockback(float percent)
    {
        punchKnockbackMultiplier += percent / 100f;
    }

    public void IncreaseAerialDamage(float amount)
    {
        aerialDamageBonus += amount;
    }

    public void UnlockObjectDamageUpgrade(float lightBonus)
    {
        objectDamageUpgradeUnlocked = true;
        lightDamageBonusAgainstObjects = lightBonus;
    }

    private float DamageAgainstObjects(IDamageable target, float damage, AttackStep attackStep,
        out bool breaksDestructible)
    {
        breaksDestructible = false;
        if (!objectDamageUpgradeUnlocked || attackStep == AttackStep.None ||
            !(target is IDestructible))
        {
            return damage;
        }

        if (IsLight(attackStep))
        {
            return damage + lightDamageBonusAgainstObjects;
        }

        // El receptor decide qué vida debe agotar. En un edificio es la del sector golpeado.
        breaksDestructible = true;
        return damage;
    }

    public void PlayCrystalPulse()
    {
        ApplyAreaImpactFrom(crystalBurstAreaImpact, movement.GroundPosition);
    }

    // El marcador indica cuándo pega. El estado que lo disparó identifica el ataque.
    public void AreaImpactEvent(AnimationEvent impactEvent)
    {
        if (!IsAttacking || areaEventUsed || impactEvent == null || !impactEvent.isFiredByAnimator ||
            impactEvent.animatorStateInfo.fullPathHash != CurrentAttackStateId)
        {
            return;
        }

        AreaImpactProfile profile;
        switch (currentAttack)
        {
            case AttackStep.Light3:
                profile = light3AreaImpact;
                break;
            case AttackStep.Heavy3:
                profile = heavy3AreaImpact;
                break;
            default:
                return;
        }

        areaEventUsed = true;
        AudioManager.PlaySfx("QuimeraWhoosh", damageSource.position);
        ApplyAreaImpactFrom(profile, movement.GroundPosition,
            lightAttacksIgnite && IsLight(currentAttack), currentAttack);
    }

    public void IncreaseAreaDamage(float percent)
    {
        areaDamageMultiplier += percent / 100f;
    }

    public void ApplyAreaImpactFrom(AreaImpactProfile profile, Vector3 anchor,
        bool ignitesEnemies = false, AttackStep attackStep = AttackStep.None)
    {
        if (!Application.isPlaying)
        {
            return;
        }

        Vector3 offset = damageSource.rotation * (profile.AnimationOffset * ImpactScale);
        ApplyAreaImpact(profile, anchor + offset, ignitesEnemies, attackStep);
    }

    // Las habilidades pueden llamar al mismo método indicando un punto del mundo.
    // Devuelve cuántos objetivos aceptaron daño en este impacto.
    public int ApplyAreaImpact(AreaImpactProfile profile, Vector3 center,
        bool ignitesEnemies = false, AttackStep attackStep = AttackStep.None)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Time.timeScale <= 0f ||
            profile.Radius <= 0f || profile.Damage <= 0f || playerHealth.IsDead)
        {
            return 0;
        }

        float scale = ImpactScale;
        float areaDamage = profile.Damage * areaDamageMultiplier;
        AudioManager.PlaySfx(profile.ImpactSoundId, center);
        if (profile.EffectPrefab != null)
        {
            GameObject effect = Instantiate(profile.EffectPrefab, center, damageSource.rotation);
            effect.transform.localScale *= scale;
            Destroy(effect, profile.EffectLifetime);
        }

        HitWindowSequence++;

        return AreaDamage.Apply(center, profile.Radius * scale, damageLayers, damageSource,
            profile.KnockbackMultiplier, collider => FindDamageReceiver(collider),
            target =>
            {
                float amount = DamageAgainstObjects(target, areaDamage, attackStep, out bool breaksDestructible);
                return (amount, breaksDestructible);
            },
            (target, hit, result) =>
            {
                PlayHitFeedback(target, hit, result);
                if (ignitesEnemies)
                {
                    IgniteOnDamage(target, result);
                }
                HitConfirmed?.Invoke(hit, result, false);
            });
    }

    // Como la cámara, mide cuánto ha crecido el jugador desde el inicio de la partida.
    private float ImpactScale => Mathf.Abs(damageSource.lossyScale.y) / initialPlayerScale;

    public void UnlockDashDestruction()
    {
        dashBreaksObjects = true;
    }

    public void BeginDashDamage()
    {
        dashHitTargets.Clear();
    }

    // Los contactos fisicos pueden repetirse mientras se mantiene el choque.
    // Cada objetivo puede aceptar un solo golpe durante este dash.
    public void TryDamageDashContact(Collision collision, Vector3 dashDirection)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || collision.contactCount == 0)
        {
            return;
        }

        Collider other = collision.collider;
        IDamageable receiver = FindDamageReceiver(other);
        if (receiver == null)
        {
            return;
        }

        bool breaksDestructible = dashBreaksObjects && receiver is IDestructible;
        if ((dashDamage <= 0f && !breaksDestructible) || !dashHitTargets.Add(receiver))
        {
            return;
        }

        Vector3 point = collision.GetContact(0).point;
        Vector3 pushDirection = GetDashPushDirection(other, dashDirection);
        var hit = new DamageInfo(dashDamage, point, pushDirection, damageSource.gameObject,
            dashKnockbackMultiplier, isDash: true, hitCollider: other, breaksDestructible: breaksDestructible);
        if (!ApplyHit(receiver, hit).WasApplied)
        {
            dashHitTargets.Remove(receiver);
        }
    }

    // Empuja hacia el lado que ocupa el objetivo respecto de la trayectoria.
    // Conserva algo de avance, pero evita arrastrarlo siempre delante del jugador.
    private Vector3 GetDashPushDirection(Collider other, Vector3 forward)
    {
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = damageSource.forward;
            forward.y = 0f;
        }
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float side = Vector3.Dot(other.bounds.center - damageSource.position, right);
        Vector3 outward = right * (side < 0f ? -1f : 1f);
        Vector3 preferred = Vector3.Lerp(forward, outward, dashSidewaysBias).normalized;

        // Junto a una pared o un borde, aparta al enemigo hacia el lado libre.
        // El NavMesh seguira limitando el desplazamiento si ambos lados se cierran.
        NavMeshAgent agent = other.GetComponentInParent<NavMeshAgent>();
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            Collider body = damageSource.GetComponent<Collider>();
            float bodyRadius = Mathf.Max(body.bounds.extents.x, body.bounds.extents.z);
            float clearance = bodyRadius + agent.radius + 0.25f;
            Vector3 alternate = Vector3.Lerp(forward, -outward, dashSidewaysBias).normalized;
            float preferredSpace = agent.Raycast(agent.nextPosition + preferred * clearance,
                out NavMeshHit preferredEdge)
                ? Vector3.Distance(agent.nextPosition, preferredEdge.position) : clearance;
            float alternateSpace = agent.Raycast(agent.nextPosition + alternate * clearance,
                out NavMeshHit alternateEdge)
                ? Vector3.Distance(agent.nextPosition, alternateEdge.position) : clearance;
            if (preferredSpace < clearance && alternateSpace > preferredSpace)
            {
                return alternate;
            }
        }
        return preferred;
    }

    private IDamageable FindDamageReceiver(Collider other, bool aerialHand = false)
    {
        if (other == null || !other.enabled || (damageLayers.value & (1 << other.gameObject.layer)) == 0 ||
            other.transform.IsChildOf(damageSource))
        {
            return null;
        }

        // Al crecer, un ataque desde el suelo o su área podrían alcanzar al dron.
        // Solo las manos de Light 1 y 2 en el aire pueden dañarlo.
        if (!aerialHand && other.GetComponentInParent<DroneBody>() != null)
        {
            return null;
        }

        IDamageable receiver = other.GetComponentInParent<IDamageable>();
        if (receiver is BuildingDestruction building && !building.AcceptsHitFrom(other))
        {
            return null;
        }
        return receiver;
    }

    private Vector3 HitDirection(Vector3 origin, Vector3 target)
    {
        Vector3 direction = target - origin;
        direction.y = 0f;
        return direction.sqrMagnitude < 0.0001f ? damageSource.forward : direction;
    }

    private DamageResult ApplyHit(IDamageable receiver, DamageInfo hit)
    {
        DamageResult result = receiver.TakeDamage(hit);
        if (result.WasApplied)
        {
            PlayHitFeedback(receiver, hit, result);
        }
        return result;
    }

    private void PlayHitFeedback(IDamageable receiver, DamageInfo hit, DamageResult result)
    {
        AudioManager.PlaySfx("SimpleHit", hit.Point);
        if (!result.Destroyed)
        {
            return;
        }

        if (receiver is EnemyHealth enemy)
        {
            AwardDestructionPoints(3, "eliminar " + enemy.name);
        }
        else if (receiver is DestructibleObject destructible)
        {
            AwardDestructionPoints(1, "destruir " + destructible.name);
            playerHealth.HealOnDestruction();
        }
    }

    private void AwardDestructionPoints(int points, string reason)
    {
        // Waterfront añade este componente al prefab del jugador.
        if (playerPoints != null)
        {
            playerPoints.AddPoints(points, reason);
        }
    }
}
