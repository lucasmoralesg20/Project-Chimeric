using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShield : MonoBehaviour
{
    public GameObject shieldPrefab;
    private GameObject shieldVisual;
    public float cooldownSeconds = 12f;

    private PlayerAnimation playerAnimation;
    private InputAction activateAction;
    private bool unlocked;
    private float durationSeconds;
    private float activeUntil;
    private float readyAt;

    public bool IsActive => isActiveAndEnabled && Time.time < activeUntil;
    public bool IsUnlocked => unlocked;
    public float SecondsRemaining => Mathf.Max(0f, (IsActive ? activeUntil : readyAt) - Time.time);

    private void Awake()
    {
        playerAnimation = GetComponent<PlayerAnimation>();
        PlayerInput playerInput = GetComponent<PlayerInput>();
        activateAction = playerInput.actions.FindAction("Player/ActiveAbility1", true);

        shieldVisual = Instantiate(shieldPrefab, transform);
        shieldVisual.SetActive(false);
    }

    public void UnlockShield(float duration)
    {
        durationSeconds = duration;
        unlocked = true;
    }

    private void Update()
    {
        if (shieldVisual.activeSelf && !IsActive)
        {
            shieldVisual.SetActive(false);
        }

        if (!unlocked || Time.timeScale <= 0f || Time.time < readyAt ||
            !activateAction.WasPressedThisFrame())
        {
            return;
        }

        activeUntil = Time.time + durationSeconds;
        readyAt = activeUntil + cooldownSeconds;
        shieldVisual.SetActive(true);
        playerAnimation.PlayAbilityRoar();
    }
}
