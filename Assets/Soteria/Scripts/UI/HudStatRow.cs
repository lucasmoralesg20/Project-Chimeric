using TMPro;
using UnityEngine;

// La etiqueta sigue el borde de la barra al desbloquear más capacidad.
public sealed class HudStatRow : MonoBehaviour
{
    public TMP_Text value;
    public RectTransform track;
    [Min(1)] public float baseWidth = 250f;
    [Min(1)] public float maxWidth = 335f;

    private float originalWidth;
    private int lastCurrent = -1;
    private int lastMax = -1;

    public void Refresh(float current, float maximum)
    {
        int amount = Mathf.CeilToInt(current);
        int total = Mathf.CeilToInt(maximum);
        if (amount == lastCurrent && total == lastMax) return;
        lastCurrent = amount;
        value.SetText("{0} / {1}", amount, total);
        if (lastMax == total) return;
        lastMax = total;

        var row = (RectTransform)transform;
        if (originalWidth == 0) originalWidth = row.rect.width;
        row.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
            originalWidth - baseWidth + track.rect.width);
    }
}
