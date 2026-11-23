// 쌍검 스킬 분신. 플레이어 메시 스냅샷(BakeMesh)에 입혀 검은 실루엣으로 보이게 한다.
// 몸은 거의 검고, 가장자리(프레넬)는 진홍으로 빛난다. _Dissolve(0~1)가 커지면 노이즈 모양으로 녹아 사라지고,
// 녹는 경계는 주황 불씨처럼 빛난다. 나타날 때는 _Dissolve를 1 → 0으로 줄인다.
// 컷아웃(AlphaTest)이라 정렬 문제가 없고, _Dissolve는 MaterialPropertyBlock으로 분신마다 따로 준다.
Shader "Melkidu/Player/ShadowClone"
{
    Properties
    {
        _BodyColor ("Body Color", Color) = (0.03, 0.005, 0.01, 1)
        [HDR] _RimColor ("Rim Color", Color) = (2.2, 0.12, 0.1, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        [HDR] _EdgeColor ("Dissolve Edge Color", Color) = (3.0, 0.55, 0.12, 1)
        _EdgeWidth ("Dissolve Edge Width", Range(0.01, 0.3)) = 0.08
        _NoiseScale ("Dissolve Noise Scale", Float) = 6
        _Dissolve ("Dissolve", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
            "RenderType" = "TransparentCutout"
        }

        Pass
        {
            Name "ShadowClone"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BodyColor;
                half4 _RimColor;
                half _RimPower;
                half4 _EdgeColor;
                half _EdgeWidth;
                float _NoiseScale;
                half _Dissolve;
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
                float3 noisePosition : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i);
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float x00 = lerp(n000, n100, f.x);
                float x10 = lerp(n010, n110, f.x);
                float x01 = lerp(n001, n101, f.x);
                float x11 = lerp(n011, n111, f.x);
                return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.noisePosition = input.positionOS.xyz * _NoiseScale;
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 녹아 사라짐: 노이즈 값이 _Dissolve보다 작은 곳부터 잘라 낸다
                float noise = ValueNoise3D(input.noisePosition) * 0.65 + ValueNoise3D(input.noisePosition * 2.3) * 0.35;
                clip(noise - _Dissolve);

                float3 normal = normalize(input.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0 - saturate(dot(normal, viewDir)), _RimPower);

                // 녹는 경계 바로 안쪽만 불씨처럼 빛난다 (_Dissolve가 0이면 경계가 없다)
                half edge = (1.0 - saturate((noise - _Dissolve) / _EdgeWidth)) * step(0.001, _Dissolve);

                half3 color = _BodyColor.rgb + _RimColor.rgb * rim + _EdgeColor.rgb * edge;
                color = MixFog(color, input.fogCoord);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
