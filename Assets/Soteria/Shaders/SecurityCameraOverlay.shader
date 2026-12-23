Shader "Soteria/UI/Security Camera Overlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Interpolators vert(appdata_base input)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                return output;
            }

            fixed4 frag(Interpolators input) : SV_Target
            {
                float2 edge = abs(input.uv * 2 - 1);
                float vignette = smoothstep(0.55, 1.4, length(edge)) * 0.26;
                float bottom = (1 - smoothstep(0, 0.22, input.uv.y)) * 0.46;
                float top = smoothstep(0.86, 1, input.uv.y) * 0.44;
                float scanline = (0.5 + 0.5 * cos(input.uv.y * 320 * UNITY_TWO_PI)) * 0.045;
                return fixed4(0.016, 0.027, 0.036, saturate(vignette + bottom + top + scanline));
            }
            ENDCG
        }
    }
}
