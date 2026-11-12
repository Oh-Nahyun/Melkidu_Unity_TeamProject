// 스테이지 밤하늘 스카이박스. 위아래 그라데이션, 달(원판·표면 무늬·달무리), 별, 달빛을 받는 구름을 그린다.
// 색과 세기는 StageAtmosphere가 전투(붉은 밤) ↔ 클리어(고요한 밤) 프리셋 사이를 섞어서 매 프레임 넣어 준다.
// 달 방향(_MoonDir)은 달빛 Directional Light 방향과 같다.
Shader "ENV/Night Sky"
{
    Properties
    {
        [Header(Gradient)]
        _ZenithColor ("Zenith Color", Color) = (0.008, 0.016, 0.045, 1)
        _HorizonColor ("Horizon Color", Color) = (0.05, 0.085, 0.16, 1)
        _HorizonHeight ("Horizon Height (0~1)", Range(0.05, 1)) = 0.45
        _GradientPower ("Gradient Power", Range(0.2, 4)) = 0.7
        _GroundDarken ("Below Horizon Darken", Range(0, 1)) = 0.6

        [Header(Moon)]
        _MoonDir ("Moon Direction (world)", Vector) = (0.4, 0.5, 0.75, 0)
        _MoonColor ("Moon Color", Color) = (0.7, 0.86, 1, 1)
        _MoonIntensity ("Moon Intensity", Float) = 1.6
        _MoonSize ("Moon Radius (rad)", Range(0.005, 0.2)) = 0.045
        _HaloStrength ("Halo Strength", Range(0, 2)) = 0.5
        _HaloSize ("Halo Size (rad)", Range(0.05, 1.5)) = 0.4

        [Header(Stars)]
        _StarStrength ("Star Strength", Range(0, 3)) = 1
        _StarDensity ("Star Grid Density", Float) = 140
        _StarAmount ("Star Amount (0~1)", Range(0, 1)) = 0.08

        [Header(Clouds)]
        [NoScaleOffset] _CloudTex ("Cloud Noise (R billows, G detail, B wisps)", 2D) = "gray" {}
        _CloudScale ("Cloud Scale", Float) = 0.18
        _CloudSpeed ("Cloud Drift (uv/s)", Vector) = (0.004, 0.0015, 0, 0)
        _CloudCoverage ("Cloud Threshold (높을수록 구름 적음)", Range(0, 1)) = 0.55
        _CloudSharpness ("Cloud Sharpness", Float) = 3
        _CloudOpacity ("Cloud Opacity", Range(0, 1)) = 0.85
        _CloudDarkColor ("Cloud Dark Color", Color) = (0.025, 0.035, 0.07, 1)
        _CloudLitColor ("Cloud Lit Color (달빛 가장자리)", Color) = (0.7, 0.86, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "NightSky"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudTex);
            SAMPLER(sampler_CloudTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                float _HorizonHeight;
                float _GradientPower;
                float _GroundDarken;
                float4 _MoonDir;
                half4 _MoonColor;
                float _MoonIntensity;
                float _MoonSize;
                float _HaloStrength;
                float _HaloSize;
                float _StarStrength;
                float _StarDensity;
                float _StarAmount;
                float _CloudScale;
                float4 _CloudSpeed;
                float _CloudCoverage;
                float _CloudSharpness;
                float _CloudOpacity;
                half4 _CloudDarkColor;
                half4 _CloudLitColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
            }

            float Hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // 방향을 위경도 격자로 나눠 칸마다 확률적으로 별 하나를 찍는다
            float Stars(float3 d)
            {
                float2 uv = float2(atan2(d.x, d.z), asin(clamp(d.y, -1.0, 1.0))) * _StarDensity;
                float2 cell = floor(uv);
                float2 f = frac(uv) - 0.5;
                float h = Hash21(cell);
                float2 offset = float2(frac(h * 13.7), frac(h * 71.3)) - 0.5;
                float on = step(1.0 - _StarAmount, h);
                float dotShape = saturate(1.0 - length(f - offset * 0.6) * 7.0);
                float twinkle = 0.65 + 0.35 * sin(_Time.y * (1.0 + h * 3.0) + h * 50.0);
                float brightness = frac(h * 97.1);
                return on * dotShape * dotShape * twinkle * (0.3 + 0.7 * brightness * brightness);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float3 m = normalize(_MoonDir.xyz);
                float up = d.y;

                // 하늘 그라데이션 (지평선 아래는 지평선 색을 어둡게)
                float k = pow(saturate(up / _HorizonHeight), _GradientPower);
                float3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, k);
                col = lerp(col, _HorizonColor.rgb * (1.0 - _GroundDarken), saturate(-up * 4.0));

                float cosA = dot(d, m);
                float ang = acos(clamp(cosA, -1.0, 1.0));

                // 달무리: 넓은 빛 + 좁은 빛
                float halo = exp(-pow(ang / _HaloSize, 2.0)) * 0.35 + exp(-pow(ang / (_HaloSize * 0.3), 2.0)) * 0.65;
                col += _MoonColor.rgb * _HaloStrength * halo;

                // 별: 달 주변과 지평선 근처에서는 줄인다
                float starMask = saturate((ang - _MoonSize * 3.0) / 0.35) * saturate(up * 3.0);
                col += Stars(d) * _StarStrength * starMask;

                // 달 원판과 표면 무늬
                float disc = 1.0 - smoothstep(_MoonSize * 0.96, _MoonSize, ang);
                float3 tangent = normalize(cross(m, float3(0.0, 1.0, 0.0)) + float3(1e-4, 0.0, 0.0));
                float3 bitangent = cross(tangent, m);
                float3 onPlane = d - m * cosA;
                float2 mp = float2(dot(onPlane, tangent), dot(onPlane, bitangent)) / max(_MoonSize, 1e-4);
                float maria = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, mp * 0.22 + 0.5).g;
                float limb = sqrt(saturate(1.0 - dot(mp, mp)));
                float shade = lerp(0.84, 1.0, maria) * (0.78 + 0.22 * limb);
                col = lerp(col, _MoonColor.rgb * _MoonIntensity * shade, disc);

                // 구름: 하늘 평면에 투영한 노이즈. 달 쪽 가장자리가 달빛을 받는다
                float2 cuv = d.xz / (max(up, 0.0) + 0.12) * _CloudScale + _Time.y * _CloudSpeed.xy;
                half4 n1 = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, cuv);
                half4 n2 = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, cuv * 2.7 + 0.37);
                float n = n1.r * 0.75 + n2.g * 0.25;
                float cloud = saturate((n - _CloudCoverage) * _CloudSharpness);
                cloud *= smoothstep(-0.02, 0.12, up) * (1.0 - 0.5 * smoothstep(0.55, 0.95, up));
                float thin = saturate(1.0 - (n - _CloudCoverage) * _CloudSharpness * 0.8);
                float moonSide = exp(-pow(ang / 0.55, 2.0));
                float3 cloudCol = _CloudDarkColor.rgb + _CloudLitColor.rgb * moonSide * (0.25 + 0.75 * thin) * 0.6;
                col = lerp(col, cloudCol, cloud * _CloudOpacity);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
