using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class WaterfrontHUD : MonoBehaviour
{
    [Header("Partida")]
    public EnemySpawner spawner;
    public TMP_Text clock;

    [Header("Habilidades")]
    public PlayerShield shield;
    public PlayerCrystalBurst burst;
    public PlayerMovement movement;
    public AbilityView shieldView;
    public AbilityView burstView;
    public AbilityView dashView;

    private static readonly Color Paper = new Color32(255, 248, 228, 255);
    private static readonly Color Yellow = new Color32(255, 219, 0, 255);
    private static readonly Color Muted = new Color32(96, 109, 115, 255);
    private int lastSecond = -1;

    // El reloj usa el tiempo de juego del generador, que se detiene durante las mejoras.
    private void LateUpdate()
    {
        int seconds = Mathf.FloorToInt(spawner.ElapsedTime);
        if (seconds != lastSecond)
        {
            lastSecond = seconds;
            clock.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        shieldView.Draw(shield.IsUnlocked, shield.IsActive, shield.SecondsRemaining);
        burstView.Draw(burst.IsUnlocked, burst.IsPulsing, burst.SecondsRemaining);
        dashView.Draw(true, movement.IsDashing, movement.DashCooldownRemaining, movement.HasDashStamina);
    }

    [System.Serializable]
    public class AbilityView
    {
        public CanvasGroup content;
        public TMP_Text state;
        public Graphic accent;
        private int lastSeconds = -1;
        private string lastStatus;

        // Los tres iconos comparten los mismos estados visuales.
        public void Draw(bool unlocked, bool active, float remaining, bool enoughStamina = true)
        {
            int seconds = Mathf.CeilToInt(remaining);
            string status = !unlocked ? "BLOQ." : active ? "ACTIVO" :
                seconds > 0 ? "RECARGA" : !enoughStamina ? "ESTAMINA" : "";
            if (lastStatus == status && lastSeconds == seconds) return;
            lastStatus = status;
            lastSeconds = seconds;

            bool ready = status == "";
            content.alpha = active || ready ? 1f : 0.54f;
            accent.color = active || ready ? Yellow : Muted;
            state.transform.parent.gameObject.SetActive(!ready);
            state.color = active ? Yellow : Paper;
            if (unlocked && seconds > 0)
                state.SetText("{0} s", seconds);
            else
                state.text = status;
        }
    }
}
