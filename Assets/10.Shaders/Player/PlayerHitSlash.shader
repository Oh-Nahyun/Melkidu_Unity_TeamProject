// 쌍검 스킬 타격의 작은 피격 슬래시 한 가닥. 파티클 사각형 판(UV x: 길이, y: 굵기)에 끝이 바늘처럼 가늘어지는 가는 선 하나를 그린다.
// - 메인 피격 슬래시의 모양은 코드(PlayerDualBladeSkillVfx)가 작은 슬래시 여러 개를 메인 틀 안에 배치해서 만든다.
// - 색은 픽셀마다 "메인 슬래시 기준 위치"로 정한다. 가닥마다 코드가 커스텀 데이터(Custom1)로 넘겨준다:
//     x: 가닥 중심의 메인 길이 위치(-1~1), y: 가닥 절반 길이(메인 절반 길이 대비),
//     z: 흰 구간 경계(가운데에서 |위치|가 이보다 작으면 흰빛), w: 끝 구간 시작(|위치|가 이보다 크면 끝 색)
//   메인 위치 = x + (가닥 안 길이 위치) × y. 흰빛(_HighlightColor) → 몸통(_BodyColor) → 끝(_EndColor)
// - 굵기 방향(위아래)도 같은 방식으로 Custom2로 넘겨받는다:
//     x: 가닥 중심의 메인 굵기 위치(-1~1, 그 지점 메인 절반 굵기 대비), y: 판 절반 굵기(같은 기준)
//   흰빛은 메인 굵기 중심 가까이(_AcrossHighlight)에서만 남고, 위아래 바깥(_AcrossEnd)으로 갈수록 끝 색으로 어두워진다
// - 정점 색은 밝기 배율(시간이 지나며 흐려짐)로만 쓴다
// - 정점 색과 머티리얼 색은 0~1이라 _Intensity로 HDR 밝기를 올려 Bloom으로 번지게 한다
// 프리멀티플라이드 블렌딩(Blend One OneMinusSrcAlpha): 흰빛·몸통은 알파 0이라 가산처럼 빛나고,
// 끝 색 구간만 알파를 줘서 배경을 가린다. 가산만 쓰면 어두운 색은 배경에 더해져도 거의 안 보이기 때문이다
Shader "Melkidu/Player/HitSlash"
{
    Properties
    {
        _HighlightColor ("Center Highlight (Near White)", Color) = (1, 0.92, 0.9, 1)
        _BodyColor ("Body (#A10413)", Color) = (0.631, 0.016, 0.075, 1)
        _EndColor ("Ends (#4D0917)", Color) = (0.302, 0.035, 0.09, 1)
        _HighlightBlend ("Highlight → Body Gradient Width", Range(0.01, 0.6)) = 0.12
        _EndBlend ("Body → End Gradient Width", Range(0.01, 0.8)) = 0.35
        _AcrossHighlight ("Across: Highlight Half Width (x Main Thickness)", Range(0.05, 1)) = 0.18
        _AcrossEnd ("Across: End Color Start (x Main Thickness)", Range(0.2, 1.5)) = 0.7
        _AcrossBlend ("Across: Gradient Width", Range(0.01, 1)) = 0.4
        _Intensity ("HDR Intensity", Range(0, 8)) = 3
        _EndIntensity ("End Color Intensity", Range(0, 4)) = 1.4
        _EndOpacity ("End Color Opacity (Covers Background)", Range(0, 1)) = 0.75
        _CoreWidth ("Core Half Width At Center", Range(0.05, 1)) = 0.35
        _GlowWidth ("Glow Falloff", Range(0.01, 1)) = 0.12
        _GlowStrength ("Glow Strength", Range(0, 1)) = 0.35
        _TaperPower ("Taper Power (Higher = Sharper Tips)", Range(0.2, 4)) = 1.2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "HitSlash"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define EDGE_FADE_START 0.85
            #define MIN_FALLOFF 0.001
            #define CORE_SOFT_START 0.4 // 심지 가장자리가 부드러워지기 시작하는 지점 (x 심지 폭)

            CBUFFER_START(UnityPerMaterial)
                half4 _HighlightColor;
                half4 _BodyColor;
                half4 _EndColor;
                float _HighlightBlend;
                float _EndBlend;
                float _AcrossHighlight;
                float _AcrossEnd;
                float _AcrossBlend;
                float _Intensity;
                float _EndIntensity;
                float _EndOpacity;
                float _CoreWidth;
                float _GlowWidth;
                float _GlowStrength;
                float _TaperPower;
            CBUFFER_END

            // 파티클 정점 스트림: Position, Color, UV(TEXCOORD0.xy), Custom1.xyzw(TEXCOORD0.zw + TEXCOORD1.xy), Custom2.xy(TEXCOORD1.zw)
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvAndCustom : TEXCOORD0;
                float4 customRest : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 strand : TEXCOORD1;       // Custom1: 메인 길이 방향 위치·길이·흰 구간·끝 구간
                float2 strandAcross : TEXCOORD2; // Custom2: 메인 굵기 방향 위치·판 절반 굵기
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uvAndCustom.xy;
                output.strand = float4(input.uvAndCustom.zw, input.customRest.xy);
                output.strandAcross = input.customRest.zw;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // along: 가닥 안 길이 방향 -1~1, across: 굵기 방향 -1~1 (판 가운데가 0)
                float along = input.uv.x * 2.0 - 1.0;
                float across = input.uv.y * 2.0 - 1.0;
                float distance = abs(across);

                // 가닥 모양: 가운데 굵고 양 끝 뾰족
                float profile = pow(saturate(1.0 - along * along), _TaperPower);
                float halfWidth = _CoreWidth * profile;
                half core = (1.0 - smoothstep(halfWidth * CORE_SOFT_START, halfWidth, distance)) * profile;
                half glow = exp(-distance / max(_GlowWidth * profile, MIN_FALLOFF)) * profile * _GlowStrength;
                half shape = (core + glow) * (1.0 - smoothstep(EDGE_FADE_START, 1.0, distance));

                // 메인 슬래시 기준 위치로 색 구간을 정한다: 가운데 흰빛 → 몸통 → 양 끝.
                // 각 경계를 중심으로 앞뒤 절반씩 섞어 색과 색 사이가 자연스러운 그라데이션으로 이어지게 한다
                float mainPosition = abs(input.strand.x + along * input.strand.y);
                half highlight = 1.0 - smoothstep(input.strand.z - _HighlightBlend * 0.5, input.strand.z + _HighlightBlend * 0.5, mainPosition);
                half endZone = smoothstep(input.strand.w - _EndBlend * 0.5, input.strand.w + _EndBlend * 0.5, mainPosition);

                // 굵기 방향(위아래): 메인 중심 가까이에서만 흰빛을 남기고, 바깥으로 갈수록 끝 색으로 어두워진다
                float mainAcross = abs(input.strandAcross.x + across * input.strandAcross.y);
                highlight *= 1.0 - smoothstep(_AcrossHighlight - _AcrossBlend * 0.5, _AcrossHighlight + _AcrossBlend * 0.5, mainAcross);
                endZone = max(endZone, smoothstep(_AcrossEnd - _AcrossBlend * 0.5, _AcrossEnd + _AcrossBlend * 0.5, mainAcross));
                // 흰빛·몸통은 HDR로 Bloom을 받고, 끝 색은 Bloom에 번지지 않게 낮은 밝기로 두되 배경을 가려 어둡게 보이게 한다
                half3 glowColor = lerp(_BodyColor.rgb, _HighlightColor.rgb, highlight) * _Intensity;
                half3 color = lerp(glowColor, _EndColor.rgb * _EndIntensity, endZone);
                half coverage = input.color.a * shape;

                return half4(color * input.color.rgb * coverage, saturate(coverage * endZone * _EndOpacity));
            }
            ENDHLSL
        }
    }
}
