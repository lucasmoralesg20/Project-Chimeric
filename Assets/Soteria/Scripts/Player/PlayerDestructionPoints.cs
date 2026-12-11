using UnityEngine;
using UnityEngine.Events;
using System.Collections;

public class PlayerDestructionPoints : MonoBehaviour
{
    public UnityEngine.UI.Image destructionFill;
    public int destructionPoints = 0;

    public TMPro.TMP_Text levelText;
    public Animator levelUpAnimator;
    public int firstLevelPoints = 10;
    public UnityEvent onLevelUp = new UnityEvent();
    public float upgradeMenuDelay = 0.6f;
    private int pointsNeeded;
    private int pointsInLevel = 0;
    private int level = 1;

    private void Start()
    {
        pointsNeeded = firstLevelPoints;
        destructionFill.fillAmount = 0f;
        levelText.text = $"LV: {level}";
    }
    private IEnumerator ShowUpgradeMenuAfterDelay()
    {
        yield return new WaitForSecondsRealtime(upgradeMenuDelay);
        onLevelUp.Invoke();
    }

    public void AddPoints(int amount, string reason)
    {
        destructionPoints += amount;
        pointsInLevel += amount;

        Debug.Log($"Ganaste {amount} Destruction Points por {reason}. Total: {destructionPoints}.");

        if (pointsInLevel >= pointsNeeded)
        {
            pointsInLevel -= pointsNeeded;
            level++;
            transform.localScale *= 1.10f;
            levelText.text = $"LV: {level}";

            levelUpAnimator.SetTrigger("LevelUp");

            // Dividir por 5 da el 20 %. Redondeamos hacia arriba.
            int extraPoints = Mathf.CeilToInt(pointsNeeded / 5f);
            pointsNeeded += extraPoints;
            Debug.Log($"Subiste al nivel {level}. Próxima meta: {pointsNeeded} puntos.");
            StartCoroutine(ShowUpgradeMenuAfterDelay());
        }

        destructionFill.fillAmount = (float)pointsInLevel / pointsNeeded;
    }
}
