using UnityEngine;

namespace Soteria.Presentation
{
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public sealed class ComicOutline : MonoBehaviour
    {
        [SerializeField] private Shader outlineShader;
        [SerializeField, Range(0.5f, 3f)] private float thickness = 1.25f;
        [SerializeField] private Color inkColor = new Color(.035f, .018f, .09f, .85f);
        private Material material;
        public void Configure(Shader shader) { outlineShader = shader; }
        private void OnEnable() { GetComponent<Camera>().depthTextureMode |= DepthTextureMode.DepthNormals; }
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (outlineShader == null || !outlineShader.isSupported) { Graphics.Blit(source, destination); return; }
            if (material == null) material = new Material(outlineShader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat("_Thickness", thickness);
            material.SetColor("_InkColor", inkColor);
            RenderTexture ink = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            ink.filterMode = FilterMode.Bilinear;
            try
            {
                Graphics.Blit(source, ink, material, 0);
                Graphics.Blit(ink, destination, material, 1);
            }
            finally { RenderTexture.ReleaseTemporary(ink); }
        }
        private void OnDisable()
        {
            if (material == null) return;
            if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
            material = null;
        }
    }
}
