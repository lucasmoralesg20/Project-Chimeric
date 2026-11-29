using UnityEngine;

// Muestra la vida usando dos recortes: uno revela runas segun la vida maxima
// y el otro muestra la proporcion de vida actual. El dibujo conserva su tamaño.
[DisallowMultipleComponent]
public class PlayerHealthBar : MonoBehaviour
{
    [SerializeField] private PlayerHealth health;
    [SerializeField] private RectTransform fill;
    [Header("Revelado de runas al aumentar la vida maxima")]
    [SerializeField] private RectTransform fullRuneStrip;
    [SerializeField, Min(1f)] private float healthForFullStrip = 600f;

    private RectTransform capacity;

    // Unity lo llama una vez para guardar el rectangulo exterior de la barra,
    // cuyo ancho representa cuanta capacidad de vida tiene desbloqueada el jugador.
    private void Awake()
    {
        capacity = GetComponent<RectTransform>();
    }

    // Al habilitarse durante Play, escucha HealthChanged y dibuja la vida actual
    // inmediatamente. Asi la barra tambien queda al dia despues de ocultarla y mostrarla.
    private void OnEnable()
    {
        if (!Application.isPlaying || health == null || fill == null)
        {
            return;
        }
        health.HealthChanged += Refresh;
        Refresh(health.CurrentHealth, health.MaxHealth);
    }

    // PlayerHealth la llama mediante HealthChanged al recibir daño, restaurar vida
    // o aumentar la vida maxima. Ajusta el ancho exterior segun la capacidad maxima
    // y el relleno interior segun actual/maxima: una mejora revela mas runas;
    // perder vida oscurece una parte de las que ya estaban desbloqueadas.
    private void Refresh(float current, float maximum)
    {
        if (capacity != null && fullRuneStrip != null)
        {
            // La imagen mantiene su ancho completo. Este recorte exterior muestra
            // un tramo mas largo al aumentar el maximo; el interior muestra la vida actual.
            float revealed = Mathf.Clamp01(maximum / Mathf.Max(1f, healthForFullStrip));
            capacity.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                fullRuneStrip.rect.width * revealed);
        }

        if (fill != null)
        {
            float ratio = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
            fill.anchorMax = new Vector2(ratio, 1f);
        }
    }

    // Al deshabilitarse, deja de escuchar HealthChanged para evitar avisos
    // a una vista oculta y suscripciones repetidas cuando vuelva a habilitarse.
    private void OnDisable()
    {
        if (health != null)
        {
            health.HealthChanged -= Refresh;
        }
    }
}
