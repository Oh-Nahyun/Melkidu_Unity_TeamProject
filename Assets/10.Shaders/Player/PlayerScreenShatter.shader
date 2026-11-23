// 쌍검 스킬 화면 조각. 절단 순간 찍은 스냅샷(_SnapshotTex)을 조각 메시의 UV(= 원래 화면 위치)로 그대로 그린다.
// - 조각의 잘린 가장자리(절단선과의 거리)는 검붉은 심지와 진홍 빛 번짐으로 빛나고, 떨어질수록 식는다 (_Heat)
// - 조각이 기울면 화면 공간의 가상 빛 방향에 따라 밝기가 달라져 두께 있는 판처럼 보인다. 기울지 않은 상태에서는 스냅샷과 똑같다
// - 스냅샷은 후처리 전 HDR 이미지이고, 조각도 후처리 전에 그려 색 보정이 한 번만 적용된다
// 결과는 미리 곱한 알파로 덮는다. 화면 절단 쿼드(Transparent-499) 바로 뒤, 파티클보다 먼저 그린다
Shader "Melkidu/Player/ScreenShatter"
{
    Properties
    {
        [HDR] _EdgeGlowColor ("Edge Glow (Crimson)", Color) = (2.4, 0.1, 0.07, 1)
        _EdgeCoreColor ("Edge Core (Dark Red)", Color) = (0.06, 0.0, 0.005, 1)
        _EdgeWidth ("Edge Core Width", Range(0.0005, 0.02)) = 0.003
        _EdgeGlowWidth ("Edge Glow Falloff", Range(0.001, 0.05)) = 0.01
        _EdgeGlowIntensity ("Edge Glow Intensity", Range(0, 4)) = 1
        _ShadeStrength ("Tilt Shading", Range(0, 2)) = 1
        _FallDarken ("Darken While Falling", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-498"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ScreenShatter"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_LINES 8
            #define NO_EDGE 10000.0

            TEXTURE2D(_SnapshotTex);
            SAMPLER(sampler_SnapshotTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _EdgeGlowColor;
                half4 _EdgeCoreColor;
                float _EdgeWidth;
                float _EdgeGlowWidth;
                float _EdgeGlowIntensity;
                float _ShadeStrength;
                float _FallDarken;
            CBUFFER_END

            // 스크립트가 넣는 값 (머티리얼 인스턴스)
            float4 _Lines[MAX_LINES]; // x, y: 선이 지나는 화면 위치(0~1), z: 각도(라디안, 화면 비율 보정)
            float _LineCount;
            float _Alpha; // 조각 불투명도
            float _Heat;  // 가장자리 온도 (1: 막 잘림, 0: 식음)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalVS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;

                // 조각 면은 카메라를 향한다 (조각 공간 -Z)
                float3 normalWS = TransformObjectToWorldNormal(float3(0.0, 0.0, -1.0));
                output.normalVS = TransformWorldToViewDir(normalWS, true);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_SnapshotTex, sampler_SnapshotTex, input.uv).rgb;

                // 기울기 음영: 화면 왼쪽 위 앞에서 오는 가상 빛. 정면일 때 1이 되도록 나눈다
                float3 normal = normalize(input.normalVS);
                normal = normal.z < 0.0 ? -normal : normal;
                float3 lightDirection = normalize(float3(-0.4, 0.6, 1.0));
                half shade = saturate(dot(normal, lightDirection)) / lightDirection.z;
                color *= lerp(1.0, shade, _ShadeStrength);

                // 떨어지면서 빛을 잃는다
                color *= lerp(1.0, 1.0 - _FallDarken, 1.0 - _Heat);

                // 잘린 가장자리: 조각 UV가 원래 화면 위치이므로 절단선까지의 거리가 곧 가장자리까지의 거리다
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 position = float2(input.uv.x * aspect, input.uv.y);
                float edgeDistance = NO_EDGE;
                int lineCount = (int)_LineCount;

                for (int i = 0; i < MAX_LINES; i++)
                {
                    if (i >= lineCount) break;

                    float4 cut = _Lines[i];
                    float2 origin = float2(cut.x * aspect, cut.y);
                    float2 normal2 = float2(-sin(cut.z), cos(cut.z));
                    edgeDistance = min(edgeDistance, abs(dot(position - origin, normal2)));
                }

                half edgeCore = 1.0 - smoothstep(_EdgeWidth * 0.5, _EdgeWidth, edgeDistance);
                half edgeGlow = exp(-edgeDistance / _EdgeGlowWidth) * _Heat * _EdgeGlowIntensity;
                color = lerp(color, _EdgeCoreColor.rgb, edgeCore);
                color += _EdgeGlowColor.rgb * edgeGlow;

                return half4(color * _Alpha, _Alpha);
            }
            ENDHLSL
        }
    }
}
