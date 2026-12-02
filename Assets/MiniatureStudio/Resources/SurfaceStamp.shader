Shader "MiniatureStudio/SurfaceStamp"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Centre, _Pigment;
            float _Radius;
            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; float3 surface : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.clip = float4(v.uv * 2 - 1, 0.5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                o.clip.y = -o.clip.y;
                #endif
                o.surface = v.position.xyz;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float d = distance(i.surface, _Centre.xyz) / _Radius;
                clip(1 - d);
                return float4(_Pigment.rgb, _Pigment.a * (1 - smoothstep(0.82, 1, d)));
            }
            ENDHLSL
        }
    }
}
