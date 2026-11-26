// 엘리트 강 공격 예고 연기. 몸 표면에서 피어올라 휘감기는 붉은 증기 파티클이다.
// 텍스처 없이 도메인 워핑한 노이즈로 연기 덩어리를 만들고, 나이가 들수록 옅은 가장자리부터 깎여 흩어진다.
// 파티클 정점 스트림: Position, Color, UV(xy) + StableRandomXY(zw), AgePercent(TEXCOORD1.x). EliteHeavyAura 프리팹이 이 순서로 설정한다.
// 몸·바닥과 겹치는 곳은 깊이로 부드럽게 지우고(소프트 파티클), 카메라에 가까우면 옅어진다.
Shader "Melkidu/VFX/EliteHeavySmoke"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color (달아오른 속)", Color) = (2.6, 0.08, 0.04, 1)
        [HDR] _MidColor ("Mid Color", Color) = (1.1, 0.02, 0.02, 1)
        [HDR] _EdgeColor ("Edge Color (그을린 가장자리)", Color) = (0.12, 0.0, 0.005, 1)
        _Opacity ("Opacity", Range(0, 2)) = 1
        _Cover ("Cover (뒤 배경을 가리는 정도)", Range(0, 1)) = 0.55

        [Header(Shape)]
        _NoiseScale ("Noise Scale", Float) = 2.2
        _Warp ("Warp (일렁임)", Range(0, 3)) = 1.6
        _Billow ("Billow Speed (안에서 피어오르는 속도)", Float) = 1.1
        _ErodeStart ("Erode Start (갓 생겼을 때 깎임)", Range(0, 1)) = 0.18
        _ErodeEnd ("Erode End (사라질 때 깎임)", Range(0, 1.2)) = 0.75
        _Softness ("Edge Softness", Range(0.01, 0.5)) = 0.16
        _HeatFade ("Heat Fade (속 불빛이 식는 속도)", Range(0.1, 4)) = 1.5

        [Header(Fade)]
        _SoftDistance ("Soft Particle Distance (m)", Range(0.01, 2)) = 0.35
        _NearFadeStart ("Near Fade Start (m)", Float) = 0.4
        _NearFadeEnd ("Near Fade End (m)", Float) = 1.6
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
            Name "HeavySmoke"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _EdgeColor;
                half _Opacity;
                half _Cover;
                float _NoiseScale;
                half _Warp;
                float _Billow;
                half _ErodeStart;
                half _ErodeEnd;
                half _Softness;
                half _HeatFade;
                float _SoftDistance;
                float _NearFadeStart;
                float _NearFadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;     // xy = UV, zw = StableRandomXY
                float age : TEXCOORD1;     // AgePercent
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float age : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float viewDepth : TEXCOORD3;
            };

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1.0, 0.0));
                float c = Hash(i + float2(0.0, 1.0));
                float d = Hash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return ValueNoise(p) * 0.55 + ValueNoise(p * 2.1 + 13.7) * 0.3 + ValueNoise(p * 4.3 + 37.1) * 0.15;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.screenPos = ComputeScreenPos(positions.positionCS);
                output.viewDepth = -positions.positionVS.z;
                output.color = input.color;
                output.uv = input.uv;
                output.age = input.age;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv.xy;
                float2 seed = input.uv.zw * 61.3;
                float age = saturate(input.age);

                // 덩어리 모양: 둥근 바탕에 일렁이는 노이즈를 곱한다. 나이에 따라 안쪽 무늬가 위로 흐른다.
                float2 centered = uv * 2.0 - 1.0;
                float radial = saturate(1.0 - dot(centered, centered));
                float2 p = uv * _NoiseScale + seed;
                p.y -= age * _Billow;
                float warp = Fbm(p);
                float density = Fbm(p * 1.7 + warp * _Warp + seed * 0.37) * radial * 1.6;

                // 나이가 들수록 옅은 가장자리부터 깎는다. 파티클 색 알파로도 더 깎을 수 있다.
                float erode = lerp(_ErodeStart, _ErodeEnd, age) + (1.0 - input.color.a) * 0.5;
                float mask = smoothstep(erode, erode + _Softness, density);
                if (mask <= 0.0)
                {
                    discard;
                }

                // 가장자리는 그을린 검붉은 색, 짙은 속은 달아올랐다가 나이에 따라 식는다.
                half3 color = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(erode, erode + 0.35, density));
                half heat = smoothstep(erode + 0.25, erode + 0.6, density) * pow(saturate(1.0 - age), _HeatFade);
                color = lerp(color, _CoreColor.rgb, heat);
                color *= input.color.rgb;

                // 소프트 파티클: 뒤 표면과 가까울수록 옅어져 몸·바닥과 겹친 자리가 칼같이 잘리지 않는다.
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float soft = saturate((sceneDepth - input.viewDepth) / _SoftDistance);
                float nearFade = saturate((input.viewDepth - _NearFadeStart) / max(_NearFadeEnd - _NearFadeStart, 0.001));

                half alpha = mask * _Opacity * soft * nearFade;
                return half4(color * alpha, saturate(alpha * _Cover));
            }
            ENDHLSL
        }
    }
}
