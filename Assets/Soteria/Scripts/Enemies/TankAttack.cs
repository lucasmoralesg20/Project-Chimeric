using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(EnemyHealth))]
public class TankAttack : MonoBehaviour
{
    [SerializeField] private PlayerHealth player;
    [SerializeField] private Transform shootPoint;
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private GameObject explosionPrefab;

    [SerializeField, Min(1f)] private float attackRange = 16f;
    [SerializeField, Min(0.1f)] private float cooldown = 3f;
    [SerializeField, Min(0.1f)] private float flightTime = 0.55f;
    [SerializeField, Min(0f)] private float arcHeight = 1f;
    [SerializeField, Min(0.1f)] private float blastRadius = 5f;
    [SerializeField, Min(0f)] private float playerDamage = 25f;
    [SerializeField] private LayerMask blastLayers;
    [SerializeField, Min(0.1f)] private float chargeTime = 0.8f;
    [SerializeField] private ParticleSystem chargeEffect;

    private bool charging;
    private float fireAt;
    private NavMeshAgent agent;
    private EnemyHealth health;
    private EnemyKnockback knockback;
    private bool originalUpdateRotation;
    private GameObject projectile;
    private Tween flight;
    private Vector3 blastCenter;
    private float nextAttackTime;
    private float nextMoveCheck;

    public void SetTarget(PlayerHealth newTarget)
    {
        player = newTarget;
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<EnemyHealth>();
        knockback = GetComponent<EnemyKnockback>();
        originalUpdateRotation = agent.updateRotation;
        agent.stoppingDistance = attackRange - 0.5f;
    }

    private void Update()
    {
        if (!agent.isOnNavMesh || health.IsDead || player == null || player.IsDead)
        {
            StopTank();
            return;
        }

        if (knockback != null && knockback.IsActive)
        {
            SetCharging(false);
            return;
        }

        if (Time.timeScale <= 0f || flight != null) return;

        Vector3 direction = player.transform.position - transform.position;
        direction.y = 0f;

        if (direction.magnitude > attackRange)
        {
            SetCharging(false);
            FollowPlayer();
            return;
        }

        agent.isStopped = true;
        if (Time.time < nextAttackTime || shootPoint == null || projectilePrefab == null) return;

        bool facingPlayer = FacePlayer(direction);

        if (!charging)
        {
            if (facingPlayer && TryGetPlayerFloor(out _))
            {
                fireAt = Time.time + chargeTime;
                SetCharging(true);
            }
            return;
        }

        if (Time.time < fireAt) return;

        SetCharging(false);
        if (facingPlayer && TryGetPlayerFloor(out NavMeshHit floor))
        {
            FireProjectile(floor.position);
        }
    }

    private void SetCharging(bool active)
    {
        if (charging == active) return;
        charging = active;

        if (chargeEffect == null) return;

        if (charging)
        {
            chargeEffect.Play(true);
        }
        else
        {
            chargeEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void FollowPlayer()
    {
        if (Time.time < nextMoveCheck) return;
        nextMoveCheck = Time.time + 0.2f;

        agent.updateRotation = originalUpdateRotation;
        if (TryGetPlayerFloor(out NavMeshHit floor))
        {
            agent.isStopped = false;
            agent.SetDestination(floor.position);
        }
        else
        {
            agent.isStopped = true;
        }
    }

    private bool TryGetPlayerFloor(out NavMeshHit floor)
    {
        var filter = new NavMeshQueryFilter
        {
            agentTypeID = agent.agentTypeID,
            areaMask = agent.areaMask
        };
        return NavMesh.SamplePosition(player.transform.position, out floor, 4f, filter);
    }

    private bool FacePlayer(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.001f) return true;

        agent.updateRotation = false;
        Quaternion aim = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, aim, agent.angularSpeed * Time.deltaTime);
        return Quaternion.Angle(transform.rotation, aim) <= 3f;
    }

    private void FireProjectile(Vector3 targetPoint)
    {
        agent.ResetPath();
        blastCenter = targetPoint;
        projectile = Instantiate(projectilePrefab, shootPoint.position, shootPoint.rotation);

        flight = projectile.transform.DOJump(blastCenter, arcHeight, 1, flightTime)
            .SetEase(Ease.Linear)
            .OnComplete(Detonate);
    }

    private void Detonate()
    {
        flight = null;
        StopTank();
        nextAttackTime = Time.time + cooldown;
        PlayExplosion();

        Collider[] hits = Physics.OverlapSphere(
            blastCenter, blastRadius, blastLayers, QueryTriggerInteraction.Ignore);

        var hitTargets = new HashSet<IDamageable>();
        foreach (Collider hit in hits)
        {
            IDamageable receiver = hit.GetComponentInParent<IDamageable>();
            if (receiver == null || !hitTargets.Add(receiver)) continue;

            Vector3 direction = hit.bounds.center - blastCenter;

            if (receiver is PlayerHealth hitPlayer && hitPlayer == player)
            {
                hitPlayer.TakeDamage(new DamageInfo(playerDamage, blastCenter, direction, gameObject));
            }
            else if (receiver is DestructibleObject prop)
            {
                prop.TakeDamage(new DamageInfo(prop.CurrentHealth, blastCenter, direction, gameObject));
            }
        }
    }

    private void PlayExplosion()
    {
        if (explosionPrefab == null) return;

        GameObject effect = Instantiate(explosionPrefab, blastCenter, explosionPrefab.transform.rotation);
        foreach (ParticleSystem particle in effect.GetComponentsInChildren<ParticleSystem>())
        {
            var settings = particle.main;
            settings.loop = false;
        }
        Destroy(effect, 4f);
    }

    private void StopTank()
    {
        SetCharging(false);
        flight?.Kill();
        flight = null;

        if (projectile != null)
        {
            Destroy(projectile);
            projectile = null;
        }

        if (agent != null)
        {
            agent.updateRotation = originalUpdateRotation;
            if (agent.isOnNavMesh) agent.isStopped = true;
        }
    }

    private void OnDisable()
    {
        StopTank();
    }
}
