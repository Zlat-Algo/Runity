Shader "Runity/Вода"
{
    Properties
    {
        _Color ("Цвет воды", Color) = (0.06, 0.38, 0.48, 0.65)
        _ShallowColor ("Цвет бликов", Color) = (0.28, 0.72, 0.74, 1)
        _Smoothness ("Гладкость", Range(0, 1)) = 0.85
        _Detail ("Мелкая рябь", Range(0, 1)) = 0.3
        _Flow ("Течение XZ", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ShallowColor;
                half _Smoothness;
                half _Detail;
                float4 _Flow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            float HashWater(float2 cell)
            {
                float3 h = frac(float3(cell.xyx) * 0.1031);
                h += dot(h, h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }

            float NoiseWater(float2 position)
            {
                float2 cell = floor(position);
                float2 f = frac(position);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(HashWater(cell), HashWater(cell + float2(1, 0)), f.x),
                            lerp(HashWater(cell + float2(0, 1)), HashWater(cell + 1), f.x), f.y);
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float2 p = input.positionWS.xz - _Flow.xy * _Time.y;
                float t = _Time.y;
                float broad = NoiseWater(p * 0.19 + float2(0.08, -0.05) * t);
                float middle = NoiseWater(p.yx * 0.63 + float2(-0.16, 0.09) * t);
                float fine = NoiseWater(p * 1.91 + float2(0.22, 0.14) * t);
                p += float2(broad - 0.5, middle - 0.5) * (0.3 + _Detail * 0.7);
                float a = dot(p, float2(2.7, 1.4)) + t * 0.8;
                float b = dot(p, float2(-1.6, 4.1)) - t * 1.1 + sin(a * 0.37);
                float c = dot(p, float2(5.3, -3.2)) + t * 1.5;
                float2 ripple = float2(2.7, 1.4) * cos(a) * 0.10
                              + float2(-1.6, 4.1) * cos(b) * 0.045
                              + float2(5.3, -3.2) * cos(c) * 0.025;
                half3 normal = normalize(input.normalWS + half3(-ripple.x, 0, -ripple.y) * _Detail);
                normal *= IS_FRONT_VFACE(face, 1.0, -1.0);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = pow(1 - saturate(dot(normal, view)), 4);
                Light light = GetMainLight();
                half3 halfway = SafeNormalize(light.direction + view);
                half specular = pow(saturate(dot(normal, halfway)), lerp(12, 180, _Smoothness));
                half3 color = lerp(_Color.rgb, _ShallowColor.rgb, fresnel * 0.75);
                // Мягкие полосы ряби остаются видимыми и без прямого блика от солнца.
                float phase = a + 0.85 * sin(b * 0.43) + 0.35 * sin(c * 0.27);
                half rippleValue = 0.65 * sin(phase) + 0.25 * sin(b) + 0.10 * sin(c);
                half crests = pow(saturate(0.5 + 0.5 * sin(phase)), 8)
                            * (0.65 + 0.35 * sin(b * 0.72));
                color *= 1 + (rippleValue * 0.28 + (fine - 0.5) * 0.12) * _Detail;
                color = lerp(color, _ShallowColor.rgb, crests * _Detail * 0.55);
                color += light.color * specular * (0.2 + _Smoothness * 0.8);
                color = MixFog(color, input.fog);
                return half4(color, saturate(_Color.a + fresnel * 0.25));
            }
            ENDHLSL
        }
    }
}
