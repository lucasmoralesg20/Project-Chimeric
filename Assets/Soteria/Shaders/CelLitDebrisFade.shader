Shader "Soteria/Cel Lit Debris Fade"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0,1)) = 0.35
        _EmissionColor ("Emission", Color) = (0,0,0,1)
        _ShadowColor ("Violet Shadows", Color) = (0.25,0.18,0.48,1)
        _RimColor ("Cyan Rim", Color) = (0.04,0.8,1,1)
        _RimStrength ("Rim Strength", Range(0,1)) = 0.18
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        LOD 200
        ZWrite Off
        CGPROGRAM
        #pragma surface surf Cel alpha:fade fullforwardshadows
        #pragma target 3.0
        #include "UnityPBSLighting.cginc"
        sampler2D _MainTex, _BumpMap;
        fixed4 _Color, _EmissionColor, _ShadowColor, _RimColor;
        half _BumpScale, _RimStrength;
        struct Input { float2 uv_MainTex; float2 uv_BumpMap; float3 viewDir; };
        half4 LightingCel(SurfaceOutput s, half3 lightDir, half atten)
        {
            half n = saturate(dot(s.Normal, lightDir));
            half band = 0.18 + 0.43 * smoothstep(0.29,0.32,n) + 0.39 * smoothstep(0.69,0.72,n);
            half lit = band * atten;
            half3 tint = lerp(_ShadowColor.rgb, half3(1.12,1.02,0.87), lit);
            #ifdef UNITY_PASS_FORWARDADD
                return half4(s.Albedo * _LightColor0.rgb * lit * smoothstep(0.02,0.12,n) * 0.22, s.Alpha);
            #else
                return half4(s.Albedo * tint * (0.65 + _LightColor0.rgb * 0.55), s.Alpha);
            #endif
        }
        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            half rim = smoothstep(0.58,0.82,1-saturate(dot(normalize(IN.viewDir),o.Normal)));
            o.Emission = _EmissionColor.rgb + _RimColor.rgb * rim * _RimStrength;
            o.Alpha = _Color.a;
        }
        ENDCG
    }
    Fallback Off
}
