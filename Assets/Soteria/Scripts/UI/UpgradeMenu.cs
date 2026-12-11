using System.Collections.Generic;
using UnityEngine;

public class UpgradeMenu : MonoBehaviour
{
    public PlayerHealth playerHealth;
    public PlayerFeedback playerFeedback;
    public PlayerStamina playerStamina;
    public PlayerMovement playerMovement;

    private bool gamePaused;
    private float previousTimeScale;
    private List<UpgradeType> chosenOnce = new List<UpgradeType>();

    public UpgradeData[] availableUpgrades;
    public UpgradeCard[] cards;

    private void OnEnable()
    {
        List<UpgradeData> remaining = new List<UpgradeData>(availableUpgrades);
        remaining.RemoveAll(upgrade => upgrade.onlyOnce && chosenOnce.Contains(upgrade.type));

        foreach (UpgradeCard card in cards)
        {
            int index = Random.Range(0, remaining.Count);
            card.ShowUpgrade(remaining[index]);
            remaining.RemoveAt(index);
        }
    }
    private void LateUpdate()
    {
        if (gamePaused)
        {
            return;
        }

        playerFeedback.CancelHitStop();
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        gamePaused = true;
    }
    public void ChooseUpgrade(UpgradeData upgrade)
    {
        if (!gamePaused)
        {
            return;
        }

        bool applied = false;

        if (upgrade.type == UpgradeType.MaxHealth)
        {
            applied = playerHealth.IncreaseMaxHealth(upgrade.amount);
        }
        else if (upgrade.type == UpgradeType.MaxStamina)
        {
            playerStamina.IncreaseMaxStamina(upgrade.amount);
            applied = true;
        }
        else if (upgrade.type == UpgradeType.JumpPower)
        {
            playerMovement.IncreaseJumpPower(upgrade.amount);
            applied = true;
        }
        else if (upgrade.type == UpgradeType.StaminaRegen)
        {
            playerStamina.IncreaseStaminaRegen(upgrade.amount);
            applied = true;
        }
        else if (upgrade.type == UpgradeType.DashDuration)
        {
            playerMovement.IncreaseDashDuration(upgrade.amount);
            applied = true;
        }
        else if (upgrade.type == UpgradeType.HealthRegen)
        {
            playerHealth.IncreaseHealthRegen(upgrade.amount);
            applied = true;
        }
        else if (upgrade.type == UpgradeType.HealOnDestruction)
        {
            playerHealth.IncreaseHealingOnDestruction(upgrade.amount);
            applied = true;
        }
        else if (upgrade.type == UpgradeType.FreeDash)
        {
            playerMovement.MakeDashFree();
            applied = true;
        }
        else if (upgrade.type == UpgradeType.WallJump)
        {
            playerMovement.UnlockWallJump();
            applied = true;
        }
        if (applied)
        {
            if (upgrade.onlyOnce)
            {
                chosenOnce.Add(upgrade.type);
            }
            gameObject.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (gamePaused)
        {
            Time.timeScale = previousTimeScale;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            gamePaused = false;
        }
    }
}
