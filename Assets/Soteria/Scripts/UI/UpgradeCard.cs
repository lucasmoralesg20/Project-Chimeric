using TMPro;
using UnityEngine;

public class UpgradeCard : MonoBehaviour
{
    public TMP_Text label;
    public UpgradeMenu menu;

    private UpgradeData upgrade;

    public void ShowUpgrade(UpgradeData selectedUpgrade)
    {
        upgrade = selectedUpgrade;

        string description = upgrade.description.Replace(
            "{amount}", upgrade.amount.ToString()
        );

        label.text = upgrade.title + "\n" + description;
    }

    public void Choose()
    {
        menu.ChooseUpgrade(upgrade);
    }
}