// 엘리트 강 공격 예고 테두리. 몸 실루엣 가장자리만 빛나게 한다(Fresnel).
// 플레이어 쌍검 테두리처럼 후처리 뒤(MelkiduRageOverlay 패스)에 그려 격노 불꽃·블룸에 묻히지 않는 선명한 윤곽이 된다.
// 강도(_Intensity)는 EliteHeavyAura가 MaterialPropertyBlock으로 넣는다.
Shader "Melkidu/VFX/EliteHeavyRim"
{
    Properties
    {
        [HDR] _RimColor ("Rim Color", Color) = (1.0, 0.06, 0.08, 1)
        [HDR] _CoreColor ("Core Color", Color) = (1.0, 0.9, 0.85, 1)
        _RimPower ("Rim Power", Float) = 2
        _CoreSharpness ("Core Sharpness", Float) = 2
        _Intensity ("Intensity", Float) = 0
        _Inflate ("Inflate", Float) = 0.003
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
            Name "EliteHeavyRim"
            Tags { "LightMode" = "MelkiduRageOverlay" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _CoreColor;
                float _RimPower;
                float _CoreSharpness;
                float _Intensity;
                float _Inflate;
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
                float fogCoord : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionOS = input.positionOS.xyz + input.normalOS * _Inflate;
                float3 positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);
                float facing = saturate(dot(normalWS, viewDirWS));

                float rim = pow(1.0 - facing, _RimPower);
                float core = saturate(pow(rim, _CoreSharpness) * 2.0);

                half3 color = lerp(_RimColor.rgb, _CoreColor.rgb, core) * rim * _Intensity;
                color = MixFogColor(color, half3(0, 0, 0), input.fogCoord);
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
