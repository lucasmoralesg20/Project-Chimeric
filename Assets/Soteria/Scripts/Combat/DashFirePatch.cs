using UnityEngine;

public class DashFirePatch : MonoBehaviour
{
    [SerializeField] private Transform fireArea;

    private PlayerAttack source;

    public void Initialize(PlayerAttack owner, float lifetime, Vector3 groundNormal)
    {
        source = owner;

        SphereCollider trigger = GetComponent<SphereCollider>();
        float radius = trigger.radius;
        fireArea.localScale = new Vector3(radius, 1f, radius);
        Vector3 center = trigger.center;
        fireArea.localPosition = new Vector3(center.x, fireArea.localPosition.y, center.z);
        fireArea.up = groundNormal;

        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (source == null || other.isTrigger)
        {
            return;
        }

        EnemyHealth enemy = other.GetComponentInParent<EnemyHealth>();
        if (enemy != null)
        {
            source.IgniteEnemy(enemy);
        }
    }
}
