// 패링 순간 화면을 가로지르는 가는 빛줄기. 가로로 긴 Billboard 파티클에 쓴다.
// 세로(UV.y) 가운데만 가는 심이 서고, 가로(UV.x) 양끝으로 갈수록 사라진다. 색과 투명도는 파티클 색을 따른다.
Shader "Melkidu/Player/FlareStreak"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (2, 2, 2, 1)
        _WidthSharpness ("Width Sharpness", Float) = 6
        _LengthFalloff ("Length Falloff", Float) = 1.5
        _Intensity ("Intensity", Float) = 2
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
            Name "FlareStreak"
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
                float _WidthSharpness;
                float _LengthFalloff;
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

            half4 frag(Varyings input) : SV_Target
            {
                float across = pow(saturate(1.0 - abs(input.uv.y * 2.0 - 1.0)), _WidthSharpness);
                float along = pow(saturate(1.0 - abs(input.uv.x * 2.0 - 1.0)), _LengthFalloff);
                float strength = across * along * input.color.a * _Intensity;

                half3 color = lerp(input.color.rgb, _CoreColor.rgb, across) * strength;
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
