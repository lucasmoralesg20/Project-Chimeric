using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Los fragmentos y el soldado usan el mismo fundido antes de desaparecer.
public class RendererFade : MonoBehaviour
{
    public const float DefaultDuration = 1.5f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private readonly List<Material> fadeMaterials = new List<Material>();
    private readonly List<Color> fadeColors = new List<Color>();

    // lifetime incluye la espera inicial y el tramo final que se vuelve transparente.
    public void Play(float lifetime, float duration, Shader celFadeShader, Material standardFadeMaterial = null)
    {
        duration = Mathf.Min(duration, lifetime);
        if (duration > 0f)
        {
            StartCoroutine(FadeAtEnd(lifetime, duration, celFadeShader, standardFadeMaterial));
        }
    }

    private IEnumerator FadeAtEnd(float lifetime, float duration, Shader celFadeShader, Material standardFadeMaterial)
    {
        float delay = lifetime - duration;
        float fadeStartsAt = Time.time + delay;
        float endsAt = Time.time + lifetime;
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        PrepareFadeMaterials(celFadeShader, standardFadeMaterial);
        while (Time.time < endsAt)
        {
            float progress = (Time.time - fadeStartsAt) / duration;
            SetOpacity(1f - Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
        }
        SetOpacity(0f);
    }

    // Cada material se copia una vez por objeto, aunque lo usen varias piezas.
    private void PrepareFadeMaterials(Shader celFadeShader, Material standardFadeMaterial)
    {
        var copies = new Dictionary<Material, Material>();
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = part.sharedMaterials;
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
                        name = source.name + " (Fade)",
                        hideFlags = HideFlags.DontSave
                    };

                    if (source.shader.name == "Soteria/Cel Lit" && celFadeShader != null)
                    {
                        copy.shader = celFadeShader;
                    }
                    else if (source.shader.name == "Standard")
                    {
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
            part.sharedMaterials = materials;
        }
    }

    private void SetOpacity(float opacity)
    {
        for (int i = 0; i < fadeMaterials.Count; i++)
        {
            Color color = fadeColors[i];
            color.a *= opacity;
            fadeMaterials[i].SetColor(ColorId, color);
        }
    }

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
