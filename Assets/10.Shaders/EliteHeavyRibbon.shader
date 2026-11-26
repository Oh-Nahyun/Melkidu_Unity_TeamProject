// 엘리트 강 공격 예고의 3D 기운 띠. EliteHeavyRibbons가 만든 휘어진 띠 메시에 흐르는 노이즈로 끊긴 붉은 기운을 그린다.
// UV: x = 띠를 따라 0 → 1, y = 띠 폭 0 → 1. _Age(0 → 1)에 따라 띠가 감기듯 드러났다가 옅은 곳부터 깎여 흩어진다.
// 띠를 옆면으로 볼수록 옅게 해 납작한 판이 드러나지 않게 하고, 몸·바닥과 겹치는 곳은 깊이로 부드럽게 지운다.
// _Age·_Seed는 EliteHeavyRibbons가 MaterialPropertyBlock으로 넣는다.
Shader "Melkidu/VFX/EliteHeavyRibbon"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color (달아오른 속)", Color) = (1.8, 0.05, 0.03, 1)
        [HDR] _MidColor ("Mid Color", Color) = (0.7, 0.012, 0.018, 1)
        [HDR] _EdgeColor ("Edge Color (그을린 가장자리)", Color) = (0.05, 0, 0.003, 1)
        _Opacity ("Opacity", Range(0, 2)) = 0.75
        _Cover ("Cover (뒤 배경을 가리는 정도)", Range(0, 1)) = 0.65

        [Header(Shape)]
        _NoiseScale ("Noise Scale (띠 방향, 폭 방향)", Vector) = (3.6, 1.8, 0, 0)
        _FlowSpeed ("Flow Speed (띠를 따라 흐르는 속도)", Float) = 0.9
        _Warp ("Warp (일렁임)", Range(0, 3)) = 1.5
        _Reveal ("Reveal (감기며 드러나는 빠르기)", Range(1, 6)) = 3
        _ErodeStart ("Erode Start", Range(0, 1)) = 0.16
        _ErodeEnd ("Erode End", Range(0, 1.2)) = 0.8
        _Softness ("Edge Softness", Range(0.01, 0.5)) = 0.32

        [Header(Fade)]
        _EdgeOnFade ("Edge-on Fade (옆면으로 볼 때 지우는 정도)", Range(0, 1)) = 0.25
        _SoftDistance ("Soft Distance (m)", Range(0.01, 2)) = 0.3
        _NearFadeStart ("Near Fade Start (m)", Float) = 0.4
        _NearFadeEnd ("Near Fade End (m)", Float) = 1.6

        [Header(Script)]
        _Age ("Age", Range(0, 1)) = 0.4
        _Seed ("Seed", Float) = 0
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
            Name "HeavyRibbon"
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
                float4 _NoiseScale;
                float _FlowSpeed;
                half _Warp;
                half _Reveal;
                half _ErodeStart;
                half _ErodeEnd;
                half _Softness;
                half _EdgeOnFade;
                float _SoftDistance;
                float _NearFadeStart;
                float _NearFadeEnd;
                half _Age;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float viewDepth : TEXCOORD4;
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
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.screenPos = ComputeScreenPos(positions.positionCS);
                output.viewDepth = -positions.positionVS.z;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float along = input.uv.x;
                float across = input.uv.y;
                float age = saturate(_Age);

                // 띠 양 끝은 가늘게, 폭 가운데가 짙게. 생길 때는 한쪽 끝부터 감기듯 드러난다.
                float taper = smoothstep(0.0, 0.25, along) * smoothstep(1.0, 0.7, along);
                float profile = sin(across * PI);
                float reveal = saturate((age * _Reveal - along) * 4.0 + 1.0);

                float2 seed = float2(_Seed * 7.31, _Seed * 3.17);
                float2 p = float2(along * _NoiseScale.x - _Time.y * _FlowSpeed, across * _NoiseScale.y + _Time.y * 0.25) + seed;
                float warp = Fbm(p);
                float density = Fbm(p * 1.6 + warp * _Warp + seed * 0.5) * profile * taper * reveal * 1.7;

                float erode = lerp(_ErodeStart, _ErodeEnd, age * age);
                float mask = smoothstep(erode, erode + _Softness, density);
                if (mask <= 0.0)
                {
                    discard;
                }

                half3 color = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(erode, erode + 0.35, density));
                half heat = smoothstep(erode + 0.25, erode + 0.6, density) * saturate(1.0 - age * 1.5);
                color = lerp(color, _CoreColor.rgb, heat);

                // 옆면으로 볼수록 옅게: 판의 얇은 단면이 선처럼 보이지 않게 한다.
                float3 viewWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                float facing = abs(dot(normalize(input.normalWS), viewWS));
                float edgeOn = lerp(1.0, smoothstep(0.0, 0.45, facing), _EdgeOnFade);

                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float soft = saturate((sceneDepth - input.viewDepth) / _SoftDistance);
                float nearFade = saturate((input.viewDepth - _NearFadeStart) / max(_NearFadeEnd - _NearFadeStart, 0.001));

                half alpha = mask * _Opacity * edgeOn * soft * nearFade;
                return half4(color * alpha, saturate(alpha * _Cover));
            }
            ENDHLSL
        }
    }
}
