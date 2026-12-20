Shader "Runity/Вода"
{
    Properties
    {
        _Color ("Цвет воды", Color) = (0.06, 0.38, 0.48, 0.65)
        _ShallowColor ("Цвет бликов", Color) = (0.28, 0.72, 0.74, 1)
        _Smoothness ("Гладкость", Range(0, 1)) = 0.85
        _Detail ("Мелкая рябь", Range(0, 1)) = 0.3
        _Flow ("Течение XZ", Vector) = (0, 0, 0, 0)
        [HideInInspector] _WaveDirection ("Направление волн XZ", Vector) = (1, 0, 0, 0)
        [HideInInspector] _WaveStrength ("Размах волн", Float) = 1
        [HideInInspector] _WaveSpeed ("Скорость волн", Float) = 1
        [HideInInspector] _BoatCount ("Число лодок", Float) = 0
        [HideInInspector] _PreviewTime ("Время предпросмотра", Float) = -1
        [HideInInspector] _SurfaceTime ("Время поверхности", Float) = -1
        [HideInInspector] _SurfaceY ("Уровень воды", Float) = 0
        [HideInInspector] _GpuWaves ("Деформация поверхности", Float) = 0
        [HideInInspector] _WaveCount ("Число волн", Float) = 0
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
            #pragma target 3.5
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
                float4 _WaveDirection;
                float _WaveStrength;
                float _WaveSpeed;
                float _BoatCount;
                float _PreviewTime;
                float _SurfaceTime;
                float _SurfaceY;
                float _GpuWaves;
                float _WaveCount;
            CBUFFER_END
            float4x4 _BoatMatrices[8];
            float4 _BoatBounds[8];
            float4 _BoatMaskTypes[8];
            float4 _WaveData[7];
            float4 _WaveMotion[7];
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            float SurfaceTime()
            {
                return _SurfaceTime >= 0 ? _SurfaceTime : (_PreviewTime >= 0 ? _PreviewTime : _Time.y);
            }

            float WavePhase(int i, float2 p, float time)
            {
                float4 w = _WaveData[i];
                return dot(w.xy, p) * w.z - time * _WaveMotion[i].x + _WaveMotion[i].y;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_GpuWaves > 0.5)
                {
                    float time = SurfaceTime();
                    float2 p = output.positionWS.xz - _Flow.xy * time;
                    float dist = distance(output.positionWS.xz, _WorldSpaceCameraPos.xz);
                    float height = 0;
                    [unroll] for (int i = 0; i < 7; i++)
                    {
                        if (i >= (int)_WaveCount) break;
                        float4 w = _WaveData[i];
                        // На дальних участках крупные ячейки сетки используют плавное затухание.
                        float fade = 1 - smoothstep(18, 50, dist * w.z);
                        height += w.w * cos(WavePhase(i, p, time)) * fade;
                    }
                    output.positionWS.y = _SurfaceY + height;
                }
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = _GpuWaves > 0.5 ? half3(0, 1, 0) : TransformObjectToWorldNormal(input.normalOS);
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

            // Значение шума и его производные по двум координатам.
            float3 NoiseGradient(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                float2 du = 6 * f * (1 - f);
                float a = HashWater(cell);
                float b = HashWater(cell + float2(1, 0));
                float c = HashWater(cell + float2(0, 1));
                float d = HashWater(cell + 1);
                float value = lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
                return float3(value, lerp(b - a, d - c, u.y) * du.x,
                    (lerp(c, d, u.x) - lerp(a, b, u.x)) * du.y);
            }

            float FilterNoise(float2 p)
            {
                float2 footprint = fwidth(p);
                return 1 - smoothstep(0.35, 1.3, max(footprint.x, footprint.y));
            }

            // Сечение стандартного корпуса в локальных координатах лодки.
            float3 BoatSection(float z)
            {
                if (z < -1.4) return lerp(float3(0.75, 0.45, -0.48), float3(1.05, 0.45, -0.55), saturate((z + 2.4) / 1.0));
                if (z < 0.9) return lerp(float3(1.05, 0.45, -0.55), float3(1.00, 0.45, -0.55), saturate((z + 1.4) / 2.3));
                if (z < 2.0) return lerp(float3(1.00, 0.45, -0.55), float3(0.52, 0.52, -0.38), saturate((z - 0.9) / 1.1));
                return lerp(float3(0.52, 0.52, -0.38), float3(0.05, 0.58, -0.15), saturate((z - 2.0) / 0.55));
            }

            void ClipBoats(float3 positionWS)
            {
                [loop] for (int i = 0; i < min((int)_BoatCount, 8); i++)
                {
                    float2 delta = positionWS.xz - _BoatBounds[i].xz;
                    if (dot(delta, delta) > _BoatBounds[i].w) continue;
                    float3 p = mul(_BoatMatrices[i], float4(positionWS, 1)).xyz;
                    if (_BoatMaskTypes[i].x > 0.5)
                    {
                        if (all(abs(p) < 0.5)) clip(-1);
                        continue;
                    }
                    if (p.z < -2.4 || p.z > 2.55) continue;
                    float3 section = BoatSection(p.z);
                    if (p.y < section.z || p.y > section.y) continue;
                    float width = p.y < -0.10 ? 0.8 * saturate((p.y - section.z) / max(0.001, -0.10 - section.z))
                        : 0.8 + 0.2 * saturate((p.y + 0.10) / (section.y + 0.10));
                    if (abs(p.x) < section.x * width) clip(-1);
                }
            }

            half4 frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                ClipBoats(input.positionWS);
                float time = SurfaceTime();
                float2 direction = _WaveDirection.xy;
                direction = dot(direction, direction) > 0.0001 ? normalize(direction) : float2(1, 0);
                float2 across = float2(-direction.y, direction.x);
                float2 world = input.positionWS.xz - _Flow.xy * time;
                float2 p = float2(dot(world, direction), dot(world, across));
                float2 slope = 0;
                [unroll] for (int i = 0; i < 7; i++)
                {
                    if (i >= (int)_WaveCount) break;
                    float4 w = _WaveData[i];
                    float phase = WavePhase(i, world, time);
                    float filtered = 1 - smoothstep(0.35, 1.3, fwidth(phase));
                    slope -= w.xy * (w.w * w.z * sin(phase) * filtered);
                }

                // Независимые масштабы шума дают нерегулярную рябь. Фильтр
                // подавляет детали меньше пикселя при взгляде вдаль.
                float3 broad = NoiseGradient(p * 0.043 + float2(0.013, -0.009) * time);
                float2 warped = p + (broad.x - 0.5) * 2.4;
                float2 q1 = warped * float2(0.52, 0.87) + float2(0.09, -0.07) * time;
                float2 q2 = float2(0.8 * warped.x - 0.6 * warped.y,
                    0.6 * warped.x + 0.8 * warped.y) * 1.71 + float2(-0.15, 0.11) * time;
                float2 q3 = warped.yx * 3.87 + float2(0.18, 0.13) * time;
                float3 n1 = NoiseGradient(q1), n2 = NoiseGradient(q2), n3 = NoiseGradient(q3);
                float2 g1 = n1.yz * float2(0.52, 0.87) * FilterNoise(q1);
                float2 g2 = float2(0.8 * n2.y + 0.6 * n2.z, -0.6 * n2.y + 0.8 * n2.z)
                    * 1.71 * FilterNoise(q2);
                float2 g3 = n3.zy * 3.87 * FilterNoise(q3);
                float2 detailSlope = (g1 * 0.23 + g2 * 0.065 + g3 * 0.021) * _Detail * _WaveStrength;
                slope += direction * detailSlope.x + across * detailSlope.y;
                half3 normal = normalize(input.normalWS + half3(-slope.x, 0, -slope.y) * saturate(input.normalWS.y));
                normal *= IS_FRONT_VFACE(face, 1.0, -1.0);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = 0.02 + 0.98 * pow(1 - saturate(dot(normal, view)), 5);
                Light light = GetMainLight();
                half3 halfway = SafeNormalize(light.direction + view);
                half specular = pow(saturate(dot(normal, halfway)), lerp(12, 180, _Smoothness));
                half3 color = lerp(_Color.rgb, _ShallowColor.rgb, fresnel * 0.75);
                float broadFilter = FilterNoise(p * 0.043);
                color *= 1 + (broad.x - 0.5) * 0.12 * broadFilter;
                color += light.color * specular * (0.2 + _Smoothness * 0.8);
                half3 reflection = GlossyEnvironmentReflection(reflect(-view, normal), input.positionWS, 1 - _Smoothness, 1);
                color = lerp(color, reflection, fresnel * 0.65);
                color = MixFog(color, input.fog);
                return half4(color, saturate(_Color.a + fresnel * 0.25));
            }
            ENDHLSL
        }
    }
}
