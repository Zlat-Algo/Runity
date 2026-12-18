Shader "Runity/Корпус лодки"
{
    Properties
    {
        _BaseColor ("Цвет корпуса", Color) = (0.48, 0.23, 0.09, 1)
        _StripeColor ("Цвет полосы", Color) = (0.91, 0.76, 0.49, 1)
        _Smoothness ("Гладкость", Range(0,1)) = 0.38
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _StripeColor;
            half _Smoothness;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half3 normalOS : TEXCOORD3;
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half top = saturate(abs(normalize(input.normalOS).y));
                half stripe = smoothstep(0.18, 0.20, input.positionOS.y)
                            * (1 - smoothstep(0.26, 0.28, input.positionOS.y))
                            * (1 - smoothstep(0.35, 0.8, top));
                half3 color = lerp(_BaseColor.rgb, _StripeColor.rgb, stripe);
                float board = lerp(input.positionOS.y * 4, input.positionOS.x * 3.2, top);
                float edge = min(frac(board), 1 - frac(board));
                float width = max(fwidth(board), 0.001);
                float seam = (1 - smoothstep(0.012, 0.012 + width, edge)) * saturate(1 - width * 2);
                float grain = sin(input.positionOS.z * 28 + sin(input.positionOS.x * 13 + input.positionOS.z * 3) * 2);
                color *= 1 - seam * 0.22 + grain * 0.025;
                half diffuse = saturate(dot(normal, light.direction)) * light.shadowAttenuation;
                half specular = pow(saturate(dot(normal, SafeNormalize(light.direction + view))), lerp(8, 96, _Smoothness));
                return half4(color * (SampleSH(normal) + light.color * diffuse) + light.color * specular * 0.2, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct ShadowInput { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vertShadow(ShadowInput input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection)));
            }
            half4 fragShadow() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            float4 vertDepth(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 fragDepth() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
