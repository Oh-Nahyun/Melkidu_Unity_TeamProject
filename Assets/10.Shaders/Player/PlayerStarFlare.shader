// 패링 순간 타격점의 별 섬광(렌즈 스타). 카메라를 향한 Billboard 파티클에 쓴다.
// 긴 주 광선 4개(X자)와 짧은 보조 광선(0~4개)을 판 안에서 절차적으로 그린다. 광선은 가늘고 끝으로 갈수록 사라진다.
// 가운데는 흰~노란 심, 광선 끝은 주황. 렌즈 효과라 몸 위에도 겹치도록 깊이 테스트를 하지 않는다.
Shader "Melkidu/Player/StarFlare"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (3, 2.6, 1.8, 1)
        [HDR] _TipColor ("Tip Color", Color) = (2, 0.7, 0.2, 1)
        _MainRayAngle ("Main Ray Angle (도)", Float) = 35
        _SecondaryRays ("Secondary Rays", Range(0, 4)) = 2
        _SecondaryLength ("Secondary Length", Range(0, 1)) = 0.5
        _RayWidth ("Ray Width", Range(0.002, 0.1)) = 0.012
        _CoreSize ("Core Size", Range(0.01, 0.5)) = 0.08
        _Intensity ("Intensity", Float) = 1.5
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
            Name "StarFlare"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _TipColor;
                float _MainRayAngle;
                float _SecondaryRays;
                float _SecondaryLength;
                float _RayWidth;
                float _CoreSize;
                float _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            // angleDegrees 방향(양쪽)으로 뻗은 길이 rayLength의 광선 세기
            float Ray(float2 p, float angleDegrees, float rayLength)
            {
                float angleRadians = angleDegrees * PI / 180.0;
                float2 direction = float2(cos(angleRadians), sin(angleRadians));
                float along = abs(dot(p, direction));
                float across = abs(p.x * direction.y - p.y * direction.x);
                float width = _RayWidth * (1.0 - saturate(along / rayLength) * 0.7);
                float falloff = pow(saturate(1.0 - along / rayLength), 1.6);
                return exp(-(across * across) / (width * width)) * falloff;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float radius = length(p);

                float rays = Ray(p, _MainRayAngle, 1.0) + Ray(p, _MainRayAngle + 90.0, 1.0) * 0.85;

                int secondaryCount = (int)round(_SecondaryRays);
                for (int i = 0; i < 4; i++)
                {
                    if (i >= secondaryCount) break;
                    rays += Ray(p, _MainRayAngle + 45.0 + i * 90.0 + (i & 1) * 12.0, _SecondaryLength) * 0.6;
                }

                float core = exp(-(radius * radius) / (_CoreSize * _CoreSize));
                float glow = exp(-radius * 6.0) * 0.35;

                float coreMix = saturate(core + exp(-radius * 3.0));
                half3 color = lerp(_TipColor.rgb, _CoreColor.rgb, coreMix) * (rays + core + glow);
                color *= _Intensity * input.color.a * input.color.rgb;
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
