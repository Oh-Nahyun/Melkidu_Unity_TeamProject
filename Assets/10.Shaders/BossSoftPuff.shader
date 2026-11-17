// 보스 폭발용 연기·섬광 파티클 셰이더. 텍스처 없이 가장자리가 뭉게뭉게한 둥근 연기 덩어리를 만든다.
// 색·알파는 파티클 정점 색을 쓴다. 밝은 색이면 빛나는 섬광, 어두운 색이면 배경을 덮는 연기로 보인다.
// 파티클 렌더러의 Custom Vertex Streams 를 Position, Color, UV, StableRandom.x 순서로 켜야 한다.
Shader "Boss/SoftPuff"
{
    Properties
    {
        _NoiseScale("Noise Scale", Range(1, 12)) = 4
        _Softness("Edge Softness", Range(0.05, 1)) = 0.55
        _Breakup("Noise Breakup", Range(0, 1)) = 0.6
        _GlowBoost("Bright Particle Glow", Range(1, 8)) = 2.5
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
            Name "SoftPuff"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _NoiseScale;
                half _Softness;
                half _Breakup;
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
                n += ValueNoise(p * 4.01 + 41.0) * 0.15;
                return n;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv.xy;
                output.seed = input.uv.z * 100.0;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float distance = length(p);

                // 파티클마다 다른 뭉게구름 무늬
                float noise = Fbm(input.uv * _NoiseScale + input.seed);

                // 가운데는 진하고 가장자리로 갈수록 노이즈를 따라 흩어진다
                float radial = 1.0 - smoothstep(1.0 - _Softness, 1.0, distance + (noise - 0.5) * _Breakup);
                float shape = radial * lerp(1.0 - _Breakup * 0.5, 1.0, noise);

                half brightness = max(input.color.r, max(input.color.g, input.color.b));
                half glow = lerp(1.0, _GlowBoost, saturate(brightness * 1.5 - 0.5)) * (1.0 - distance * 0.4);

                float alpha = saturate(shape) * input.color.a;
                return half4(input.color.rgb * glow * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
