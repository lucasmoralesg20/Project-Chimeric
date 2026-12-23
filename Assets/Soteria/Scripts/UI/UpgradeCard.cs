using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UpgradeCard : MonoBehaviour
{
    public TMP_Text label;
    public UpgradeMenu menu;
    public TMP_Text heading;
    public Image symbol;
    [Tooltip("En el orden de UpgradeType. Se comparte el mismo diseño para las tres cartas.")]
    public Sprite[] symbols;

    private UpgradeData upgrade;

    public void ShowUpgrade(UpgradeData selectedUpgrade)
    {
        upgrade = selectedUpgrade;

        string description = upgrade.description.Replace(
            "{amount}", upgrade.amount.ToString()
        );

        if (heading) heading.text = upgrade.title.Trim().ToUpperInvariant();
        label.text = heading ? description.Trim() : upgrade.title + "\n" + description;
        int index = (int)upgrade.type;
        if (symbol && symbols != null && index >= 0 && index < symbols.Length)
            symbol.sprite = symbols[index];
    }

    public void Choose()
    {
        menu.ChooseUpgrade(upgrade);
    }
}
