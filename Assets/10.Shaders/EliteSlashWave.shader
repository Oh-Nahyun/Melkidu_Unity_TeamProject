// 엘리트 검기(가로로 날아가는 초승달)용 셰이더. EliteSlashWaveVisual 이 만드는 메시에 쓴다.
// 메시는 두 부분으로 이뤄진다. UV2.y 로 구분한다.
// - 면(UV2.y = 0): 수평으로 누운 초승달. UV.x = 호를 따라 0~1, UV.y = 뒤쪽 0 ~ 앞쪽 날 1
// - 날 띠(UV2.y = 1): 앞쪽 날을 따라 세운 얇은 띠. 정면에서 볼 때 [ㅡ] 모양 빛줄기로 보인다. UV2.x = 띠 가운데 1 ~ 위아래 끝 0
// 기본 색은 어두운 흙과 그 틈의 주황 불씨다. 실제 색은 EliteSlashWaveVisual 인스펙터 값이 MaterialPropertyBlock 으로 덮어쓴다.
// 스크립트가 바꾸는 값
// - _Fade: 전체 밝기·불투명도 (잔상 번호에 따라 줄어든다)
// - _Ghost: 0 본체, 1 잔상 (흰빛 심과 불씨를 빼고 어둡게)
// - _Dissolve: 0~1. 커질수록 흙 얼룩을 따라 뒤쪽부터 부서져 사라지고, 부서지는 가장자리가 불씨처럼 빛난다
// - _Flash: 0~1. 터질 때 잠깐 밝아진다
Shader "Elite/SlashWave"
{
    Properties
    {
        [Header(Body)]
        [HDR] _BodyColor("Body Back Color", Color) = (0.1, 0.045, 0.02, 1)
        [HDR] _BodyFrontColor("Body Front Color", Color) = (0.4, 0.17, 0.05, 1)
        _BodyOpacity("Body Opacity", Range(0, 2)) = 1.4
        _BodyAlpha("Body Coverage", Range(0, 1)) = 0.8
        _BackFadePower("Back Fade Power", Range(0.2, 4)) = 1.1
        _EndTaper("End Taper", Range(0.01, 0.5)) = 0.18
        _StreakScale("Streak Scale (Arc, Depth)", Vector) = (3, 22, 0, 0)
        _StreakContrast("Streak Contrast (Min, Max)", Vector) = (0.3, 0.75, 0, 0)
        _FlowSpeed("Flow Speed", Float) = 2.5

        [Header(Edge)]
        [HDR] _RimColor("Rim Color", Color) = (1.2, 0.38, 0.1, 1)
        [HDR] _CoreColor("Core Color", Color) = (1.8, 0.95, 0.4, 1)
        _RimWidth("Rim Width", Range(0.01, 0.4)) = 0.18
        _CoreWidth("Core Width", Range(0.005, 0.2)) = 0.03

        [Header(Embers)]
        [HDR] _EmberColor("Ember Color", Color) = (1.8, 0.6, 0.12, 1)
        _EmberDensity("Ember Density", Range(0, 1)) = 0.1
        _EmberGrid("Ember Grid (Arc, Depth)", Vector) = (36, 7, 0, 0)
        _EmberSpeed("Ember Speed", Float) = 1.4

        [Header(Dissolve)]
        [HDR] _DissolveEdgeColor("Dissolve Edge Color", Color) = (2.0, 0.5, 0.08, 1)
        _DissolveEdgeWidth("Dissolve Edge Width", Range(0.01, 0.3)) = 0.08
        _DissolveScale("Dissolve Noise Scale (Arc, Depth)", Vector) = (9, 3, 0, 0)

        [Header(Ghost)]
        _GhostDarken("Ghost Darken", Range(0, 1)) = 0.55

        [Header(Script)]
        _Fade("Fade", Range(0, 1)) = 1
        _Ghost("Ghost", Range(0, 1)) = 0
        _Dissolve("Dissolve", Range(0, 1)) = 0
        _Flash("Flash", Range(0, 1)) = 0
        _Seed("Seed", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlashWave"
            Tags { "LightMode" = "UniversalForward" }

            // 미리 곱한 알파. 빛나는 부분은 거의 더하기처럼, 흙빛 몸통은 뒤를 어둡게 덮는다.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BodyColor;
                half4 _BodyFrontColor;
                half _BodyOpacity;
                half _BodyAlpha;
                half _BackFadePower;
                half _EndTaper;
                float4 _StreakScale;
                float4 _StreakContrast;
                float _FlowSpeed;
                half4 _RimColor;
                half4 _CoreColor;
                half _RimWidth;
                half _CoreWidth;
                half4 _EmberColor;
                half _EmberDensity;
                float4 _EmberGrid;
                float _EmberSpeed;
                half4 _DissolveEdgeColor;
                half _DissolveEdgeWidth;
                float4 _DissolveScale;
                half _GhostDarken;
                half _Fade;
                half _Ghost;
                half _Dissolve;
                half _Flash;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float n = ValueNoise(p) * 0.55;
                n += ValueNoise(p * 2.03 + 17.0) * 0.3;
                n += ValueNoise(p * 4.07 + 41.0) * 0.15;
                return n;
            }

            // 격자 칸마다 하나씩 무작위로 켜지는 작은 불씨. 칸 안의 점 모양으로 그린다.
            float Embers(float2 uv)
            {
                float2 grid = uv * _EmberGrid.xy;
                float2 cell = floor(grid);
                float2 local = frac(grid) - 0.5;

                float pick = Hash(cell + _Seed);
                float on = step(1.0 - _EmberDensity, pick);

                float2 offset = (float2(Hash(cell + 3.1), Hash(cell + 7.7)) - 0.5) * 0.6;
                float dotShape = 1.0 - smoothstep(0.05, 0.22, length((local - offset) * float2(1.0, 2.5)));
                float twinkle = 0.6 + 0.4 * sin(_Time.y * 25.0 + pick * 60.0);

                return on * dotShape * twinkle;
            }

            // 부서지는 정도. 남는 부분 mask 와 부서지는 가장자리 edge 를 돌려준다.
            // 뒤쪽(depth 0)과 양 끝부터 먼저 부서지고 앞쪽 날이 가장 오래 남는다.
            void Dissolve(float arc, float depth, out float mask, out float edge)
            {
                if (_Dissolve <= 0.0)
                {
                    mask = 1.0;
                    edge = 0.0;
                    return;
                }

                float noise = Fbm(float2(arc, depth) * _DissolveScale.xy + _Seed * 0.37);
                float tipBias = 1.0 - abs(arc * 2.0 - 1.0);
                float value = noise * 0.65 + depth * 0.2 + tipBias * 0.15;

                // 1 에서도 확실히 다 사라지도록 문턱을 가장자리 폭만큼 넘겨 잡는다.
                float threshold = _Dissolve * (1.0 + _DissolveEdgeWidth);
                mask = smoothstep(threshold, threshold + 0.02, value);
                edge = mask * (1.0 - smoothstep(threshold, threshold + _DissolveEdgeWidth, value));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.uv2 = input.uv2;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float arc = input.uv.x;
                float depth = saturate(input.uv.y);
                float isEdgeBand = input.uv2.y;
                float bandFalloff = input.uv2.x;

                float endMask = smoothstep(0.0, _EndTaper, arc) * smoothstep(1.0, 1.0 - _EndTaper, arc);
                float ghost = _Ghost;
                float coreScale = 1.0 - ghost;
                float flashBoost = 1.0 + _Flash * 2.0;

                float dissolveMask;
                float dissolveEdge;

                // 날 띠: 가운데는 흰빛 심, 위아래로 갈수록 흐려진다.
                if (isEdgeBand > 0.5)
                {
                    // 띠의 위아래 끝이 먼저 부서지고 가운데 심이 가장 오래 남는다. 세로로도 얼룩이 생겨 네모 조각으로 끊기지 않는다.
                    Dissolve(arc, lerp(0.55, 1.0, bandFalloff), dissolveMask, dissolveEdge);

                    float band = bandFalloff * bandFalloff;
                    half3 bandColor = lerp(_RimColor.rgb, _CoreColor.rgb, pow(bandFalloff, 6.0) * coreScale);
                    bandColor += _DissolveEdgeColor.rgb * dissolveEdge;
                    bandColor *= lerp(1.0, _GhostDarken, ghost) * flashBoost;

                    float bandAlpha = band * endMask * dissolveMask * _Fade * lerp(1.0, 0.35, ghost);
                    return half4(bandColor * bandAlpha, bandAlpha * 0.5);
                }

                Dissolve(arc, depth, dissolveMask, dissolveEdge);

                // 몸통: 호를 따라 긁힌 듯한 줄무늬. 뒤쪽으로 흘러가며 앞쪽 날로 갈수록 밝아진다.
                float2 streakUv = float2(arc + _Seed, depth + _Time.y * _FlowSpeed * 0.1) * _StreakScale.xy;
                float streak = smoothstep(_StreakContrast.x, _StreakContrast.y, Fbm(streakUv));

                float backFade = pow(depth, _BackFadePower);
                float bodyAlpha = backFade * (0.3 + 0.7 * streak) * _BodyOpacity;
                half3 bodyColor = lerp(_BodyColor.rgb, _BodyFrontColor.rgb, backFade * streak);

                // 앞쪽 날의 테두리와 흰빛 심. 터질 때는 심이 넓어진다.
                float rim = smoothstep(1.0 - _RimWidth, 1.0, depth);
                float coreWidth = _CoreWidth * (1.0 + _Flash * 3.0);
                float core = smoothstep(1.0 - coreWidth, 1.0, depth) * coreScale;

                // 불씨는 뒤쪽으로 흩어지며 사라진다.
                float2 emberUv = float2(arc, depth + _Time.y * _EmberSpeed);
                float ember = Embers(emberUv) * smoothstep(0.1, 0.6, depth) * coreScale;

                half3 color = bodyColor * bodyAlpha;
                color += _RimColor.rgb * rim;
                color = lerp(color, _CoreColor.rgb, core);
                color += _EmberColor.rgb * ember;
                color *= lerp(1.0, _GhostDarken, ghost) * flashBoost;
                color += _DissolveEdgeColor.rgb * dissolveEdge * (0.3 + 0.7 * backFade);

                float alpha = saturate(bodyAlpha * _BodyAlpha + rim * 0.5 + ember * 0.3 + dissolveEdge * 0.3);
                float mask = endMask * _Fade * dissolveMask;

                return half4(color * mask, alpha * mask);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
