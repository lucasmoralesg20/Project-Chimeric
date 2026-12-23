using System;
using System.Collections.Generic;
using UnityEngine;

internal static class AreaDamage
{
    public static int Apply(Vector3 center, float radius, LayerMask layers, Transform attacker,
        float knockbackMultiplier, Func<Collider, IDamageable> findReceiver,
        Func<IDamageable, (float Amount, bool BreaksDestructible)> damageForTarget,
        Action<IDamageable, DamageInfo, DamageResult> onDamageApplied = null)
    {
        Collider[] colliders = Physics.OverlapSphere(center, radius, layers, QueryTriggerInteraction.Ignore);
        var hitTargets = new HashSet<IDamageable>();
        int hitCount = 0;

        foreach (Collider collider in colliders)
        {
            if (collider == null || !collider.enabled)
            {
                continue;
            }

            IDamageable target = findReceiver(collider);
            if (target == null || !hitTargets.Add(target))
            {
                continue;
            }

            var (amount, breaksDestructible) = damageForTarget(target);
            Bounds bounds = collider.bounds;
            Vector3 direction = bounds.center - center;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = attacker.forward;
            }

            var hit = new DamageInfo(amount, bounds.ClosestPoint(center), direction, attacker.gameObject,
                knockbackMultiplier, hitCollider: collider, breaksDestructible: breaksDestructible);
            DamageResult result = target.TakeDamage(hit);
            if (result.WasApplied)
            {
                hitCount++;
                onDamageApplied?.Invoke(target, hit, result);
            }
        }

        return hitCount;
    }
}
