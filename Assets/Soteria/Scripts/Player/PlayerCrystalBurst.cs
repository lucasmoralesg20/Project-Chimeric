using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCrystalBurst : MonoBehaviour
{
    public PlayerAttack playerAttack;
    public float pulseIntervalSeconds = 0.45f;
    public float cooldownSeconds = 15f;

    private PlayerAnimation playerAnimation;
    private InputAction activateAction;
    private bool unlocked;
    private bool isPulsing;
    private int pulseCount;
    private float readyAt;

    public bool IsUnlocked => unlocked;
    public bool IsPulsing => isPulsing;
    public float SecondsRemaining => Mathf.Max(0f, readyAt - Time.time);

    private void Awake()
    {
        playerAnimation = GetComponent<PlayerAnimation>();
        PlayerInput playerInput = GetComponent<PlayerInput>();
        activateAction = playerInput.actions.FindAction("Player/ActiveAbility2", true);
    }

    public void UnlockBurst(int amount)
    {
        pulseCount = amount;
        unlocked = true;
    }

    private void Update()
    {
        if (!unlocked || isPulsing || Time.timeScale <= 0f ||
            Time.time < readyAt || !activateAction.WasPressedThisFrame())
        {
            return;
        }

        playerAnimation.PlayAbilityRoar();
        AudioManager.PlaySfx("QuimeraGrunt", transform.position);
        AudioManager.PlaySfx("AreaAttack", transform.position);
        StartCoroutine(PlayBurst());
    }

    private IEnumerator PlayBurst()
    {
        isPulsing = true;

        for (int pulse = 1; pulse <= pulseCount; pulse++)
        {
            playerAttack.PlayCrystalPulse();

            if (pulse < pulseCount)
            {
                yield return new WaitForSeconds(pulseIntervalSeconds);
            }
        }

        readyAt = Time.time + cooldownSeconds;
        isPulsing = false;
    }
}
