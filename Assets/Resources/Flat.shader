// Flat, minimalist face shading (matches the browser build and the art references).
// Each face gets its own hue: tops go warm cream, the lit side keeps the base colour,
// the shade side cools toward blue-violet. Buildings (_Haze > 0) wash toward the haze colour
// near the ground. No specular, no shadows, linear fog into the horizon colour.
Shader "RHR/Flat"
{
    Properties { _Color ("Color", Color) = (1,1,1,1) _MainTex ("Texture", 2D) = "white" {} _Haze ("Ground haze", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color; sampler2D _MainTex; float4 _MainTex_ST; float _Haze;
            float4 _RHRLightXZ; // horizontal direction toward the key light, world space (set by Game.cs)
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float wy : TEXCOORD2; UNITY_FOG_COORDS(3) };
            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.n = UnityObjectToWorldNormal(v.normal); o.wy = mul(unity_ObjectToWorld, v.vertex).y;
                UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.n); float3 b = (tex2D(_MainTex, i.uv) * _Color).rgb;
                float2 L = length(_RHRLightXZ.xy) > 0.001 ? normalize(_RHRLightXZ.xy) : float2(-0.848, 0.53);
                float hl = length(n.xz); float s = hl > 0.001 ? dot(n.xz / hl, L) * 0.5 + 0.5 : 0.5;
                float3 lit = b * float3(1.03, 1.0, 0.96);
                float3 shade = lerp(b * float3(0.72, 0.75, 0.93), float3(0.40, 0.42, 0.80), 0.2);
                float3 c = lerp(shade, lit, smoothstep(0.2, 0.8, s));
                c = lerp(c, lerp(b * 1.1, float3(1.0, 0.95, 0.86), 0.34), smoothstep(0.45, 0.85, n.y));
                c = lerp(c, shade, smoothstep(-0.3, -0.8, n.y));
                c = lerp(c, float3(0.99, 0.94, 0.93), _Haze * (1 - smoothstep(0, 24, i.wy)));
                fixed4 col = fixed4(min(c, 1), 1);
                UNITY_APPLY_FOG(unity_FogColor, col); return col;
            }
            ENDCG
        }
    }
}
