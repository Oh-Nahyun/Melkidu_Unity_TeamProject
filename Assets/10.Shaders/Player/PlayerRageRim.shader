// 분노 모드 몸 테두리. 원래 재질 위에 한 번 더 그려 실루엣 가장자리만 빛나게 한다(Fresnel).
// 강도(_Intensity)는 PlayerRageVisual이 재질 인스턴스에 넣는다.
Shader "Melkidu/Player/RageRim"
{
    Properties
    {
        [HDR] _RimColor ("Rim Color", Color) = (1.0, 0.08, 0.1, 1)
        [HDR] _CoreColor ("Core Color", Color) = (1.0, 0.82, 0.86, 1)
        _RimPower ("Rim Power", Float) = 3.2
        _CoreSharpness ("Core Sharpness", Float) = 3
        _Intensity ("Intensity", Float) = 0
        _PulseSpeed ("Pulse Speed", Float) = 4
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.2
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
            Name "RageRim"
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
                float _PulseSpeed;
                float _PulseAmount;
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
                float pulse = 1.0 + _PulseAmount * sin(_Time.y * _PulseSpeed);

                half3 color = lerp(_RimColor.rgb, _CoreColor.rgb, core) * rim * _Intensity * pulse;
                color = MixFogColor(color, half3(0, 0, 0), input.fogCoord);
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
