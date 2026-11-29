using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Activa la fisica de los fragmentos de un objeto roto y controla su desaparicion.
// El tiempo de vida incluye el tramo final en el que se vuelven transparentes.
[DisallowMultipleComponent]
public class FracturedDebris : MonoBehaviour
{
    [Header("Restos")]
    [SerializeField] private Rigidbody[] fragments;
    [SerializeField, Min(0.1f)] private float lifetime = 5f;

    [Header("Difuminado antes de desaparecer")]
    [SerializeField, Min(0f)] private float fadeDuration = 1.5f;
    [SerializeField] private Material standardFadeMaterial;
    [SerializeField] private Shader celFadeShader;

    [Header("Movimiento al romperse")]
    [SerializeField, Min(0f)] private float pushSpeed = 7f;
    [SerializeField, Min(0f)] private float liftSpeed = 2f;
    [SerializeField, Min(0f)] private float spreadSpeed = 1f;
    [SerializeField, Min(0f)] private float spinSpeed = 2f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private readonly List<Material> fadeMaterials = new List<Material>();
    private readonly List<Color> fadeColors = new List<Color>();
    private bool released;

    public bool IsReleased => released;
    public float Lifetime => lifetime;
    public float FadeDuration => Mathf.Min(fadeDuration, lifetime);

    // Unity lo llama una vez. Si no hay una lista asignada, busca los Rigidbody
    // de los hijos para saber que piezas debe soltar al romperse.
    private void Awake()
    {
        if (fragments == null || fragments.Length == 0)
        {
            fragments = GetComponentsInChildren<Rigidbody>(true);
        }
    }

    // DestructibleObject la llama despues de crear la version fracturada.
    // Suelta cada pieza, activa gravedad y aplica avance, elevacion, dispersion
    // y giro. Solo se permite una liberacion; despues programa el difuminado y borrado.
    public void Release(DamageInfo damage)
    {
        if (!Application.isPlaying || released)
        {
            return;
        }

        released = true;
        foreach (Rigidbody fragment in fragments)
        {
            Vector3 spread = fragment.worldCenterOfMass - damage.Point;
            spread = spread.sqrMagnitude > 0.0001f ? spread.normalized : Vector3.up;
            fragment.isKinematic = false;
            fragment.useGravity = true;
            fragment.AddForce(damage.Direction * pushSpeed + Vector3.up * liftSpeed +
                spread * spreadSpeed, ForceMode.VelocityChange);
            fragment.angularVelocity = Random.insideUnitSphere * spinSpeed;
        }

        StartCoroutine(FadeBeforeRemoval());
        // El borrado elimina el grupo entero con sus colliders, aunque el
        // difuminado no llegue a ejecutarse o algun material no sea compatible.
        Destroy(gameObject, lifetime);
    }

    // Es una corrutina: puede esperar y continuar en otros frames sin detener el juego.
    // Release la inicia para esperar hasta el final de la vida de los restos
    // y reducir su opacidad gradualmente antes del borrado ya programado.
    private IEnumerator FadeBeforeRemoval()
    {
        float duration = FadeDuration;
        if (duration <= 0f)
        {
            yield break;
        }

        float fadeStartsAt = Time.time + lifetime - duration;
        float removalTime = Time.time + lifetime;
        yield return new WaitForSeconds(lifetime - duration);

        PrepareFadeMaterials();
        while (Time.time < removalTime)
        {
            float progress = (Time.time - fadeStartsAt) / duration;
            SetOpacity(1f - Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
        }

        SetOpacity(0f);
    }

    // Prepara copias temporales de los materiales para poder hacerlos transparentes
    // sin cambiar los materiales originales del proyecto. Reutiliza una copia
    // por material dentro de este grupo y ajusta los shaders compatibles.
    private void PrepareFadeMaterials()
    {
        // Las piezas del grupo que usaban el mismo material comparten su copia temporal.
        var copies = new Dictionary<Material, Material>();
        foreach (Renderer fragmentRenderer in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = fragmentRenderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material source = materials[i];
                if (source == null || !source.HasProperty(ColorId))
                {
                    continue;
                }

                if (!copies.TryGetValue(source, out Material copy))
                {
                    copy = new Material(source)
                    {
                        name = source.name + " (Debris fade)",
                        hideFlags = HideFlags.DontSave
                    };

                    if (source.shader.name == "Soteria/Cel Lit" && celFadeShader != null)
                    {
                        copy.shader = celFadeShader;
                    }
                    else if (source.shader.name == "Standard")
                    {
                        // Esta referencia permite incluir la variante transparente
                        // del shader en la version compilada del juego.
                        if (standardFadeMaterial != null)
                        {
                            copy.shader = standardFadeMaterial.shader;
                        }

                        copy.SetFloat("_Mode", 2f);
                        copy.SetOverrideTag("RenderType", "Transparent");
                        copy.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                        copy.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                        copy.SetInt("_ZWrite", 0);
                        copy.DisableKeyword("_ALPHATEST_ON");
                        copy.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                        copy.EnableKeyword("_ALPHABLEND_ON");
                        copy.renderQueue = (int)RenderQueue.Transparent;
                    }

                    copies.Add(source, copy);
                    fadeMaterials.Add(copy);
                    fadeColors.Add(source.GetColor(ColorId));
                }

                materials[i] = copy;
            }

            fragmentRenderer.sharedMaterials = materials;
        }
    }

    // FadeBeforeRemoval la llama con un valor de 1 (visible) a 0 (transparente).
    // Multiplica la transparencia original de cada material temporal por ese valor.
    private void SetOpacity(float opacity)
    {
        for (int i = 0; i < fadeMaterials.Count; i++)
        {
            Color color = fadeColors[i];
            color.a *= opacity;
            fadeMaterials[i].SetColor(ColorId, color);
        }
    }

    // Unity lo llama al eliminar los restos. Libera las copias de materiales
    // creadas para el difuminado para que no sigan ocupando memoria.
    private void OnDestroy()
    {
        foreach (Material material in fadeMaterials)
        {
            if (Application.isPlaying)
            {
                Destroy(material);
            }
            else
            {
                DestroyImmediate(material);
            }
        }
    }
}
