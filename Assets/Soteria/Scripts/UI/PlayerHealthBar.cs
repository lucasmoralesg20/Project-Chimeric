using DG.Tweening;
using UnityEngine;

// Muestra la vida actual con el relleno y la capacidad máxima con el ancho de la barra.
[DisallowMultipleComponent]
public class PlayerHealthBar : MonoBehaviour
{
    [SerializeField] private PlayerHealth health;
    [SerializeField] private RectTransform fill;
    [SerializeField] private HudStatRow row;
    [SerializeField, Min(1f)] private float healthForMaxWidth = 600f;

    [Header("Indicador de daño")]
    [SerializeField] private Color damageBorderColor = new Color(1f, 0.35f, 0.28f, 1f);
    [SerializeField, Min(0.01f)] private float damageFlashDuration = 0.25f;

    private float initialMaxHealth;
    private HudPlate border;
    private Color restBorderColor;
    private Tween damageFlashTween;

    private void Awake()
    {
        initialMaxHealth = health.MaxHealth;
        if (row && row.TryGetComponent(out border))
        {
            restBorderColor = border.edge;
        }
    }

    // Al habilitarse durante Play, escucha HealthChanged y dibuja la vida actual
    // inmediatamente. Asi la barra tambien queda al dia despues de ocultarla y mostrarla.
    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        health.HealthChanged += Refresh;
        health.DamageTaken += FlashDamage;
        Refresh(health.CurrentHealth, health.MaxHealth);
    }

    private void Refresh(float current, float maximum)
    {
        float ratio = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
        fill.anchorMax = new Vector2(ratio, 1f);

        if (row)
        {
            float progress = Mathf.InverseLerp(initialMaxHealth, healthForMaxWidth, maximum);
            float width = Mathf.Lerp(row.baseWidth, row.maxWidth, progress);
            row.track.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            row.Refresh(current, maximum);
        }
    }

    private void FlashDamage(DamageInfo _)
    {
        if (!border)
        {
            return;
        }

        damageFlashTween?.Kill();
        SetBorderColor(damageBorderColor);
        damageFlashTween = DOTween.To(() => border.edge, SetBorderColor, restBorderColor, damageFlashDuration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(border.gameObject, LinkBehaviour.KillOnDisable)
            .OnKill(() => damageFlashTween = null);
    }

    private void SetBorderColor(Color tint)
    {
        border.edge = tint;
        border.SetVerticesDirty();
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.HealthChanged -= Refresh;
            health.DamageTaken -= FlashDamage;
        }

        damageFlashTween?.Kill();
        if (border)
        {
            SetBorderColor(restBorderColor);
        }
    }
}
