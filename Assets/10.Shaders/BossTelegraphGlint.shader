// 보스 빨강 예고(패링 가능 공격)의 칼날 섬광 셰이더. 카메라를 향하는 사각형(UV 0~1)에 쓴다.
// _Mode 0 = 칼날 : UV.y 가 칼 방향(0 = 손잡이 쪽, 1 = 칼끝 쪽), UV.x 가 폭 방향.
//          _Progress 위치의 날카로운 빛이 손잡이에서 칼끝으로 칼날을 타고 지나가며 뒤로 짧은 잔광을 남긴다.
//          _BladeMargin 은 사각형 양 끝에서 칼날 밖으로 남겨 둔 여백 비율이다.
// _Mode 1 = 칼끝 : 가는 가로 빛줄기와 짧은 세로 빛줄기가 엇갈린 날카로운 십자 섬광.
// 가운데는 하얗게 타고 바깥은 검붉게 번진다. 더하기 블렌딩이라 _Fade 로 밝기를 줄여 사라지게 한다.
Shader "Boss/TelegraphGlint"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (2.4, 0.1, 0.06, 1)
        _Mode("Mode (0 = Blade, 1 = Tip)", Float) = 0
        _Progress("Sweep Progress", Range(0, 1)) = 0
        _Afterglow("Afterglow", Range(0, 1)) = 0
        _Fade("Fade", Range(0, 1)) = 1
        _BladeMargin("Blade Margin", Range(0, 0.4)) = 0.1
        _CoreSharpness("Core Sharpness", Range(10, 2000)) = 600
        _TailLength("Tail Length", Range(0.02, 1)) = 0.12
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "TelegraphGlint"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Mode;
                half _Progress;
                half _Afterglow;
                half _Fade;
                half _BladeMargin;
                half _CoreSharpness;
                half _TailLength;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // x = 검붉은 빛, y = 하얗게 타는 심
            float2 BladeShade(float2 uv)
            {
                float across = abs(uv.x * 2.0 - 1.0);
                float along = (uv.y - _BladeMargin) / max(1.0 - _BladeMargin * 2.0, 0.001);

                // 칼날 밖으로 살짝만 번지게, 양 끝을 부드럽게 자른다
                float bladeMask = smoothstep(-0.06, 0.02, along) * (1.0 - smoothstep(0.98, 1.06, along));

                float core = exp(-across * across * _CoreSharpness);
                float halo = exp(-across * across * _CoreSharpness * 0.04);

                // 앞쪽은 날카롭게, 뒤쪽은 짧은 잔광으로 끌리는 빛
                float distanceBehind = _Progress - along;
                float sweep = (distanceBehind >= 0.0)
                    ? exp(-distanceBehind / _TailLength)
                    : exp(distanceBehind / 0.025);

                // 강철 날에 빛이 스치듯 가는 심만 밝히고, 번짐은 지나가는 빛 둘레에만 살짝 둔다
                float head = exp(-distanceBehind * distanceBehind / 0.004);
                float glow = (sweep * core + head * halo * 0.25 + _Afterglow * core * 0.4) * bladeMask;
                float hot = head * core * bladeMask;

                return float2(glow, hot);
            }

            float2 TipShade(float2 uv)
            {
                float2 p = uv * 2.0 - 1.0;
                float r2 = dot(p, p);

                float horizontal = exp(-abs(p.y) * 70.0) * pow(saturate(1.0 - abs(p.x)), 3.0);
                float vertical = exp(-abs(p.x) * 90.0) * pow(saturate(1.0 - abs(p.y)), 4.0) * 0.6;
                float bloom = exp(-r2 / 0.02) * 0.5;

                float glow = horizontal + vertical + bloom;
                float hot = exp(-r2 / 0.0015) + horizontal * exp(-abs(p.x) * 4.0) * 0.5;

                return float2(glow, hot);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 shade = (_Mode < 0.5) ? BladeShade(input.uv) : TipShade(input.uv);

                half3 color = _Color.rgb * shade.x + half3(1.0, 0.85, 0.8) * shade.y * 2.0;

                return half4(color * _Fade, 0.0);
            }
            ENDHLSL
        }
    }
}
