// 스테이지 밤하늘 스카이박스. 위아래 그라데이션, 달(원판·표면 무늬·달무리), 별, 달빛을 받는 구름을 그린다.
// 색과 세기는 StageAtmosphere가 전투(붉은 밤) ↔ 클리어(고요한 밤) 프리셋 사이를 섞어서 매 프레임 넣어 준다.
// 달 방향(_MoonDir)은 하늘에 보이는 달의 방향이다.
// 핏빛 번짐(_BloodSpread): 달을 중심으로 반경 안쪽만 핏빛 밤(_Blood* 값)으로 그린다. 0 = 없음, 1 = 하늘 전체.
// 보스 등장 때 달이 먼저 물들고, 그 핏빛이 하늘 전체로 번져 나가는 데 쓴다.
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
        _CloudHorizonLit ("Cloud Horizon Light (지평선 쪽 구름이 빛을 받는 정도)", Range(0, 2)) = 0.15

        [Header(Blood Spread)]
        _BloodSpread ("Spread (0 = 없음, 1 = 하늘 전체)", Range(0, 1)) = 0
        _BloodSoftness ("Front Softness (rad)", Range(0.02, 1)) = 0.35
        _BloodNoise ("Front Noise (rad)", Range(0, 0.5)) = 0.14
        _BloodEdgeColor ("Front Glow Color", Color) = (0.55, 0.08, 0.04, 1)
        _BloodEdgeStrength ("Front Glow Strength", Range(0, 2)) = 0.35
        [HideInInspector] _BloodZenithColor ("Blood Zenith", Color) = (0.035, 0.025, 0.075, 1)
        [HideInInspector] _BloodHorizonColor ("Blood Horizon", Color) = (0.5, 0.12, 0.08, 1)
        [HideInInspector] _BloodMoonColor ("Blood Moon", Color) = (1, 0.64, 0.32, 1)
        [HideInInspector] _BloodMoonIntensity ("Blood Moon Intensity", Float) = 2.4
        [HideInInspector] _BloodHaloStrength ("Blood Halo", Float) = 0.45
        [HideInInspector] _BloodStarStrength ("Blood Stars", Float) = 0.25
        [HideInInspector] _BloodCloudCoverage ("Blood Cloud Coverage", Float) = 0.44
        [HideInInspector] _BloodCloudDarkColor ("Blood Cloud Dark", Color) = (0.09, 0.04, 0.09, 1)
        [HideInInspector] _BloodCloudLitColor ("Blood Cloud Lit", Color) = (1, 0.36, 0.12, 1)
        [HideInInspector] _BloodCloudHorizonLit ("Blood Cloud Horizon Light", Float) = 0.9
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
                float _CloudHorizonLit;
                float _BloodSpread;
                float _BloodSoftness;
                float _BloodNoise;
                half4 _BloodEdgeColor;
                float _BloodEdgeStrength;
                half4 _BloodZenithColor;
                half4 _BloodHorizonColor;
                half4 _BloodMoonColor;
                float _BloodMoonIntensity;
                float _BloodHaloStrength;
                float _BloodStarStrength;
                float _BloodCloudCoverage;
                half4 _BloodCloudDarkColor;
                half4 _BloodCloudLitColor;
                float _BloodCloudHorizonLit;
            CBUFFER_END

            // 반경이 이만큼 커지면 하늘 전체(달 반대편까지)가 덮인다
            static const float BloodFullRadius = 3.8;
            // 반경이 작을 때(달만 물들 때)의 경계 폭. 반경이 커질수록 _BloodSoftness까지 넓어진다
            static const float BloodMinSoftness = 0.03;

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

            // 달 둘레 평면 좌표로 노이즈를 읽어 번지는 경계를 불규칙하게 만든다(구 전체에서 이음매 없음)
            float BloodFrontNoise(float3 d, float3 tangent, float3 bitangent)
            {
                float2 uv = float2(dot(d, tangent), dot(d, bitangent)) * 0.9 + _Time.y * 0.01;
                return SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, uv).b - 0.5;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float3 m = normalize(_MoonDir.xyz);
                float up = d.y;

                float cosA = dot(d, m);
                float ang = acos(clamp(cosA, -1.0, 1.0));
                float3 tangent = normalize(cross(m, float3(0.0, 1.0, 0.0)) + float3(1e-4, 0.0, 0.0));
                float3 bitangent = cross(tangent, m);

                // 핏빛 번짐: 달에서의 각거리가 반경 안쪽이면 핏빛 값을 쓴다
                float radius = _BloodSpread * BloodFullRadius;
                float grow = saturate(radius / 0.8);
                float soft = lerp(BloodMinSoftness, _BloodSoftness, grow);
                float frontAng = ang + BloodFrontNoise(d, tangent, bitangent) * _BloodNoise * 2.0 * grow;
                float blood = (_BloodSpread > 0.0) ? 1.0 - smoothstep(radius - soft, radius, frontAng) : 0.0;

                half3 zenith = lerp(_ZenithColor.rgb, _BloodZenithColor.rgb, blood);
                half3 horizon = lerp(_HorizonColor.rgb, _BloodHorizonColor.rgb, blood);
                half3 moonColor = lerp(_MoonColor.rgb, _BloodMoonColor.rgb, blood);
                float moonIntensity = lerp(_MoonIntensity, _BloodMoonIntensity, blood);
                float haloStrength = lerp(_HaloStrength, _BloodHaloStrength, blood);
                float starStrength = lerp(_StarStrength, _BloodStarStrength, blood);
                float coverage = lerp(_CloudCoverage, _BloodCloudCoverage, blood);
                half3 cloudDark = lerp(_CloudDarkColor.rgb, _BloodCloudDarkColor.rgb, blood);
                half3 cloudLitColor = lerp(_CloudLitColor.rgb, _BloodCloudLitColor.rgb, blood);
                float cloudHorizonLit = lerp(_CloudHorizonLit, _BloodCloudHorizonLit, blood);

                // 하늘 그라데이션 (지평선 아래는 지평선 색을 어둡게)
                float k = pow(saturate(up / _HorizonHeight), _GradientPower);
                float3 col = lerp(horizon, zenith, k);
                col = lerp(col, horizon * (1.0 - _GroundDarken), saturate(-up * 4.0));

                // 달무리: 넓은 빛 + 좁은 빛
                float halo = exp(-pow(ang / _HaloSize, 2.0)) * 0.35 + exp(-pow(ang / (_HaloSize * 0.3), 2.0)) * 0.65;
                col += moonColor * haloStrength * halo;

                // 별: 달 주변과 지평선 근처에서는 줄인다
                float starMask = saturate((ang - _MoonSize * 3.0) / 0.35) * saturate(up * 3.0);
                col += Stars(d) * starStrength * starMask;

                // 달 원판과 표면 무늬
                float disc = 1.0 - smoothstep(_MoonSize * 0.96, _MoonSize, ang);
                float3 onPlane = d - m * cosA;
                float2 mp = float2(dot(onPlane, tangent), dot(onPlane, bitangent)) / max(_MoonSize, 1e-4);
                float maria = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, mp * 0.22 + 0.5).g;
                float limb = sqrt(saturate(1.0 - dot(mp, mp)));
                float shade = lerp(0.84, 1.0, maria) * (0.78 + 0.22 * limb);
                col = lerp(col, moonColor * moonIntensity * shade, disc);

                // 구름: 하늘 평면에 투영한 노이즈. 달 쪽 가장자리가 달빛을 받는다
                float2 cuv = d.xz / (max(up, 0.0) + 0.12) * _CloudScale + _Time.y * _CloudSpeed.xy;
                half4 n1 = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, cuv);
                half4 n2 = SAMPLE_TEXTURE2D(_CloudTex, sampler_CloudTex, cuv * 2.7 + 0.37);
                float n = n1.r * 0.75 + n2.g * 0.25;
                float cloud = saturate((n - coverage) * _CloudSharpness);
                cloud *= smoothstep(-0.02, 0.12, up) * (1.0 - 0.5 * smoothstep(0.55, 0.95, up));
                float thin = saturate(1.0 - (n - coverage) * _CloudSharpness * 0.8);
                float moonSide = exp(-pow(ang / 0.55, 2.0));
                // 지평선에 가까운 구름일수록 아래에서 빛을 받는다(전투 밤의 불타는 구름)
                float horizonLit = 1.0 - saturate(up / _HorizonHeight);
                float lit = moonSide * (0.25 + 0.75 * thin) * 0.6 + horizonLit * horizonLit * cloudHorizonLit * (0.3 + 0.7 * thin);
                float3 cloudCol = cloudDark + cloudLitColor * lit;
                col = lerp(col, cloudCol, cloud * _CloudOpacity);

                // 번지는 경계의 진홍빛. 하늘을 다 덮으면 사라진다
                float band = (frontAng - radius + soft * 0.5) / max(soft * 0.6, 1e-3);
                float edgeFade = (_BloodSpread > 0.0) ? 1.0 - smoothstep(BloodFullRadius - 0.6, BloodFullRadius, radius) : 0.0;
                col += _BloodEdgeColor.rgb * _BloodEdgeStrength * exp(-band * band) * edgeFade;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
