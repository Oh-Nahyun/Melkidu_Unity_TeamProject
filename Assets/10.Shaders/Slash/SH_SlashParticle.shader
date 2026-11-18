Shader "Melkidu/VFX/SlashParticle"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1.2, 1.4, 1.8, 1)
        _Softness ("Softness", Range(0.01, 1)) = 0.6
        _Additive ("Additive", Range(0, 1)) = 1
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
            Name "SlashParticle"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Softness;
                half _Additive;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distanceFromCenter = length(input.uv - 0.5) * 2.0;
                float shape = 1.0 - smoothstep(1.0 - _Softness, 1.0, distanceFromCenter);
                half4 tint = _Color * input.color;
                float alpha = saturate(shape * tint.a);
                half3 rgb = tint.rgb * alpha;

                return half4(rgb, alpha * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
}
