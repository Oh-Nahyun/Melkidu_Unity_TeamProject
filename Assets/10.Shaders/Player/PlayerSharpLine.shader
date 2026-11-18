// 날카로운 빛줄기. 파티클 Trail(Ribbon)·Stretched Billboard에 쓴다.
// 폭 방향(UV.y) 가운데만 아주 가는 흰 심이 서고 바깥으로 짧게 진홍이 번진다. 색과 투명도는 파티클 색을 따른다.
Shader "Melkidu/Player/SharpLine"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (1.0, 0.85, 0.85, 1)
        _Sharpness ("Edge Sharpness", Float) = 3
        _CoreSharpness ("Core Sharpness", Float) = 10
        _Intensity ("Intensity", Float) = 3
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
            Name "SharpLine"
            Tags { "LightMode" = "MelkiduRageOverlay" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                float _Sharpness;
                float _CoreSharpness;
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
                float fogCoord : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float across = 1.0 - abs(input.uv.y * 2.0 - 1.0);
                float body = pow(saturate(across), _Sharpness);
                float core = pow(saturate(across), _CoreSharpness);

                half3 color = lerp(input.color.rgb, _CoreColor.rgb, core) * _Intensity;
                half alpha = body * input.color.a;
                color = MixFogColor(color, half3(0, 0, 0), input.fogCoord);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
