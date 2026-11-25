// 격노 오라 바닥 문양. 땅에 눕힌 사각형 위에 이중 고리·회전하는 문자 띠·역회전 육망성·갈라진 틈을 절차적으로 그린다.
// _Appear(가운데부터 펼쳐짐)와 _Fade(전체 밝기)는 EliteRageAuraVisual이 MaterialPropertyBlock으로 넣는다.
Shader "Melkidu/VFX/EliteRageSigil"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (3.2, 0.9, 0.3, 1)
        [HDR] _GlowColor ("Glow Color", Color) = (2.2, 0.1, 0.04, 1)

        [Header(Rings)]
        _OuterRadius ("Outer Radius", Range(0.5, 1)) = 0.92
        _InnerRadius ("Inner Radius", Range(0.2, 0.9)) = 0.64
        _LineWidth ("Line Width", Range(0.002, 0.05)) = 0.012

        [Header(Runes)]
        _RuneCount ("Rune Count", Float) = 28
        _RuneSpeed ("Rune Speed (바퀴/초)", Float) = 0.04
        _StarSpeed ("Star Speed (바퀴/초)", Float) = -0.025

        [Header(Cracks)]
        _CrackCount ("Crack Count", Float) = 13
        _CrackWidth ("Crack Width", Range(0.002, 0.05)) = 0.014
        _CrackJitter ("Crack Jitter", Range(0, 0.1)) = 0.03

        [Header(Pulse)]
        _PulseSpeed ("Pulse Speed", Float) = 2.4
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.3
        _RippleSpeed ("Ripple Speed", Float) = 0.45

        [Header(Script)]
        _Appear ("Appear", Range(0, 1)) = 1
        _Fade ("Fade", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RageSigil"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _GlowColor;
                half _OuterRadius;
                half _InnerRadius;
                half _LineWidth;
                half _RuneCount;
                half _RuneSpeed;
                half _StarSpeed;
                half _CrackCount;
                half _CrackWidth;
                half _CrackJitter;
                half _PulseSpeed;
                half _PulseAmount;
                half _RippleSpeed;
                half _Appear;
                half _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float Hash(float n)
            {
                return frac(sin(n * 127.1) * 43758.5453);
            }

            float ValueNoise(float x)
            {
                float i = floor(x);
                float f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash(i), Hash(i + 1.0), f);
            }

            // center 자리에서 1, width만큼 떨어지면 0
            float Band(float x, float center, float width)
            {
                return saturate(1.0 - abs(x - center) / width);
            }

            float2 Rotate(float2 p, float turns)
            {
                float s, c;
                sincos(turns * TWO_PI, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            // 반지름 radius 원에 내접하는 정삼각형까지의 거리
            float TriangleDistance(float2 p, float radius)
            {
                const float k = 1.7320508;
                float halfSide = radius * k * 0.5;
                p.x = abs(p.x) - halfSide;
                p.y = p.y + halfSide / k;
                if (p.x + k * p.y > 0.0)
                {
                    p = float2(p.x - k * p.y, -k * p.x - p.y) * 0.5;
                }
                p.x -= clamp(p.x, -2.0 * halfSide, 0.0);
                return length(p) * sign(p.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r = length(p);
                float angle = atan2(p.y, p.x) / TWO_PI + 0.5;
                float time = _Time.y;

                // 고리: 바깥 이중선 + 안쪽 선
                float rings = Band(r, _OuterRadius, _LineWidth)
                    + Band(r, _OuterRadius - _LineWidth * 4.0, _LineWidth * 0.6)
                    + Band(r, _InnerRadius, _LineWidth);

                // 고리 사이를 도는 문자 띠. 칸마다 세로획과 짧은 가로획을 무작위로 섞는다.
                float bandInner = _InnerRadius + _LineWidth * 2.5;
                float bandOuter = _OuterRadius - _LineWidth * 7.0;
                float bandT = (r - bandInner) / max(bandOuter - bandInner, 0.001);
                float inBand = step(0.0, bandT) * step(bandT, 1.0);
                float runeCell = frac(angle + time * _RuneSpeed) * _RuneCount;
                float runeId = floor(runeCell);
                float runeX = frac(runeCell);
                float runeHash = Hash(runeId);
                float stroke = Band(runeX, 0.3 + 0.4 * runeHash, 0.09) * step(abs(bandT - 0.5), 0.25 + 0.2 * runeHash);
                float bar = Band(bandT, 0.2 + 0.6 * Hash(runeId + 7.0), 0.12) * step(abs(runeX - 0.5), 0.32) * step(0.45, runeHash);
                float runes = saturate(stroke + bar) * inBand;

                // 안쪽 고리에 내접해 반대로 도는 육망성
                float2 starP = Rotate(p, time * _StarSpeed);
                float starRadius = _InnerRadius - _LineWidth;
                float star = Band(TriangleDistance(starP, starRadius), 0.0, _LineWidth * 0.8)
                    + Band(TriangleDistance(-starP, starRadius), 0.0, _LineWidth * 0.8);

                // 가운데에서 뻗어 나가는 갈라진 틈. 반지름을 따라 흔들려 번개처럼 꺾인다.
                float crackAngle = angle + (ValueNoise(r * 9.0 + floor(angle * _CrackCount) * 3.1) - 0.5) * _CrackJitter;
                float crackCell = crackAngle * _CrackCount;
                float crackId = floor(crackCell);
                float crackLength = 0.7 + 0.4 * Hash(crackId + 31.0);
                float crackAngularWidth = _CrackWidth / max(r * TWO_PI / _CrackCount, 0.001);
                float cracks = Band(frac(crackCell), 0.5, crackAngularWidth)
                    * smoothstep(crackLength, crackLength - 0.25, r)
                    * smoothstep(0.08, 0.2, r);

                // 바닥 전체를 데우는 은은한 빛과 바깥으로 퍼지는 물결
                float glow = exp(-r * r * 5.0) * 0.55 + saturate(1.0 - r) * 0.18;
                float ripple = Band(r, frac(time * _RippleSpeed) * _OuterRadius, 0.06) * 0.35;

                float pulse = 1.0 - _PulseAmount + _PulseAmount * (0.5 + 0.5 * sin(time * _PulseSpeed));
                float lines = saturate(rings + runes + star) * pulse;
                float intensity = lines + cracks * (0.6 + 0.6 * pulse) + glow * pulse + ripple;

                // 가운데부터 바깥으로 펼쳐진다
                float reveal = saturate((_Appear * (_OuterRadius + 0.15) - r) / 0.15);
                float edgeFade = smoothstep(1.0, _OuterRadius + 0.02, r);

                half3 color = lerp(_GlowColor.rgb, _CoreColor.rgb, saturate(lines * 0.6 + cracks * 0.4));
                return half4(color * intensity * reveal * edgeFade * _Fade, 1.0);
            }
            ENDHLSL
        }
    }
}
