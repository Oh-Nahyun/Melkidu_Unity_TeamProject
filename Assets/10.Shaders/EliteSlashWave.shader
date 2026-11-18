// 엘리트 검기(가로로 날아가는 초승달)용 셰이더. EliteSlashWaveVisual 이 만드는 메시에 쓴다.
// 메시는 두 부분으로 이뤄진다. UV2.y 로 구분한다.
// - 면(UV2.y = 0): 수평으로 누운 초승달. UV.x = 호를 따라 0~1, UV.y = 뒤쪽 0 ~ 앞쪽 날 1
// - 날 띠(UV2.y = 1): 앞쪽 날을 따라 세운 얇은 띠. 정면에서 볼 때 [ㅡ] 모양 빛줄기로 보인다. UV2.x = 띠 가운데 1 ~ 위아래 끝 0
// 색은 엘리트 낫 트레일(검붉은색)과 사망 디졸브 가장자리(주황 불씨)에 맞췄다.
// _Fade, _Ghost 는 스크립트가 날아간 거리와 잔상 번호에 맞춰 MaterialPropertyBlock 으로 바꾼다.
Shader "Elite/SlashWave"
{
    Properties
    {
        [Header(Body)]
        [HDR] _BodyColor("Body Back Color", Color) = (0.9, 0.03, 0.05, 1)
        [HDR] _BodyFrontColor("Body Front Color", Color) = (3.0, 0.1, 0.05, 1)
        _BodyOpacity("Body Opacity", Range(0, 2)) = 1.6
        _BackFadePower("Back Fade Power", Range(0.2, 4)) = 1.1
        _EndTaper("End Taper", Range(0.01, 0.5)) = 0.18
        _StreakScale("Streak Scale (Arc, Depth)", Vector) = (3, 22, 0, 0)
        _StreakContrast("Streak Contrast (Min, Max)", Vector) = (0.3, 0.75, 0, 0)
        _FlowSpeed("Flow Speed", Float) = 2.5

        [Header(Edge)]
        [HDR] _RimColor("Rim Color", Color) = (4.0, 0.22, 0.07, 1)
        [HDR] _CoreColor("Core Color", Color) = (4.5, 1.8, 1.0, 1)
        _RimWidth("Rim Width", Range(0.01, 0.4)) = 0.18
        _CoreWidth("Core Width", Range(0.005, 0.2)) = 0.03

        [Header(Embers)]
        [HDR] _EmberColor("Ember Color", Color) = (4.0, 1.2, 0.25, 1)
        _EmberDensity("Ember Density", Range(0, 1)) = 0.1
        _EmberGrid("Ember Grid (Arc, Depth)", Vector) = (36, 7, 0, 0)
        _EmberSpeed("Ember Speed", Float) = 1.4

        [Header(Ghost)]
        _GhostDarken("Ghost Darken", Range(0, 1)) = 0.55

        [Header(Script)]
        _Fade("Fade", Range(0, 1)) = 1
        _Ghost("Ghost", Range(0, 1)) = 0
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

            // 미리 곱한 알파. 빛나는 부분은 거의 더하기처럼, 검붉은 몸통은 뒤를 살짝 어둡게 덮는다.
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
                half _GhostDarken;
                half _Fade;
                half _Ghost;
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

                // 날 띠: 가운데는 흰빛 심, 위아래로 갈수록 붉게 흐려진다.
                if (isEdgeBand > 0.5)
                {
                    float band = bandFalloff * bandFalloff;
                    half3 bandColor = lerp(_RimColor.rgb, _CoreColor.rgb, pow(bandFalloff, 6.0) * coreScale);
                    float bandAlpha = band * endMask * _Fade * lerp(1.0, 0.35, ghost);
                    bandColor *= lerp(1.0, _GhostDarken, ghost);
                    return half4(bandColor * bandAlpha, bandAlpha * 0.5);
                }

                // 몸통: 호를 따라 긁힌 듯한 줄무늬. 뒤쪽으로 흘러가며 앞쪽 날로 갈수록 밝아진다.
                float2 streakUv = float2(arc + _Seed, depth + _Time.y * _FlowSpeed * 0.1) * _StreakScale.xy;
                float streak = smoothstep(_StreakContrast.x, _StreakContrast.y, Fbm(streakUv));

                float backFade = pow(depth, _BackFadePower);
                float bodyAlpha = backFade * (0.3 + 0.7 * streak) * _BodyOpacity;
                half3 bodyColor = lerp(_BodyColor.rgb, _BodyFrontColor.rgb, backFade * streak);

                // 앞쪽 날의 붉은 테두리와 흰빛 심
                float rim = smoothstep(1.0 - _RimWidth, 1.0, depth);
                float core = smoothstep(1.0 - _CoreWidth, 1.0, depth) * coreScale;

                // 불씨는 뒤쪽으로 흩어지며 사라진다.
                float2 emberUv = float2(arc, depth + _Time.y * _EmberSpeed);
                float ember = Embers(emberUv) * smoothstep(0.1, 0.6, depth) * coreScale;

                half3 color = bodyColor * bodyAlpha;
                color += _RimColor.rgb * rim;
                color = lerp(color, _CoreColor.rgb, core);
                color += _EmberColor.rgb * ember;
                color *= lerp(1.0, _GhostDarken, ghost);

                float alpha = saturate(bodyAlpha * 0.6 + rim * 0.5 + ember * 0.3);
                float mask = endMask * _Fade;

                return half4(color * mask, alpha * mask);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
