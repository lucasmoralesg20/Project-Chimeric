using UnityEngine;

[CreateAssetMenu(menuName = "Chimeric/Upgrade")]
public class UpgradeData : ScriptableObject
{
    public string title;
    public string description;
    public UpgradeType type;
    public float amount;
    public bool onlyOnce;
}

public enum UpgradeType
{
    MaxHealth,
    MaxStamina,
    JumpPower,
    StaminaRegen,
    DashDuration,
    HealthRegen,
    HealOnDestruction,
    FreeDash,
    WallJump
}
