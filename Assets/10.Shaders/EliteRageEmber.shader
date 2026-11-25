// 격노 오라 불티 파티클. 가운데가 하얗게 달아오른 부드러운 점이며, Stretched Billboard로 늘이면 불티 줄기가 된다.
Shader "Melkidu/VFX/EliteRageEmber"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (5, 2.2, 0.8, 1)
        [HDR] _GlowColor ("Glow Color", Color) = (3, 0.3, 0.06, 1)
        _CoreSize ("Core Size", Range(0.05, 1)) = 0.3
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
            Name "RageEmber"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _GlowColor;
                half _CoreSize;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float fromCenter = length(input.uv * 2.0 - 1.0);
                half glow = saturate(1.0 - fromCenter);
                glow *= glow;
                half core = saturate(1.0 - fromCenter / _CoreSize);

                half3 color = _GlowColor.rgb * glow + _CoreColor.rgb * core;
                return half4(color * input.color.rgb * input.color.a, 1.0);
            }
            ENDHLSL
        }
    }
}
