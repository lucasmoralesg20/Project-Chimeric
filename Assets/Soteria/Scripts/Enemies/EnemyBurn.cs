using UnityEngine;

public class EnemyBurn : MonoBehaviour
{
    private const float TickInterval = 0.5f;

    private EnemyHealth enemy;
    private PlayerAttack source;
    private float damagePerSecond;
    private float burnUntil;
    private float nextTickAt;
    private GameObject leftFlame;
    private GameObject rightFlame;

    private void Awake()
    {
        enemy = GetComponent<EnemyHealth>();
        enabled = false;
    }

    public void Ignite(PlayerAttack attacker, float duration, float damage, GameObject flamePrefab)
    {
        if (!enabled || Time.time >= burnUntil)
        {
            nextTickAt = Time.time + TickInterval;
        }

        source = attacker;
        damagePerSecond = damage;
        burnUntil = Time.time + duration;
        if (leftFlame == null)
        {
            Collider body = GetComponentInChildren<Collider>();
            Vector3 center = body != null ? body.bounds.center : transform.position;
            float separation = body != null ? Mathf.Clamp(body.bounds.extents.x * 0.5f, 0.2f, 0.8f) : 0.3f;
            Vector3 side = transform.right * separation;
            leftFlame = CreateBodyFlame(flamePrefab, center - side);
            rightFlame = CreateBodyFlame(flamePrefab, center + side);
        }
        enabled = true;
    }

    private GameObject CreateBodyFlame(GameObject flamePrefab, Vector3 position)
    {
        GameObject flame = Instantiate(flamePrefab, position, Quaternion.identity, transform);
        flame.transform.localScale *= 0.35f;
        foreach (var particles in flame.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
        }
        return flame;
    }

    private void Update()
    {
        if (enemy.IsDead || source == null)
        {
            enabled = false;
            return;
        }

        if (Time.timeScale <= 0f)
        {
            return;
        }

        while (Time.time >= nextTickAt && nextTickAt <= burnUntil && !enemy.IsDead)
        {
            source.ApplyBurnTick(enemy, damagePerSecond * TickInterval);
            nextTickAt += TickInterval;
        }

        if (enemy.IsDead || Time.time >= burnUntil)
        {
            enabled = false;
        }
    }

    private void OnDisable()
    {
        Destroy(leftFlame);
        Destroy(rightFlame);
        leftFlame = null;
        rightFlame = null;
        burnUntil = 0f;
    }
}
