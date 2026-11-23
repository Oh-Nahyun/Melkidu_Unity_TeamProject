// 타는 풀에서 피어오르는 불씨 파티클용 가산 셰이더.
// 텍스처 없이 가운데가 밝은 둥근 점을 그리고, 파티클 색(정점 색)과 _Color(HDR)를 곱한다.
Shader "Environment/Ember Additive"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (3, 3, 3, 1)
        _Softness ("Softness", Range(0.01, 1)) = 0.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half radius = length(input.uv - 0.5) * 2.0;
                half spot = 1.0 - smoothstep(1.0 - _Softness, 1.0, radius);
                half4 color = input.color * _Color;
                return half4(color.rgb, color.a * spot);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
