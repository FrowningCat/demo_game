Shader "MiniatureStudio/SurfaceStamp"
{
    Properties
    {
        [HideInInspector] _MainTex ("Stroke base", 2D) = "white" {}
        [HideInInspector] _Coverage ("Coverage", 2D) = "black" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One One
            BlendOp Max
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Centre, _HitNormal;
            float _Radius, _Softness, _Opacity;
            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; };
            struct Varyings { float4 clip : SV_POSITION; float3 surface : TEXCOORD0; float3 normal : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.clip = float4(v.uv * 2 - 1, 0.5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                o.clip.y = -o.clip.y;
                #endif
                o.surface = v.position.xyz;
                o.normal = v.normal;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float d = distance(i.surface, _Centre.xyz) / _Radius;
                clip(1 - d);
                // A large brush near a thin rim must not stain the back of the shield.
                clip(dot(i.normal, _HitNormal.xyz) + 0.001);
                float edge = max(_Softness, 0.002);
                return _Opacity * (1 - smoothstep(1 - edge, 1, d));
            }
            ENDHLSL
        }

        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Composite
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Coverage;
            float4 _Pigment;
            float4 Composite(v2f_img i) : SV_Target
            {
                float3 base = tex2D(_MainTex, i.uv).rgb;
                return float4(lerp(base, _Pigment.rgb, tex2D(_Coverage, i.uv).r), 1);
            }
            ENDHLSL
        }
    }
}
