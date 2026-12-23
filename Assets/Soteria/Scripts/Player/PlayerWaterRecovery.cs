using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerMovement), typeof(PlayerHealth), typeof(CapsuleCollider))]
public sealed class PlayerWaterRecovery : MonoBehaviour
{
    [SerializeField] private Renderer waterSurface;
    [SerializeField] private Image fadeImage;
    [SerializeField] private ThirdPersonCamera cameraRig;

    [Header("Detección y retorno")]
    [SerializeField, Min(0f)] private float submersionDepth = 0.35f;
    [SerializeField, Min(0.02f)] private float saveInterval = 0.1f;
    [SerializeField, Min(0f)] private float edgeMargin = 0.35f;

    [Header("Fundido")]
    [SerializeField, Min(0f)] private float fadeOutSeconds = 0.25f;
    [SerializeField, Min(0f)] private float blackHoldSeconds = 0.10f;
    [SerializeField, Min(0f)] private float fadeInSeconds = 0.30f;

    private PlayerMovement movement;
    private PlayerHealth health;
    private CapsuleCollider capsule;
    private PlayerAttack attack;
    private PlayerAerialCombat aerialCombat;
    private PlayerFeedback feedback;
    private Pose spawnPose;
    private Pose lastSafePose;
    private float nextSaveTime;
    private float previousTimeScale;
    private bool recovering;
    private bool restoreAttack;
    private bool restoreAerialCombat;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        capsule = GetComponent<CapsuleCollider>();
        attack = GetComponentInChildren<PlayerAttack>(true);
        aerialCombat = GetComponentInChildren<PlayerAerialCombat>(true);
        feedback = GetComponentInChildren<PlayerFeedback>(true);
        if (waterSurface == null || fadeImage == null || cameraRig == null || attack == null || aerialCombat == null)
        {
            Debug.LogError("Water recovery needs the water surface, fade image, camera rig, and player combat components.", this);
            enabled = false;
            return;
        }

        spawnPose = new Pose(transform.position, transform.rotation);
        lastSafePose = spawnPose;
        fadeImage.enabled = false;
    }

    private void LateUpdate()
    {
        if (recovering || health.IsDead || !movement.isActiveAndEnabled || Time.timeScale <= 0f)
        {
            return;
        }

        float waterHeight = waterSurface.bounds.max.y;
        if (movement.GroundPosition.y <= waterHeight - submersionDepth)
        {
            StartCoroutine(Recover());
            return;
        }

        if (movement.IsGrounded && Time.time >= nextSaveTime)
        {
            nextSaveTime = Time.time + saveInterval;
            if (HasSafeGround(transform.position, waterHeight))
            {
                lastSafePose = new Pose(transform.position, transform.rotation);
            }
        }
    }

    // Comprueba también el contorno de la cápsula para evitar guardar justo sobre el borde.
    private bool HasSafeGround(Vector3 position, float waterHeight)
    {
        Vector3 probe = position + (movement.GroundPosition - transform.position);
        Vector3 scale = transform.lossyScale;
        float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) + edgeMargin;
        float maxDrop = movement.GroundProbeRadius + 0.45f;
        Vector3 side = Vector3.right * radius;
        Vector3 front = Vector3.forward * radius;

        return IsDryGround(probe, maxDrop, waterHeight)
            && IsDryGround(probe + side, maxDrop, waterHeight)
            && IsDryGround(probe - side, maxDrop, waterHeight)
            && IsDryGround(probe + front, maxDrop, waterHeight)
            && IsDryGround(probe - front, maxDrop, waterHeight);
    }

    private bool IsDryGround(Vector3 probe, float maxDrop, float waterHeight)
    {
        return movement.TryGetGroundBelow(probe, maxDrop, out RaycastHit ground)
            && ground.rigidbody == null
            && ground.normal.y >= 0.65f
            && ground.point.y > waterHeight;
    }

    private IEnumerator Recover()
    {
        // Termina el hitstop antes de guardar la escala de tiempo que vamos a restaurar.
        if (feedback != null)
        {
            feedback.CancelHitStop();
        }
        previousTimeScale = Time.timeScale;
        recovering = true;
        Time.timeScale = 0f;

        restoreAttack = attack.enabled;
        restoreAerialCombat = aerialCombat.enabled;
        movement.enabled = false;
        attack.enabled = false;
        aerialCombat.enabled = false;

        SetFadeAlpha(0f);
        fadeImage.enabled = true;
        yield return FadeScreen(1f, fadeOutSeconds);

        if (!HasSafeGround(lastSafePose.position, waterSurface.bounds.max.y))
        {
            lastSafePose = spawnPose;
        }
        movement.ReturnToSafePosition(lastSafePose);
        cameraRig.SnapToTarget();

        yield return new WaitForSecondsRealtime(blackHoldSeconds);
        yield return FadeScreen(0f, fadeInSeconds);
        FinishRecovery();
    }

    private IEnumerator FadeScreen(float targetAlpha, float duration)
    {
        float startAlpha = fadeImage.color.a;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            SetFadeAlpha(Mathf.SmoothStep(startAlpha, targetAlpha, elapsed / duration));
            yield return null;
        }
        SetFadeAlpha(targetAlpha);
    }

    private void SetFadeAlpha(float alpha)
    {
        fadeImage.color = new Color(0f, 0f, 0f, alpha);
    }

    private void OnDisable()
    {
        if (recovering)
        {
            StopAllCoroutines();
            FinishRecovery();
        }
    }

    private void FinishRecovery()
    {
        recovering = false;
        if (fadeImage != null)
        {
            fadeImage.enabled = false;
        }
        if (health != null && !health.IsDead)
        {
            movement.enabled = true;
            attack.enabled = restoreAttack;
            aerialCombat.enabled = restoreAerialCombat;
        }
        Time.timeScale = previousTimeScale;
    }
}
