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
            Blend One OneMinusSrcAlpha
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Centre, _HitNormal, _WidthAxis;
            float _Flat;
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
                float3 offset = (i.surface - _Centre.xyz) / _Radius;
                float d = length(offset);
                if (_Flat > 0.5)
                {
                    float narrow = dot(offset, cross(_HitNormal.xyz, _WidthAxis.xyz));
                    float wide = dot(offset, _WidthAxis.xyz);
                    d = max(d, length(float2(wide, narrow / 0.32)));
                }
                clip(1 - d);
                // A large brush near a thin rim must not stain the back of the shield.
                clip(dot(i.normal, _HitNormal.xyz) + 0.001);
                float edge = max(_Softness, 0.002);
                float coat = _Opacity * (1 - smoothstep(1 - edge, 1, d));
                return float4(coat, 0, 0, coat);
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
            // Store hue on an artist's red-yellow-blue wheel, chroma as radius,
            // and brightness separately. Opposing pigments partially neutralise.
            float3 PigmentCoordinates(float3 rgb)
            {
                float peak = max(rgb.r, max(rgb.g, rgb.b));
                float chroma = peak - min(rgb.r, min(rgb.g, rgb.b));
                if (chroma < 1e-5) return float3(0, 0, peak);
                float sector;
                if (peak == rgb.r) sector = (rgb.g - rgb.b) / chroma;
                else if (peak == rgb.g) sector = 2 + (rgb.b - rgb.r) / chroma;
                else sector = 4 + (rgb.r - rgb.g) / chroma;
                if (sector < 0) sector += 6;
                float artist = sector < 1 ? 2 * sector : sector < 2 ? sector + 1
                    : sector < 4 ? 2 + 0.5 * sector : sector;
                float sn, cs;
                sincos(artist * UNITY_PI / 3, sn, cs);
                return float3(cs * chroma, sn * chroma, peak);
            }

            float3 PigmentRGB(float3 pigment)
            {
                float chroma = length(pigment.xy);
                if (chroma < 1e-5) return pigment.zzz;
                float artist = atan2(pigment.y, pigment.x) * (3 / UNITY_PI);
                if (artist < 0) artist += 6;
                float sector = artist < 2 ? 0.5 * artist : artist < 3 ? artist - 1
                    : artist < 4 ? 2 * artist - 4 : artist;
                float3 ramp = saturate(abs(frac(sector / 6 + float3(0, 2.0/3, 1.0/3)) * 6 - 3) - 1);
                return saturate(pigment.z - chroma * (1 - ramp));
            }

            float4 Composite(v2f_img i) : SV_Target
            {
                float3 under = tex2D(_MainTex, i.uv).rgb;
                float amount = saturate(tex2D(_Coverage, i.uv).r);
                if (amount <= 0) return float4(under, 1);
                if (amount >= 1) return float4(_Pigment.rgb, 1);
                float3 brush = _Pigment.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                under = LinearToGammaSpace(under);
                brush = LinearToGammaSpace(brush);
                #endif
                float3 mixed = PigmentRGB(lerp(PigmentCoordinates(under), PigmentCoordinates(brush), amount));
                #ifndef UNITY_COLORSPACE_GAMMA
                mixed = GammaToLinearSpace(mixed);
                #endif
                return float4(mixed, 1);
            }
            ENDHLSL
        }
    }
}
