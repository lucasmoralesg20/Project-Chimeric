using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

// Hace temblar y destellar el visual de un objeto que recibe daño y sigue intacto.
// DestructibleObject la usa para mostrar que el golpe tuvo efecto antes de romperlo.
[DisallowMultipleComponent]
public class ObjectHitFeedback : MonoBehaviour
{
    [Tooltip("Solo el visual. Sus descendientes no deben tener colliders.")]
    [SerializeField] private Transform visualRoot;
    [SerializeField, Min(0.01f)] private float duration = 0.18f;
    [SerializeField, Min(0f)] private float shakeDistance = 0.045f;
    [SerializeField, Min(0f)] private float shakeAngle = 2f;
    [SerializeField] private Color flashColor = new Color(1f, 0.94f, 0.6f, 1f);
    [SerializeField, Range(0f, 1f)] private float flashAmount = 0.7f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private Vector3 restPosition;
    private Quaternion restRotation;
    private Tween positionTween;
    private Tween rotationTween;
    private Tween flashTween;
    private float flashWeight;
    private bool initialized;
    private List<FlashSlot> flashSlots;

    // Guarda el color y los ajustes originales de un material de un Renderer,
    // junto con una copia de ajustes para aplicar el destello y poder restaurarlo.
    private sealed class FlashSlot
    {
        public Renderer Renderer;
        public int MaterialIndex;
        public Color BaseColor;
        public MaterialPropertyBlock Original;
        public MaterialPropertyBlock Working;
    }

    // Unity lo llama una vez para guardar posicion y giro originales del visual.
    // La preparacion de colores se deja para el primer golpe que reciba el objeto.
    private void Awake()
    {
        if (visualRoot == null)
        {
            return;
        }

        restPosition = visualRoot.localPosition;
        restRotation = visualRoot.localRotation;
        initialized = true;
    }

    // DestructibleObject la llama cuando recibe daño pero aun tiene vida.
    // Cancela la reaccion anterior, sacude el visual en la direccion del golpe
    // y aplica un destello que pierde intensidad hasta recuperar el color original.
    public void PlayHit(Vector3 direction)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !initialized)
        {
            return;
        }

        CancelFeedback();
        if (flashSlots == null)
        {
            CacheFlashSlots();
        }

        // Convierte la direccion del mundo al espacio local del visual y compensa
        // la escala del padre, util para arboles colocados con tamaños distintos.
        Vector3 localPush = visualRoot.parent.InverseTransformVector(direction * shakeDistance);
        Vector3 tilt = new Vector3(-localPush.z, 0f, localPush.x).normalized * shakeAngle;
        positionTween = visualRoot.DOPunchPosition(localPush, duration, 7, 0.4f)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);
        rotationTween = visualRoot.DOPunchRotation(tilt, duration, 7, 0.4f)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable);

        SetFlash(1f);
        flashTween = DOTween.To(() => flashWeight, SetFlash, 0f, duration)
            .SetEase(Ease.OutQuad)
            .SetTarget(this)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(RestoreMaterials);
    }

    // PlayHit la llama solo en el primer impacto. Reune los materiales con color
    // y guarda sus ajustes. MaterialPropertyBlock permite cambiar el color de esta
    // pieza sin modificar el material compartido por otros objetos de la ciudad.
    private void CacheFlashSlots()
    {
        // Prepara los bloques al golpear este objeto, sin reservarlos para toda la ciudad.
        flashSlots = new List<FlashSlot>();
        foreach (Renderer renderer in visualRoot.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null || !material.HasProperty(ColorId))
                {
                    continue;
                }

                var original = new MaterialPropertyBlock();
                var working = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(original, i);
                renderer.GetPropertyBlock(working, i);
                flashSlots.Add(new FlashSlot
                {
                    Renderer = renderer,
                    MaterialIndex = i,
                    BaseColor = original.HasColor(ColorId) ? original.GetColor(ColorId) : material.GetColor(ColorId),
                    Original = original,
                    Working = working
                });
            }
        }
    }

    // DOTween la llama durante el destello con una intensidad que baja de 1 a 0.
    // Mezcla cada color original con el color de impacto segun esa intensidad
    // y conserva la transparencia que tenia el material.
    private void SetFlash(float weight)
    {
        flashWeight = weight;
        foreach (FlashSlot slot in flashSlots)
        {
            Color tint = Color.Lerp(slot.BaseColor, flashColor, weight * flashAmount);
            tint.a = slot.BaseColor.a;
            slot.Working.SetColor(ColorId, tint);
            slot.Renderer.SetPropertyBlock(slot.Working, slot.MaterialIndex);
        }
    }

    // Devuelve a cada Renderer sus ajustes originales de material.
    // Se usa al terminar el destello o al cancelar la reaccion.
    private void RestoreMaterials()
    {
        if (flashSlots == null)
        {
            return;
        }

        foreach (FlashSlot slot in flashSlots)
        {
            if (slot.Renderer != null)
            {
                slot.Renderer.SetPropertyBlock(slot.Original, slot.MaterialIndex);
            }
        }
    }

    // Detiene sacudida, giro y destello y restaura la posicion, el giro y los colores.
    // DestructibleObject la llama antes de sustituir el intacto por sus fragmentos.
    public void CancelFeedback()
    {
        positionTween?.Kill();
        rotationTween?.Kill();
        flashTween?.Kill();
        if (initialized && visualRoot != null)
        {
            visualRoot.SetLocalPositionAndRotation(restPosition, restRotation);
        }
        RestoreMaterials();
        flashWeight = 0f;
    }

    // Unity lo llama al deshabilitar el componente y retira cualquier reaccion activa.
    private void OnDisable()
    {
        CancelFeedback();
    }
}
