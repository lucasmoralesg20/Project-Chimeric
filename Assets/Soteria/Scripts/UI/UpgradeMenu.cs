using System.Collections.Generic;
using UnityEngine;

public class UpgradeMenu : MonoBehaviour
{
    public PlayerHealth playerHealth;
    public PlayerFeedback playerFeedback;
    public PlayerStamina playerStamina;
    public PlayerMovement playerMovement;
    public PlayerShield playerShield;
    public PlayerCrystalBurst playerCrystalBurst;
    public PlayerAttack playerAttack;

    private bool gamePaused;
    private float previousTimeScale;
    private readonly HashSet<UpgradeType> chosenOnce = new HashSet<UpgradeType>();

    public UpgradeData[] availableUpgrades;
    public UpgradeCard[] cards;

    private void OnEnable()
    {
        List<UpgradeData> remaining = new List<UpgradeData>(availableUpgrades);
        remaining.RemoveAll(upgrade => upgrade.onlyOnce && chosenOnce.Contains(upgrade.type));
        remaining.RemoveAll(upgrade => upgrade.type == UpgradeType.BurnDuration && !playerAttack.HasBurnSource);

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
        if (!gamePaused || !ApplyUpgrade(upgrade))
        {
            return;
        }

        if (upgrade.onlyOnce)
        {
            chosenOnce.Add(upgrade.type);
        }
        gameObject.SetActive(false);
    }

    private bool ApplyUpgrade(UpgradeData upgrade)
    {
        float amount = upgrade.amount;
        switch (upgrade.type)
        {
            case UpgradeType.MaxHealth:
                return playerHealth.IncreaseMaxHealth(amount);
            case UpgradeType.MaxStamina:
                playerStamina.IncreaseMaxStamina(amount);
                break;
            case UpgradeType.JumpPower:
                playerMovement.IncreaseJumpPower(amount);
                break;
            case UpgradeType.StaminaRegen:
                playerStamina.IncreaseStaminaRegen(amount);
                break;
            case UpgradeType.DashDuration:
                playerMovement.IncreaseDashDuration(amount);
                break;
            case UpgradeType.HealthRegen:
                playerHealth.IncreaseHealthRegen(amount);
                break;
            case UpgradeType.HealOnDestruction:
                playerHealth.IncreaseHealingOnDestruction(amount);
                break;
            case UpgradeType.FreeDash:
                playerMovement.MakeDashFree();
                break;
            case UpgradeType.WallJump:
                playerMovement.UnlockWallJump();
                break;
            case UpgradeType.ActiveShield:
                playerShield.UnlockShield(amount);
                break;
            case UpgradeType.CrystalBurst:
                playerCrystalBurst.UnlockBurst(Mathf.RoundToInt(amount));
                break;
            case UpgradeType.PunchKnockback:
                playerAttack.IncreasePunchKnockback(amount);
                break;
            case UpgradeType.AreaDamage:
                playerAttack.IncreaseAreaDamage(amount);
                break;
            case UpgradeType.DashFire:
                playerAttack.UnlockDashFire(amount);
                break;
            case UpgradeType.EmberHands:
                playerAttack.UnlockEmberHands();
                break;
            case UpgradeType.BurnDuration:
                playerAttack.IncreaseBurnDuration(amount);
                break;
            case UpgradeType.BurningGroundPound:
                playerAttack.UnlockBurningGroundPound(amount);
                break;
            case UpgradeType.AerialDamage:
                playerAttack.IncreaseAerialDamage(amount);
                break;
            case UpgradeType.DashDestruction:
                playerAttack.UnlockDashDestruction();
                break;
            case UpgradeType.ObjectDamage:
                playerAttack.UnlockObjectDamageUpgrade(amount);
                break;
            default:
                return false;
        }

        return true;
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
