Shader "Soteria/UI/Entity Interference"
{
    Properties
    {
        [PerRendererData] _MainTex ("Entity", 2D) = "white" {}
        _TearDirection ("Tear Direction", Float) = 0
        _SignalWarp ("Signal Scale and Offset", Vector) = (1,1,0,0)
        _Breach ("Screen Coverage", Range(0,1)) = 1
        _ScreenAspect ("Screen Aspect", Float) = 1.77778
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            float _TearDirection;
            float4 _SignalWarp;
            float _Breach;
            float _ScreenAspect;

            float Band(float y, float start, float end)
            {
                return step(start, y) - step(end, y);
            }

            float SignalMask(fixed3 sample)
            {
                return smoothstep(0.09, 0.48, max(sample.r, max(sample.g, sample.b)));
            }

            Varyings vert(appdata_full input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                output.color = input.color;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float y = input.uv.y;
                float cut = frac(abs(_TearDirection) * 0.37) * 0.12 - 0.06;
                float upperTear = Band(y, 0.60 + cut, 0.72 + cut);
                float middleTear = Band(y, 0.43 - cut, 0.53 - cut);
                float lowerTear = Band(y, 0.24 + cut, 0.33 + cut);
                float offset = _TearDirection * (0.19 * upperTear - 0.23 * middleTear + 0.16 * lowerTear);

                // El arte conserva su proporción base antes de cada deformación.
                float2 warp = _SignalWarp.xy;
                warp.x *= 1.77778 / _ScreenAspect;
                float2 shifted = (input.uv - 0.5 - _SignalWarp.zw + float2(offset, 0)) / warp + 0.5;
                float2 inside = step(0, shifted) * step(shifted, 1);
                fixed3 ink = tex2D(_MainTex, saturate(shifted)).rgb * inside.x * inside.y;
                float core = SignalMask(ink);
                float separation = (0.034 + 0.31 * abs(offset)) * sign(_TearDirection);
                float2 echoUV = shifted - float2(separation, 0.016 * _TearDirection);
                float2 echoInside = step(0, echoUV) * step(echoUV, 1);
                float echo = SignalMask(tex2D(_MainTex, saturate(echoUV)).rgb) * echoInside.x * echoInside.y;
                echo *= 1 - core;

                float scan = 0.76 + 0.24 * cos(y * 110 * UNITY_TWO_PI);
                float fragment = step(0.65, frac(input.uv.x * 8 + y * 3 + _TearDirection));
                float debris = fragment * (Band(y, 0.56 + cut, 0.568 + cut) + Band(y, 0.15 - cut, 0.163 - cut));
                fixed3 magenta = fixed3(0.92, 0.028, 0.38);
                fixed3 gold = fixed3(0.88, 0.65, 0.045);
                fixed3 tint = lerp(ink * fixed3(0.96, 0.86, 0.95), magenta, 0.55 * middleTear);

                // Las franjas oscurecen la escena mientras la imagen se desplaza por encima.
                float darkLevel = _Breach * (0.52 + 0.30 * max(upperTear, max(middleTear, lowerTear)));
                fixed3 background = lerp(fixed3(0.025, 0.013, 0.035), magenta * 0.14, lowerTear);
                float3 signal = tint * core + magenta * echo * 0.82 + gold * debris * 0.48;
                float signalAlpha = saturate(core + echo * 0.82 + debris * 0.48) * scan;
                float coverage = signalAlpha + darkLevel * (1 - signalAlpha);
                float3 color = (signal * scan + background * darkLevel * (1 - signalAlpha)) / max(coverage, 0.001);
                return fixed4(saturate(color), coverage * input.color.a);
            }
            ENDCG
        }
    }
}
