// 쌍검 스킬 화면 절단선. 카메라 앞에 붙인 쿼드 한 장을 화면 전체에 그린다 (정점 위치를 곧바로 클립 공간으로 쓴다).
// - 가장자리를 어둡게 해 스킬 중 분위기를 만든다 (_Darken)
// - 화면을 가로지르는 진홍 선과 바로 아래 붙은 그림자 선을 _Lines에 담긴 만큼 그린다. 선은 가운데부터 양쪽으로 그어진다 (w: 0~1)
// - 선 밝기는 길이 방향 노이즈로 은은하게 일렁이고, 어두운 띠가 선의 시작점에서 종료점까지 빠르게 지나가길 반복한다 (_CutTime)
// - 일괄 절단은 스크립트가 단계별 값(0~1)을 넘기고, 세기는 머티리얼 값으로 정한다
//   선이 부풂(_Swell) → 노출 과다(_Exposure) → 고대비 탈색(_Bleach) → 화면 조각 분리(PlayerScreenShatter) + 절단면이 식음(_SeamHeat)
// - 노출·탈색은 Opaque Texture로 화면을 다시 그려 만든다
// - 절단면은 조각 사이로 벌어진 틈이다: 가운데는 검붉은 어둠, 가장자리는 진홍 빛 번짐(HDR, Bloom으로 번진다)이고 진홍 → 검붉은색으로 식는다
// 결과는 미리 곱한 알파(Blend One OneMinusSrcAlpha)로 화면 위에 덮는다.
// 투명 오브젝트보다 먼저 그려, 파티클이 이 층에 덮이지 않게 한다 (Opaque Texture에는 파티클이 없다)
Shader "Melkidu/Player/ScreenCut"
{
    Properties
    {
        [HDR] _LineColor ("Line Color", Color) = (3.0, 0.25, 0.2, 1)
        _ShadowColor ("Shadow Color", Color) = (0.02, 0.0, 0.01, 0.85)
        [HDR] _FlashColor ("Release Flash Color", Color) = (1.6, 0.08, 0.06, 1)
        _LineWidth ("Line Width (Max)", Range(0.0005, 0.02)) = 0.0038
        _ShadowWidth ("Shadow Width", Range(0.0005, 0.04)) = 0.006
        _ShadowOffset ("Shadow Solid Depth (Screen Down)", Range(0, 0.05)) = 0.006

        [Header(Line Gradient)]
        [HDR] _LineDarkColor ("Line Dark Color", Color) = (0.3, 0.015, 0.025, 1)
        _GradientScale ("Gradient Scale", Range(0.5, 30)) = 6
        _GradientSpeed ("Gradient Flow Speed", Range(0, 10)) = 1.5
        _BrightVariation ("Bright Variation", Range(0, 1)) = 0.3

        [Header(Dark Sweep)]
        _SweepSpeed ("Sweep Speed (Screen Height per Sec)", Range(0.1, 20)) = 1.3
        _SweepWidth ("Sweep Half Width (Base, x Line Ratio)", Range(0.01, 0.5)) = 0.12
        _SweepDarkness ("Sweep Darkness", Range(0, 1)) = 0.9

        [Header(Release Swell Exposure Bleach)]
        _SwellWidth ("Swell Line Width Multiplier", Range(1, 4)) = 2
        _SwellBoost ("Swell Brightness Boost", Range(0, 4)) = 1.5
        _ExposureBoost ("Exposure Boost (HDR Multiply)", Range(0, 8)) = 3
        _ExposureLift ("Exposure Lift (Shadows)", Range(0, 1)) = 0.25
        _BleachDesaturate ("Bleach Desaturate", Range(0, 1)) = 0.85
        _BleachContrast ("Bleach Contrast", Range(1, 3)) = 1.6

        [Header(Seam)]
        _SeamCoreColor ("Seam Core (Dark Red)", Color) = (0.05, 0.0, 0.004, 1)
        [HDR] _SeamHotColor ("Seam Glow Hot (Crimson)", Color) = (2.6, 0.12, 0.08, 1)
        [HDR] _SeamWarmColor ("Seam Glow Mid (Dark Red)", Color) = (0.8, 0.03, 0.025, 1)
        [HDR] _SeamCoolColor ("Seam Glow Cold (Blackish Red)", Color) = (0.15, 0.005, 0.008, 1)
        _SeamWidth ("Seam Half Width", Range(0.0005, 0.02)) = 0.004
        _SeamGlowWidth ("Seam Glow Falloff", Range(0.001, 0.08)) = 0.015
        _SeamGlowIntensity ("Seam Glow Intensity", Range(0, 4)) = 0.6
        _SeamRoughness ("Seam Edge Roughness", Range(0, 2)) = 0.6
        _SeamNoiseScale ("Seam Noise Scale", Range(1, 300)) = 80
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-499"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ScreenCut"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            #define MAX_LINES 8
            #define MIDDLE_GRAY 0.18
            #define NO_SEAM 10000.0

            CBUFFER_START(UnityPerMaterial)
                half4 _LineColor;
                half4 _LineDarkColor;
                half4 _ShadowColor;
                half4 _FlashColor;
                half4 _SeamCoreColor;
                half4 _SeamHotColor;
                half4 _SeamWarmColor;
                half4 _SeamCoolColor;
                float _LineWidth;
                float _ShadowWidth;
                float _ShadowOffset;
                float _GradientScale;
                float _GradientSpeed;
                float _BrightVariation;
                float _SweepSpeed;
                float _SweepWidth;
                float _SweepDarkness;
                float _SwellWidth;
                float _SwellBoost;
                float _ExposureBoost;
                float _ExposureLift;
                float _BleachDesaturate;
                float _BleachContrast;
                float _SeamWidth;
                float _SeamGlowWidth;
                float _SeamGlowIntensity;
                float _SeamRoughness;
                float _SeamNoiseScale;
            CBUFFER_END

            // 스크립트가 매 프레임 넣는 값 (머티리얼 인스턴스)
            float4 _Lines[MAX_LINES]; // x, y: 선이 지나는 화면 위치(0~1), z: 각도(라디안, 화면 비율 보정), w: 그어진 정도(0~1)
            float _LineWidths[MAX_LINES]; // 선마다 굵기 배율 (_LineWidth가 최대 굵기)
            float4 _LineSweeps[MAX_LINES]; // x: 시작점, y: 종료점 (선 기준점에서 선 방향 거리), z: 선이 생긴 시각, w: 띠 길이 배율
            float _LineCount;
            float _LineAlpha;
            float _Darken;
            float _Flash;
            float _Swell;    // 절단 직전 선이 부푼 정도 (0~1)
            float _Exposure; // 노출 과다 (0~1)
            float _Bleach;   // 고대비 탈색 (0~1)
            float _SeamHeat; // 절단면 온도 (1: 백열, 0: 꺼짐)
            float _CutTime; // 실제 시간 (히트스톱 영향 없음)

            // 1D 값 노이즈 (0~1). 정수 격자마다 난수를 두고 부드럽게 잇는다
            float Hash1(float n)
            {
                return frac(sin(n * 127.1) * 43758.5453);
            }

            float ValueNoise1(float x)
            {
                float cell = floor(x);
                float t = frac(x);
                t = t * t * (3.0 - 2.0 * t);
                return lerp(Hash1(cell), Hash1(cell + 1.0), t);
            }

            // 선 길이 방향 밝기(0: 어두운 색, 1: 밝은 색): 은은하게 일렁인다
            half LineBrightness(float along, int index)
            {
                float seed = index * 17.31;
                float flow = _CutTime * _GradientSpeed * ((index & 1) == 0 ? 1.0 : -1.0);
                float x = along * _GradientScale + flow + seed;

                float gentle = ValueNoise1(x * 0.5 + seed);
                return saturate(1.0 - gentle * _BrightVariation);
            }

            // 어두운 띠(0~1): 선이 생긴 순간 시작점 바깥에서 출발해 종료점 바깥까지 일정한 속도로 지나가고, 다시 시작점부터 반복한다.
            // 띠 가운데가 가장 어둡고 양옆으로 부드럽게 원래 색으로 돌아간다
            half LineSweep(float along, float4 sweep)
            {
                float width = _SweepWidth * sweep.w;
                float span = sweep.y - sweep.x;
                float sweepDirection = span >= 0.0 ? 1.0 : -1.0;
                float travel = abs(span) + width * 2.0;
                float progress = frac(max(_CutTime - sweep.z, 0.0) * _SweepSpeed / max(travel, 0.001));
                float center = sweep.x + sweepDirection * (travel * progress - width);

                return 1.0 - smoothstep(0.0, width, abs(along - center));
            }

            // 절단면 빛 번짐 색: 1 진홍 → 0.5 검붉은색 → 0 적흑색
            half3 HeatColor(half heat)
            {
                half3 warm = lerp(_SeamCoolColor.rgb, _SeamWarmColor.rgb, saturate(heat * 2.0));
                return lerp(warm, _SeamHotColor.rgb, saturate(heat * 2.0 - 1.0));
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                // 유니티 기본 쿼드(-0.5~0.5)를 두 배로 키워 화면 전체(-1~1)를 덮는다
                output.positionCS = float4(input.positionOS.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 position = float2(uv.x * aspect, uv.y);

                half core = 0;
                half coreBrightness = 1;
                half coreSweep = 0;
                half shadow = 0;
                float lineWidthScale = lerp(1.0, _SwellWidth, _Swell);
                int lineCount = (int)_LineCount;

                // 가장 가까운 선 (절단면 기준)
                float seamDistance = NO_SEAM;
                float seamAlong = 0;
                int seamIndex = 0;

                for (int i = 0; i < MAX_LINES; i++)
                {
                    if (i >= lineCount) break;

                    float4 cut = _Lines[i];
                    float2 origin = float2(cut.x * aspect, cut.y);
                    float2 direction = float2(cos(cut.z), sin(cut.z));
                    float2 normal = float2(-direction.y, direction.x);
                    float2 relative = position - origin;

                    float across = dot(relative, normal);
                    float along = dot(relative, direction);
                    half reveal = step(abs(along), cut.w * 2.5);

                    half lineCore = (1.0 - smoothstep(0.0, _LineWidth * _LineWidths[i] * lineWidthScale, abs(across))) * reveal;
                    if (lineCore > core)
                    {
                        core = lineCore;
                        coreBrightness = LineBrightness(along, i);
                        coreSweep = LineSweep(along, _LineSweeps[i]);
                    }

                    // 그림자는 선 바로 아래에만 붙는다: 선 중심에서 화면 아래쪽으로 잰 세로 거리(below)로 띠를 만든다.
                    // 선 중심~_ShadowOffset까지는 진하고, 이후 _ShadowWidth 동안 옅어진다 (위쪽 절반은 진홍 선이 덮는다)
                    float below = -across / max(normal.y, 0.2);
                    half shadowBand = step(0.0, below) * (1.0 - smoothstep(_ShadowOffset, _ShadowOffset + _ShadowWidth, below));
                    shadow = max(shadow, shadowBand * reveal);

                    if (reveal > 0.5 && abs(across) < seamDistance)
                    {
                        seamDistance = abs(across);
                        seamAlong = along;
                        seamIndex = i;
                    }
                }

                // 미리 곱한 알파로 아래 층부터 쌓는다
                half3 color = 0;
                half alpha = 0;

                // 1. 화면 자체를 다시 그리는 층: 노출 과다·고대비 탈색
                half sceneLayer = saturate(_Exposure + _Bleach);
                if (sceneLayer > 0.001)
                {
                    half3 scene = SampleSceneColor(uv);

                    // 노출 과다: 장면을 HDR로 끌어올려 Bloom·톤매핑이 사진처럼 하얗게 날려 보내게 한다
                    scene = scene * (1.0 + _ExposureBoost * _Exposure) + _ExposureLift * _Exposure;

                    // 고대비 탈색: 채도를 빼고 중간 회색(선형 0.18)을 기준으로 명암을 벌린다
                    half luminance = dot(scene, half3(0.2126, 0.7152, 0.0722));
                    half3 bleached = lerp(scene, luminance.xxx, _BleachDesaturate);
                    bleached = pow(max(bleached, 0.0) / MIDDLE_GRAY, _BleachContrast) * MIDDLE_GRAY;
                    scene = lerp(scene, bleached, _Bleach);

                    color = scene * sceneLayer;
                    alpha = sceneLayer;
                }

                // 2. 가장자리일수록 진한 어둠 (노출 과다 순간에는 걷힌다)
                float2 centered = uv - 0.5;
                half vignette = saturate(dot(centered, centered) * 2.2);
                half darkness = saturate(_Darken * lerp(0.35, 1.0, vignette)) * (1.0 - _Exposure);
                color *= 1.0 - darkness;
                alpha = alpha * (1.0 - darkness) + darkness;

                // 3. 그림자 선 → 진홍 선
                half shadowAlpha = shadow * _ShadowColor.a * _LineAlpha;
                color = color * (1.0 - shadowAlpha) + _ShadowColor.rgb * shadowAlpha;
                alpha = alpha * (1.0 - shadowAlpha) + shadowAlpha;

                // 어두운 띠가 지나가는 곳은 검게 변한다 (투명해지지는 않는다)
                half coreAlpha = core * _LineAlpha;
                half3 lineColor = lerp(_LineDarkColor.rgb, _LineColor.rgb, coreBrightness) * (1.0 - coreSweep * _SweepDarkness);
                color = color * (1.0 - coreAlpha) + lineColor * (1.0 + _Swell * _SwellBoost) * coreAlpha;
                alpha = alpha * (1.0 - coreAlpha) + coreAlpha;

                // 4. 달군 절단면이 주변을 비추는 진홍 빛
                half flash = saturate(_Flash) * lerp(0.5, 1.0, vignette);
                color = color * (1.0 - flash) + _FlashColor.rgb * flash;
                alpha = alpha * (1.0 - flash) + flash;

                // 5. 절단면: 조각 사이로 벌어진 틈을 검붉은 어둠으로 메우고, 폭은 길이 방향 노이즈로 거칠게 흔든다.
                //    어두운 틈은 막 잘린 동안만 보이고(조각이 떨어지기 시작하면 걷힌다), 진홍 빛 번짐은 더하기로 얹어 검붉게 식으며 꺼진다
                if (_SeamHeat > 0.001 && seamDistance < NO_SEAM)
                {
                    float roughness = ValueNoise1(seamAlong * _SeamNoiseScale + seamIndex * 31.7) * _SeamRoughness;
                    float seamHalfWidth = _SeamWidth * (1.0 + roughness);
                    half seamCore = (1.0 - smoothstep(seamHalfWidth, seamHalfWidth * 1.5, seamDistance)) * saturate(_SeamHeat * 2.0 - 1.0);
                    half seamGlow = exp(-seamDistance / _SeamGlowWidth) * _SeamHeat;

                    color = color * (1.0 - seamCore) + _SeamCoreColor.rgb * seamCore;
                    alpha = alpha * (1.0 - seamCore) + seamCore;
                    color += HeatColor(_SeamHeat) * seamGlow * _SeamGlowIntensity;
                }

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
