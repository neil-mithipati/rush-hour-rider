// Soft three-stop gradient sky (top blue, peach band, pale horizon).
Shader "RHR/SkyGradient"
{
    Properties { _Top ("Top", Color) = (0.73,0.89,0.93,1) _Mid ("Mid", Color) = (0.96,0.86,0.89,1) _Bottom ("Horizon", Color) = (0.99,0.95,0.90,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Top, _Mid, _Bottom;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float y = normalize(i.dir).y;
                fixed4 c = y > 0.18 ? lerp(_Mid, _Top, saturate((y - 0.18) / 0.5)) : lerp(_Bottom, _Mid, saturate(y / 0.18));
                return c;
            }
            ENDCG
        }
    }
}
