Shader "Soteria/Comic Outline"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _CameraDepthNormalsTexture;
            float4 _MainTex_TexelSize;
            float4 _InkColor;
            float _Thickness;
            float edge(float2 uv, float2 delta)
            {
                float da, db; float3 na, nb;
                DecodeDepthNormal(tex2D(_CameraDepthNormalsTexture,uv),da,na);
                DecodeDepthNormal(tex2D(_CameraDepthNormalsTexture,uv+delta),db,nb);
                // DepthNormals packs depth into 16 bits. A 5 km waterfront far
                // plane needs a quantization floor to avoid drawing stripes on roads.
                float depth = abs(da-db);
                float low = max(3.0/65535.0,min(da,db)*0.018);
                float high = max(6.0/65535.0,min(da,db)*0.045);
                float normal = 1-dot(na,nb);
                return max(smoothstep(low,high,depth),smoothstep(0.18,0.4,normal));
            }
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1-uv.y;
                #endif
                float2 d = abs(_MainTex_TexelSize.xy)*_Thickness;
                float e = max(max(edge(uv,float2(d.x,0)),edge(uv,float2(-d.x,0))),max(edge(uv,float2(0,d.y)),edge(uv,float2(0,-d.y))));
                fixed4 c = tex2D(_MainTex,i.uv);
                c.rgb = lerp(c.rgb,_InkColor.rgb,e*_InkColor.a);
                return c;
            }
            ENDCG
        }
        // Edge-aware antialiasing includes the ink pass, without blurring flat color bands.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment aa
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 aa(v2f_img i) : SV_Target
            {
                float2 t = abs(_MainTex_TexelSize.xy);
                float3 luma = float3(0.299,0.587,0.114);
                float3 c = tex2D(_MainTex,i.uv).rgb;
                float nw = dot(tex2D(_MainTex,i.uv+float2(-1,-1)*t).rgb,luma);
                float ne = dot(tex2D(_MainTex,i.uv+float2(1,-1)*t).rgb,luma);
                float sw = dot(tex2D(_MainTex,i.uv+float2(-1,1)*t).rgb,luma);
                float se = dot(tex2D(_MainTex,i.uv+float2(1,1)*t).rgb,luma);
                float mid = dot(c,luma);
                float lo = min(mid,min(min(nw,ne),min(sw,se)));
                float hi = max(mid,max(max(nw,ne),max(sw,se)));
                if (hi-lo < max(0.0312,hi*0.125)) return float4(c,1);
                float2 dir = float2(-(nw+ne-sw-se),nw+sw-ne-se);
                float reduce = max((nw+ne+sw+se)*0.03125,0.0078125);
                dir = clamp(dir/(min(abs(dir.x),abs(dir.y))+reduce),-8,8)*t;
                float3 a = 0.5*(tex2D(_MainTex,i.uv-dir/6).rgb+tex2D(_MainTex,i.uv+dir/6).rgb);
                float3 b = a*0.5+0.25*(tex2D(_MainTex,i.uv-dir*0.5).rgb+tex2D(_MainTex,i.uv+dir*0.5).rgb);
                float lum = dot(b,luma);
                return float4(lum < lo || lum > hi ? a : b,1);
            }
            ENDCG
        }
    }
}
