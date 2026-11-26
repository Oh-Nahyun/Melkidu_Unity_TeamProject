// 쌍검 스킬 타격 직선 슬래시. 파티클 사각형 판(UV x: 길이, y: 굵기)에 끝이 바늘처럼 가늘어지는 빛의 선을 그린다.
// - 굵기 곡선: 가운데가 가장 굵고 양 끝으로 갈수록 0이 된다 (_TaperPower)
// - 색: 선 중심은 흰빛 심지(_CoreColor), 바깥으로 진홍 빛(_GlowColor) → 검붉은 번짐(_OuterColor)이 퍼진다. HDR 값이라 Bloom으로 번진다
// - 한쪽 가장자리(판의 위쪽)에만 길이 방향 노이즈로 옅은 검붉은 연기 결을 얹는다 (_SmokeAmount).
//   바깥 번짐과 연기 결은 선 바로 위아래에만 얇게 남도록 빛 번짐 폭(_GlowWidth)을 기준으로 퍼진다 (_OuterWidthScale)
// - 길이가 늘고 굵기가 줄며 사라지는 움직임은 파티클의 크기·색 곡선이 맡는다 (정점 색의 알파로 흐려진다)
// 가산 블렌딩(Blend One One)이라 어두운 배경 위에서 빛만 더해진다
Shader "Melkidu/Player/HitSlash"
{
    Properties
    {
        [HDR] _CoreColor ("Core (White Hot)", Color) = (4.0, 3.0, 3.0, 1)
        [HDR] _GlowColor ("Glow (Crimson)", Color) = (2.5, 0.12, 0.08, 1)
        [HDR] _OuterColor ("Outer (Dark Red)", Color) = (0.35, 0.01, 0.02, 1)
        _CoreWidth ("Core Half Width At Center", Range(0.01, 1)) = 0.18
        _GlowWidth ("Glow Falloff", Range(0.01, 1)) = 0.22
        _OuterWidthScale ("Outer Haze Width (x Glow)", Range(1, 4)) = 1.5
        _TaperPower ("Taper Power (Higher = Sharper Tips)", Range(0.2, 4)) = 1.2
        _SmokeAmount ("Smoke Wisps", Range(0, 2)) = 0.6
        _SmokeScale ("Smoke Noise Scale", Range(1, 40)) = 9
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
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define EDGE_FADE_START 0.85
            #define MIN_FALLOFF 0.001
            #define SMOKE_INNER 0.6   // 연기 결이 시작되는 거리 (x 빛 번짐 폭)
            #define SMOKE_OUTER 2.5   // 연기 결이 끝나는 거리 (x 빛 번짐 폭)

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _GlowColor;
                half4 _OuterColor;
                float _CoreWidth;
                float _GlowWidth;
                float _OuterWidthScale;
                float _TaperPower;
                float _SmokeAmount;
                float _SmokeScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            // 2D 값 노이즈 (0~1)
            float Hash2(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise2(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                float a = Hash2(cell);
                float b = Hash2(cell + float2(1.0, 0.0));
                float c = Hash2(cell + float2(0.0, 1.0));
                float d = Hash2(cell + float2(1.0, 1.0));
                return lerp(lerp(a, b, t.x), lerp(c, d, t.x), t.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // along: 길이 방향 -1~1, across: 굵기 방향 -1~1 (판 가운데가 0)
                float along = input.uv.x * 2.0 - 1.0;
                float across = input.uv.y * 2.0 - 1.0;
                float distance = abs(across);

                // 가운데 1 → 양 끝 0인 굵기 곡선. 이 값으로 심지 폭과 빛 번짐 폭을 함께 줄여 끝이 바늘처럼 가늘어진다
                float profile = pow(saturate(1.0 - along * along), _TaperPower);

                float coreHalfWidth = _CoreWidth * profile;
                half core = (1.0 - smoothstep(coreHalfWidth * 0.35, coreHalfWidth, distance)) * profile;
                half glow = exp(-distance / max(_GlowWidth * profile, MIN_FALLOFF)) * profile;
                half outer = exp(-distance / max(_GlowWidth * _OuterWidthScale * profile, MIN_FALLOFF)) * profile;

                // 판 위쪽에만, 선 바로 바깥에 얇게 붙는 길이 방향 노이즈 연기 결
                float noise = ValueNoise2(float2(input.uv.x * _SmokeScale, input.uv.y * 3.0));
                float smokeInner = _GlowWidth * SMOKE_INNER;
                float smokeOuter = _GlowWidth * SMOKE_OUTER;
                half smokeBand = step(0.0, across) * smoothstep(smokeInner * 0.5, smokeInner, distance) * (1.0 - smoothstep(smokeInner, smokeOuter, distance));
                half smoke = smokeBand * noise * profile * _SmokeAmount;

                half3 color = _CoreColor.rgb * core + _GlowColor.rgb * glow + _OuterColor.rgb * (outer + smoke);

                // 판 테두리에서 빛이 잘려 보이지 않게 가장자리를 부드럽게 끈다
                color *= 1.0 - smoothstep(EDGE_FADE_START, 1.0, distance);

                return half4(color * input.color.rgb * input.color.a, 0.0);
            }
            ENDHLSL
        }
    }
}
