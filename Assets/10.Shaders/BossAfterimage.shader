// 보스 돌진 잔상 셰이더. 몸 안쪽은 반투명한 검은빛, 윤곽(림)은 검붉게 남는 실루엣을 그린다.
// 잔상마다 _Alpha 를 MaterialPropertyBlock 으로 줄여 서서히 사라지게 한다 (BossRushVfx).
// 먼저 깊이만 써 두고 색을 칠해서, 한 잔상 안에서 겹치는 몸 조각(망토·갑옷)이 진하게 겹쳐 보이지 않게 한다.
Shader "Boss/Afterimage"
{
    Properties
    {
        _BodyColor("Body Color", Color) = (0.015, 0.012, 0.016, 0.55)
        _RimColor("Rim Color", Color) = (0.32, 0.03, 0.035, 1)
        _RimPower("Rim Power", Range(0.5, 8)) = 2.2
        _Alpha("Alpha", Range(0, 1)) = 1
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

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BodyColor;
            half4 _RimColor;
            half _RimPower;
            half _Alpha;
        CBUFFER_END
        ENDHLSL

        // 1. 깊이만 쓴다. 색은 쓰지 않는다
        Pass
        {
            Name "AfterimageDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // 2. 앞에서 쓴 깊이와 같은 면만 색을 칠한다
        Pass
        {
            Name "AfterimageColor"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 viewDir = normalize(input.viewDirWS);

                // 화면을 비스듬히 지나는 윤곽일수록 림 색이 진해진다
                half rim = pow(1.0 - saturate(dot(normal, viewDir)), _RimPower);
                half3 color = lerp(_BodyColor.rgb, _RimColor.rgb, rim);
                half alpha = lerp(_BodyColor.a, _RimColor.a, rim) * _Alpha;

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
