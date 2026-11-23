// 한손검 스킬 내려찍기의 눈가루 분사·서리 줄기. 길게 늘인 파티클(Stretched Billboard)에 그린다.
// 길이 방향(uv.x)으로 가느다란 섬유 결을 노이즈로 만들고, 섬유마다 끝나는 길이를 다르게 해 흩어지는 가루처럼 보이게 한다.
// 알파 블렌딩이라 빛나기보다 하얀 가루가 덮는 느낌이고, 바닥·물체와 닿는 경계는 소프트 파티클로 흐리게 한다.
// 파티클 색의 알파로 사라짐을 조절한다. Custom Vertex Streams에 StableRandom.x를 넣으면 입자마다 결 무늬가 달라진다.
Shader "Melkidu/Player/SnowSpray"
{
    Properties
    {
        _Color ("Color", Color) = (0.92, 0.96, 1.0, 1)
        _ThinColor ("Thin Fiber Color", Color) = (0.62, 0.78, 0.95, 1)
        _Opacity ("Opacity", Range(0, 2)) = 1
        _FiberCount ("Fiber Count (Across)", Float) = 14
        _FiberSharpness ("Fiber Sharpness", Range(0, 1)) = 0.45
        _FiberLengthJitter ("Fiber Length Jitter", Range(0, 1)) = 0.6
        _HeadSoftness ("Head Softness", Range(0.001, 0.5)) = 0.08
        _EdgeSoftness ("Side Edge Softness", Range(0.01, 1)) = 0.35
        _SoftDistance ("Soft Particle Distance", Float) = 0.3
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
            Name "SnowSpray"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _ThinColor;
                half _Opacity;
                float _FiberCount;
                half _FiberSharpness;
                half _FiberLengthJitter;
                half _HeadSoftness;
                half _EdgeSoftness;
                float _SoftDistance;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0; // xy: UV, z: 파티클별 랜덤 시드
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            float Hash11(float p)
            {
                return frac(sin(p * 127.1) * 43758.5453);
            }

            float Noise1(float x)
            {
                float i = floor(x);
                float f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash11(i), Hash11(i + 1.0), f);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.eyeDepth = -positionInputs.positionVS.z;
                output.color = input.color;
                output.uv = input.uv.xyz;
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float along = input.uv.x;  // 0: 꼬리, 1: 머리(진행 방향)
                float across = input.uv.y; // 0~1: 폭
                float seed = input.uv.z * 61.0;

                // 섬유: 폭 방향으로 굵기가 다른 가는 줄 두 겹
                float fiberCoord = across * _FiberCount + seed;
                float fiberA = Noise1(fiberCoord);
                float fiberB = Noise1(fiberCoord * 2.7 + 11.0);
                float fiber = fiberA * 0.65 + fiberB * 0.35;
                fiber = smoothstep(_FiberSharpness, 1.0, fiber);

                // 섬유마다 꼬리 쪽에서 끝나는 길이를 다르게 해 흩어지는 끝을 만든다
                float fiberLength = 1.0 - Noise1(fiberCoord * 1.3 + 37.0) * _FiberLengthJitter;
                half tail = smoothstep(1.0 - fiberLength, 1.0 - fiberLength + 0.25, along);
                half head = smoothstep(1.0, 1.0 - _HeadSoftness, along);

                half side = 1.0 - pow(abs(across * 2.0 - 1.0), 1.0 / max(_EdgeSoftness, 0.01));

                half density = fiber * tail * head * saturate(side);

                // 소프트 파티클: 바닥과 닿는 부분을 흐리게
                float2 screenUv = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUv), _ZBufferParams);
                half soft = saturate((sceneDepth - input.eyeDepth) / max(_SoftDistance, 1e-3));

                half3 color = lerp(_ThinColor.rgb, _Color.rgb, saturate(density * 1.5)) * input.color.rgb;
                half alpha = saturate(density * _Opacity) * soft * input.color.a;
                color = MixFog(color, input.fogCoord);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
