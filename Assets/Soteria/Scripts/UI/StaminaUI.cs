using UnityEngine;

// Muestra la stamina del jugador cambiando el ancho del relleno de su barra.
// Escucha a PlayerStamina: la cantidad real de energia se controla en ese otro script.
[DisallowMultipleComponent]
public class StaminaUI : MonoBehaviour
{
    [SerializeField] private PlayerStamina stamina;
    [SerializeField] private RectTransform fill;
    [SerializeField] private HudStatRow row;
    private RectTransform bar;
    private float initialWidth;
    private float initialMaxStamina;

    private void Awake()
    {
        bar = GetComponent<RectTransform>();
        initialWidth = bar.rect.width;
        initialMaxStamina = stamina.MaxStamina;
    }
    // Al habilitarse durante Play, se suscribe a StaminaChanged para recibir cambios
    // y dibuja enseguida la reserva actual, sin esperar a que se gaste o regenere.
    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        stamina.StaminaChanged += Refresh;
        Refresh(stamina.CurrentStamina, stamina.MaxStamina);
    }

    // PlayerStamina la llama mediante su evento cada vez que cambia la reserva.
    // Convierte actual/maxima a un valor de 0 a 1 y lo usa como ancho del relleno.
    // Por ejemplo, 50 de 100 ocupa la mitad de la barra.
    private void Refresh(float current, float maximum)
    {
        float newWidth = initialWidth * (maximum / initialMaxStamina);
        if (row) newWidth = Mathf.Min(newWidth, row.maxWidth);
        bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, newWidth);
        float ratio = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
        fill.anchorMax = new Vector2(ratio, 1f);
        if (row) row.Refresh(current, maximum);
    }

    // Al deshabilitarse, deja de escuchar el evento para no recibir avisos oculto
    // ni acumular suscripciones duplicadas al volver a mostrar la barra.
    private void OnDisable()
    {
        if (stamina != null)
        {
            stamina.StaminaChanged -= Refresh;
        }
    }
}
