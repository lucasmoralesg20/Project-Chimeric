using UnityEngine;

public partial class PlayerAttack
{
    [SerializeField] private float burnDuration = 3f;
    [SerializeField] private float burnDamagePerSecond = 4f;
    [SerializeField] private GameObject burnFlamePrefab;
    [SerializeField] private DashFirePatch dashFirePrefab;
    [SerializeField] private float dashFireSpacing = 1.8f;

    private float dashFireLifetime;
    private float groundPoundFireLifetime;
    private int lastFireDash = -1;
    private Vector3 lastFirePosition;
    private bool lightAttacksIgnite;

    public bool HasBurnSource => dashFireLifetime > 0f || lightAttacksIgnite || groundPoundFireLifetime > 0f;

    public void IgniteEnemy(EnemyHealth enemy)
    {
        if (enemy.IsDead)
        {
            return;
        }

        EnemyBurn burn = enemy.GetComponent<EnemyBurn>();
        if (burn == null)
        {
            burn = enemy.gameObject.AddComponent<EnemyBurn>();
        }

        burn.Ignite(this, burnDuration, burnDamagePerSecond, burnFlamePrefab);
    }

    public void UnlockEmberHands()
    {
        lightAttacksIgnite = true;
    }

    public void IncreaseBurnDuration(float seconds)
    {
        burnDuration += seconds;
    }

    public void UnlockBurningGroundPound(float lifetime)
    {
        groundPoundFireLifetime = lifetime;
    }

    public void LeaveGroundPoundFire(Vector3 position, Vector3 groundNormal, float radius)
    {
        if (groundPoundFireLifetime <= 0f || radius <= 0f)
        {
            return;
        }

        float prefabRadius = dashFirePrefab.GetComponent<SphereCollider>().radius;
        float scale = ImpactScale * radius / prefabRadius;
        SpawnFirePatch(position, groundNormal, groundPoundFireLifetime, scale);
    }

    private void IgniteOnDamage(IDamageable target, DamageResult result)
    {
        if (result.DamageApplied > 0f && target is EnemyHealth enemy)
        {
            IgniteEnemy(enemy);
        }
    }

    public void ApplyBurnTick(EnemyHealth enemy, float amount)
    {
        var hit = new DamageInfo(
            amount,
            enemy.transform.position,
            Vector3.zero,
            damageSource.gameObject,
            knockbackMultiplier: 0f,
            isBurn: true);

        ApplyHit(enemy, hit);
    }

    public void UnlockDashFire(float lifetime)
    {
        dashFireLifetime = lifetime;
    }

    public void TryLeaveDashFire()
    {
        if (dashFireLifetime <= 0f || !movement.TryGetGroundBelow(2f, out RaycastHit ground))
        {
            return;
        }

        Vector3 position = ground.point;
        float scale = ImpactScale;
        // Al empezar otro dash se coloca fuego enseguida, aunque vuelva al mismo sitio.
        if (lastFireDash == movement.DashSequence &&
            Vector3.Distance(lastFirePosition, position) < dashFireSpacing * scale)
        {
            return;
        }

        SpawnFirePatch(position, ground.normal, dashFireLifetime, scale);
        lastFireDash = movement.DashSequence;
        lastFirePosition = position;
    }

    private void SpawnFirePatch(Vector3 position, Vector3 groundNormal, float lifetime, float scale)
    {
        DashFirePatch patch = Instantiate(dashFirePrefab, position, Quaternion.identity);
        patch.transform.localScale *= scale;
        patch.Initialize(this, lifetime, groundNormal);
    }
}
