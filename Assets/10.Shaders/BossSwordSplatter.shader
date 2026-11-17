// 보스 검을 휘두를 때 칼날에서 튀는 검붉은 조각(먹물·핏방울 느낌)과 불씨용 파티클 셰이더.
// 텍스처 없이 가장자리가 울퉁불퉁한 둥근 방울을 만든다. 색·알파는 파티클 정점 색을 쓴다.
// 정점 색이 밝으면 빛나는 불씨, 어두우면 배경을 덮는 검붉은 방울로 보인다.
// 파티클 렌더러의 Custom Vertex Streams 를 Position, Color, UV, StableRandom.x 순서로 켜야 한다.
Shader "Boss/SwordSplatter"
{
    Properties
    {
        _Softness("Edge Softness", Range(0.01, 0.5)) = 0.12
        _Roughness("Edge Roughness", Range(0, 0.6)) = 0.35
        _GlowBoost("Bright Particle Glow", Range(1, 8)) = 3
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "SwordSplatter"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Softness;
                half _Roughness;
                half _GlowBoost;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float seed : TEXCOORD1;
                half4 color : COLOR;
            };

            float Hash(float n)
            {
                return frac(sin(n) * 43758.5453);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv.xy;
                // 파티클마다 모양이 다르도록 Custom Vertex Streams 의 StableRandom.x (TEXCOORD0.z) 를 씨앗으로 쓴다
                output.seed = input.uv.z * 100.0;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float angle = atan2(p.y, p.x);

                // 각도에 따라 반지름을 흔들어 가장자리를 울퉁불퉁하게 만든다
                float wobble = sin(angle * 3.0 + Hash(input.seed) * 6.28) * 0.5
                    + sin(angle * 5.0 + Hash(input.seed + 1.7) * 6.28) * 0.3
                    + sin(angle * 9.0 + Hash(input.seed + 3.1) * 6.28) * 0.2;
                float radius = 1.0 - _Roughness * 0.5 + wobble * _Roughness * 0.5;

                float distance = length(p);
                float shape = 1.0 - smoothstep(radius - _Softness, radius, distance);

                // 밝은 파티클(불씨)은 가운데를 더 빛나게 한다
                half brightness = max(input.color.r, max(input.color.g, input.color.b));
                half glow = lerp(1.0, _GlowBoost, saturate(brightness * 1.5 - 0.5)) * (1.0 - distance * 0.5);

                float alpha = shape * input.color.a;
                return half4(input.color.rgb * glow * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
