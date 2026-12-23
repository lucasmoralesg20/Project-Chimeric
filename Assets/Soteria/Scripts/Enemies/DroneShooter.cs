using System.Collections;
using UnityEngine;

public class DroneShooter : MonoBehaviour
{
    [SerializeField] private Transform shootPoint;
    [SerializeField] private LineRenderer shotLine;
    [SerializeField] private LayerMask shotLayers;
    [Tooltip("Alcance horizontal. La altura de vuelo no reduce la distancia desde la que puede disparar.")]
    [SerializeField] private float shotRange = 14f;
    [SerializeField] private float shotInterval = 1.5f;
    [SerializeField] private float damage = 5f;

    private DroneFollow follow;
    private PlayerHealth playerHealth;
    private EnemyHealth droneHealth;
    private float nextShotTime;

    private void Awake()
    {
        droneHealth = GetComponent<EnemyHealth>();
        follow = GetComponent<DroneFollow>();

        shotLine.positionCount = 2;
        shotLine.useWorldSpace = true;
        shotLine.enabled = false;

        nextShotTime = Time.time + shotInterval;
    }

    private void Update()
    {
        if (droneHealth.IsDead || !follow.IsOrbiting ||
            Time.timeScale <= 0f || Time.time < nextShotTime)
        {
            return;
        }

        Transform target = follow.Target;
        CapsuleCollider playerBody = follow.TargetBody;
        if (target == null || playerBody == null)
        {
            return;
        }

        // El spawner puede entregar el objetivo despues de Awake.
        if (playerHealth == null || playerHealth.transform != target)
        {
            playerHealth = target.GetComponent<PlayerHealth>();
        }
        if (playerHealth == null || playerHealth.IsDead)
        {
            return;
        }

        Vector3 horizontalDirection = target.position - transform.position;
        horizontalDirection.y = 0f;

        if (horizontalDirection.magnitude > shotRange ||
            Vector3.Angle(transform.forward, horizontalDirection) > 15f)
        {
            return;
        }

        nextShotTime = Time.time + shotInterval;
        FireShot(playerBody.bounds.center);
    }

    private void FireShot(Vector3 targetPoint)
    {
        Vector3 origin = shootPoint.position;
        AudioManager.PlaySfx("DroneShoot", origin);
        Vector3 aim = targetPoint - origin;
        Vector3 direction = aim.normalized;
        Vector3 end = targetPoint;

        if (Physics.Raycast(origin, direction, out RaycastHit hit,
            aim.magnitude, shotLayers, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;
            PlayerHealth receiver = hit.collider.GetComponentInParent<PlayerHealth>();

            if (receiver == playerHealth)
            {
                receiver.TakeDamage(new DamageInfo(damage, hit.point, direction, gameObject));
            }
        }

        StartCoroutine(DrawBullet(origin, end));
    }

    private IEnumerator DrawBullet(Vector3 start, Vector3 end)
    {
        float duration = 0.12f;
        float elapsed = 0f;
        shotLine.enabled = true;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float head = Mathf.Clamp01(elapsed / duration);
            float tail = Mathf.Clamp01(head - 0.35f);

            shotLine.SetPosition(0, Vector3.Lerp(start, end, tail));
            shotLine.SetPosition(1, Vector3.Lerp(start, end, head));

            yield return null;
        }

        shotLine.enabled = false;
    }
}
