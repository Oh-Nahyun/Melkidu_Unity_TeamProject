// 일반 몬스터의 몸을 잠깐 번쩍이게 하는 덧그리기 셰이더. 피격(흰빛)과 넉백(붉은빛)에 같이 쓴다.
// 몸 렌더러에 두 번째 머티리얼로 잠깐 붙어, 같은 메시를 한 번 더 덧셈으로 그린다. 가장자리(림)일수록 밝다.
// 색(_FlashColor)·채움(_Fill)·세기(_FlashAmount)는 NormalMonsterBodyFlash가 MaterialPropertyBlock으로 바꾼다.
Shader "NormalMonster/BodyFlash"
{
    Properties
    {
        [HDR] _FlashColor("Flash Color", Color) = (3, 0.25, 0.08, 1)
        _FlashAmount("Flash Amount", Range(0, 1)) = 0
        _RimPower("Rim Power", Range(0.5, 8)) = 2.5
        _Fill("Body Fill", Range(0, 1)) = 0.3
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
            Name "BodyFlash"
            Tags { "LightMode" = "UniversalForward" }

            // 몸이 먼저 그린 깊이와 같은 면에만 덧그린다.
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FlashColor;
                half _FlashAmount;
                half _RimPower;
                half _Fill;
            CBUFFER_END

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
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionInputs.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = normalize(input.viewDirWS);
                half rim = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half strength = (rim + _Fill) * _FlashAmount;
                return half4(_FlashColor.rgb * strength, 1.0h);
            }
            ENDHLSL
        }
    }
}
