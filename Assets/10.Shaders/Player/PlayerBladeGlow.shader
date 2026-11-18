// 분노 모드 칼날 발광. 칼날 메시 위에 덧그려 진홍으로 달아오르게 하고,
// 칼날 길이 방향(오브젝트 Y)으로 빛 띠가 가끔 훑고 지나가게 한다.
// 강도(_Intensity)는 PlayerRageVisual이 MaterialPropertyBlock으로 넣는다.
Shader "Melkidu/Player/BladeGlow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (1.0, 0.06, 0.04, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (1.0, 0.55, 0.5, 1)
        _BaseGlow ("Base Glow", Range(0, 1)) = 0.35
        _EdgePower ("Edge Power", Float) = 2.5
        _Intensity ("Intensity", Float) = 0
        _GlintMinY ("Glint Min Y", Float) = -0.2
        _GlintMaxY ("Glint Max Y", Float) = 0.55
        _GlintWidth ("Glint Width", Float) = 0.05
        _GlintSpeed ("Glint Speed (회/초)", Float) = 0.45
        _GlintTravel ("Glint Travel Ratio", Range(0.1, 1)) = 0.35
        _GlintStrength ("Glint Strength", Float) = 3
        _Inflate ("Inflate", Float) = 0.0015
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
            Name "BladeGlow"
            Tags { "LightMode" = "MelkiduRageOverlay" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half4 _EdgeColor;
                float _BaseGlow;
                float _EdgePower;
                float _Intensity;
                float _GlintMinY;
                float _GlintMaxY;
                float _GlintWidth;
                float _GlintSpeed;
                float _GlintTravel;
                float _GlintStrength;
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
                float heightOS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionOS = input.positionOS.xyz + input.normalOS * _Inflate;
                float3 positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                output.heightOS = input.positionOS.y;
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);
                float edge = pow(saturate(1.0 - abs(dot(normalWS, viewDirWS))), _EdgePower);

                // 한 주기 중 _GlintTravel 비율 동안만 손잡이에서 칼끝으로 훑는다
                float cycle = frac(_Time.y * _GlintSpeed);
                float travel = saturate(cycle / _GlintTravel);
                float glintY = lerp(_GlintMinY, _GlintMaxY, travel);
                float glintVisible = step(cycle, _GlintTravel);
                float glintOffset = (input.heightOS - glintY) / _GlintWidth;
                float glint = exp(-glintOffset * glintOffset) * glintVisible;

                half3 color = _GlowColor.rgb * (_BaseGlow + edge) + _EdgeColor.rgb * (edge * edge + glint * _GlintStrength);
                color *= _Intensity;
                color = MixFogColor(color, half3(0, 0, 0), input.fogCoord);
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
