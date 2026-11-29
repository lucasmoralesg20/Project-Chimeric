using UnityEngine;

namespace Soteria.Presentation
{
    // Añade el contorno de tinta a la imagen de una camara. ExecuteAlways permite
    // que el efecto tambien se vea al editar la escena, fuera de Play.
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public sealed class ComicOutline : MonoBehaviour
    {
        [SerializeField] private Shader outlineShader;
        [SerializeField, Range(0.5f, 3f)] private float thickness = 1.25f;
        [SerializeField] private Color inkColor = new Color(.035f, .018f, .09f, .85f);
        private Material material;
        // Permite asignar desde otro codigo el shader que dibujara los contornos.
        public void Configure(Shader shader) { outlineShader = shader; }
        // Al habilitarse, pide a la camara informacion de profundidad y normales
        // (distancia y orientacion de superficies), necesaria para detectar los bordes.
        private void OnEnable() { GetComponent<Camera>().depthTextureMode |= DepthTextureMode.DepthNormals; }
        // Unity entrega la imagen de la camara en source y espera el resultado
        // en destination. Aplica los dos pasos del shader de contorno y libera
        // la imagen temporal al acabar; si el shader no sirve, copia la imagen original.
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (outlineShader == null || !outlineShader.isSupported) { Graphics.Blit(source, destination); return; }
            if (material == null) material = new Material(outlineShader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetFloat("_Thickness", thickness);
            material.SetColor("_InkColor", inkColor);
            RenderTexture ink = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            ink.filterMode = FilterMode.Bilinear;
            // El bloque finally garantiza que se devuelve la textura temporal
            // aunque alguno de los pasos de dibujo produzca un error.
            try
            {
                Graphics.Blit(source, ink, material, 0);
                Graphics.Blit(ink, destination, material, 1);
            }
            finally { RenderTexture.ReleaseTemporary(ink); }
        }
        // Al deshabilitarse, elimina el material creado para este efecto
        // tanto en Play como al editar, para no dejar recursos temporales en memoria.
        private void OnDisable()
        {
            if (material == null) return;
            if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
            material = null;
        }
    }
}
