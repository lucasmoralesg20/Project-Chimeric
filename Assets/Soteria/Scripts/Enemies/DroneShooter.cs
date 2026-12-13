using System.Collections;
using UnityEngine;

public class DroneShooter : MonoBehaviour
{
    [SerializeField] private Transform shootPoint;
    [SerializeField] private LineRenderer shotLine;
    [SerializeField] private LayerMask shotLayers;
    [SerializeField] private float shotRange = 14f;
    [SerializeField] private float shotInterval = 1.5f;
    [SerializeField] private float damage = 5f;

    private DroneFollow follow;
    private PlayerHealth playerHealth;
    private CapsuleCollider playerBody;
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
        if (target == null)
        {
            return;
        }

        // El spawner puede entregar el objetivo despues de Awake.
        if (playerHealth == null || playerHealth.transform != target)
        {
            playerHealth = target.GetComponent<PlayerHealth>();
            playerBody = target.GetComponent<CapsuleCollider>();
        }
        if (playerHealth == null || playerBody == null || playerHealth.IsDead)
        {
            return;
        }

        Vector3 aim = playerBody.bounds.center - shootPoint.position;

        Vector3 horizontalDirection = target.position - transform.position;
        horizontalDirection.y = 0f;

        if (aim.magnitude > shotRange ||
            Vector3.Angle(transform.forward, horizontalDirection) > 15f)
        {
            return;
        }

        nextShotTime = Time.time + shotInterval;
        FireShot(aim.normalized);
    }

    private void FireShot(Vector3 direction)
    {
        Vector3 origin = shootPoint.position;
        Vector3 end = origin + direction * shotRange;

        if (Physics.Raycast(origin, direction, out RaycastHit hit,
            shotRange, shotLayers, QueryTriggerInteraction.Ignore))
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
