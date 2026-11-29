// 보스 몸 전체를 감싸는 붉은 기운 셰이더. 몸 렌더러에 덧그리기 머티리얼로 잠깐 붙는다 (BossRageAura).
// 몸을 법선 방향으로 살짝 부풀린 껍질을 덧셈으로 그려, 윤곽 밖으로 번지는 붉은빛을 만든다.
// 위로 흘러가는 노이즈로 빛이 일렁이고, 세기(_AuraAmount)는 BossRageAura 가 맥동에 맞춰 바꾼다.
Shader "Boss/RageAura"
{
    Properties
    {
        [HDR] _AuraColor("Aura Color", Color) = (4, 0.3, 0.12, 1)
        _AuraAmount("Aura Amount", Range(0, 1)) = 0
        _RimPower("Rim Power", Range(0.5, 8)) = 2
        _Fill("Body Fill", Range(0, 1)) = 0.12
        _Expand("Shell Expand (m)", Range(0, 0.1)) = 0.025
        _NoiseScale("Noise Scale", Range(0.5, 10)) = 3
        _NoiseSpeed("Noise Rise Speed", Range(0, 5)) = 1.6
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
            Name "RageAura"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _AuraColor;
                half _AuraAmount;
                half _RimPower;
                half _Fill;
                float _Expand;
                float _NoiseScale;
                float _NoiseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                return lerp(
                    lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), u.x),
                         lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), u.x), u.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), u.x),
                         lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), u.x), u.y),
                    u.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                // 기운이 셀수록 껍질을 조금 더 부풀린다
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + normalWS * (_Expand * _AuraAmount);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = normalize(input.viewDirWS);
                half rim = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);

                // 아래에서 위로 흘러가는 일렁임 (두 겹)
                float3 flow = input.positionWS * _NoiseScale - float3(0, _Time.y * _NoiseSpeed, 0);
                half noise = ValueNoise(flow) * 0.65 + ValueNoise(flow * 2.3 + 11.0) * 0.35;

                half strength = (rim * lerp(0.5h, 1.4h, noise) + _Fill * noise) * _AuraAmount;
                return half4(_AuraColor.rgb * strength, 1.0h);
            }
            ENDHLSL
        }
    }
}
