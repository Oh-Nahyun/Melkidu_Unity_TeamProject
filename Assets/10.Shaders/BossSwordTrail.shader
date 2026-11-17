// 보스 검 트레일용 셰이더. BossSwordTrail 이 만드는 리본 메시에 쓴다.
// UV0.x = 생성 후 지난 시간 비율 (0 = 방금, 1 = 사라짐), UV0.y = 검 위치 (0 = 손잡이 쪽, 1 = 칼끝)
// UV1.x = 궤적을 따라 고정된 노이즈 좌표 (휘두를 때마다 시작값이 바뀐다)
// 검붉은 몸통 + 칼끝 쪽 얇은 흰 테두리 선, 시간이 지나면 결 노이즈를 따라 붉은 조각으로 흩어지며 사라진다.
// 칼에서 멀어진 꼬리 쪽일수록 투명하고, 공격이 끝나면 _Fade 로 전체가 짧게 흐려진다.
Shader "Boss/SwordTrail"
{
    Properties
    {
        [HDR] _BodyColor("Body Color", Color) = (0.12, 0.0, 0.006, 1)
        [HDR] _CoreColor("Core Color", Color) = (0.42, 0.01, 0.025, 1)
        [HDR] _RimColor("Rim Color", Color) = (2.0, 1.5, 1.5, 1)
        _RimWidth("Rim Width", Range(0.005, 0.3)) = 0.035
        _RimLife("Rim Life", Range(0.05, 1)) = 0.6
        _InnerFade("Inner Fade", Range(0.01, 1)) = 0.8
        _StreakScale("Streak Scale (Arc, Blade)", Vector) = (3, 22, 0, 0)
        _StreakContrast("Streak Contrast (Min, Max)", Vector) = (0.2, 0.8, 0, 0)
        _BreakStart("Break Start", Range(0, 1)) = 0.25
        _BreakSoftness("Break Softness", Range(0.01, 0.5)) = 0.08
        _Opacity("Opacity", Range(0, 2)) = 1.4
        _TailFade("Tail Fade (칼에서 멀수록 투명)", Range(0, 1)) = 0.6
        _Fade("Fade (공격이 끝날 때 스크립트가 바꾼다)", Range(0, 1)) = 1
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
            Name "SwordTrail"
            Tags { "LightMode" = "UniversalForward" }

            // 몸통은 알파 블렌딩, 테두리 선은 더하기처럼 보이도록 미리 곱한 알파를 쓴다
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BodyColor;
                half4 _CoreColor;
                half4 _RimColor;
                half _RimWidth;
                half _RimLife;
                half _InnerFade;
                float4 _StreakScale;
                float4 _StreakContrast;
                half _BreakStart;
                half _BreakSoftness;
                half _Opacity;
                half _TailFade;
                half _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 noiseUv : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float noiseX : TEXCOORD1;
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

            // 검 궤적 방향으로 길게 늘어진 결 노이즈. x 는 궤적에 고정된 값이라 조각이 제자리에서 흩어진다
            float StreakNoise(float2 uv)
            {
                float2 p = uv * _StreakScale.xy;
                float n = ValueNoise(p) * 0.6;
                n += ValueNoise(p * float2(2.1, 2.3) + 17.0) * 0.3;
                n += ValueNoise(p * float2(4.3, 4.7) + 41.0) * 0.1;

                // 결이 또렷하게 보이도록 대비를 높인다
                return smoothstep(_StreakContrast.x, _StreakContrast.y, n);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.noiseX = input.noiseUv.x;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float age = saturate(input.uv.x);
                float blade = saturate(input.uv.y);
                float noise = StreakNoise(float2(input.noiseX, blade));

                // 손잡이 쪽은 옅고 칼끝 쪽으로 갈수록 진해진다
                float bladeMask = smoothstep(0.0, _InnerFade, blade);

                // 시간이 지나면 노이즈 낮은 곳부터 깎여 붉은 조각만 남는다
                float erode = saturate((age - _BreakStart) / max(1.0 - _BreakStart, 0.001));
                float pieces = smoothstep(erode, erode + _BreakSoftness, noise * 0.85 + blade * 0.15);

                float body = bladeMask * lerp(0.35, 1.0, noise) * pieces * (1.0 - age * age);
                half3 bodyColor = lerp(_BodyColor.rgb, _CoreColor.rgb, saturate(blade * blade * noise * 1.6));

                // 칼끝 바깥쪽의 얇은 흰 테두리 선. 처음에만 보이고 금방 사라진다
                float rimShape = smoothstep(1.0 - _RimWidth, 1.0 - _RimWidth * 0.3, blade);
                float rim = rimShape * (1.0 - smoothstep(0.0, _RimLife, age));

                // 지금 칼이 있는 쪽(age 0)은 그대로, 칼에서 멀어진 꼬리 쪽으로 갈수록 투명해진다
                float tail = lerp(1.0, 1.0 - age, _TailFade) * _Fade;
                rim *= tail;

                float alpha = saturate(body * _Opacity) * tail;
                half3 color = bodyColor * alpha + _RimColor.rgb * rim;

                return half4(color, saturate(alpha + rim * 0.5));
            }
            ENDHLSL
        }
    }
}
