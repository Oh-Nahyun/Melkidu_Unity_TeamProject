Shader "Melkidu/VFX/SlashDistortion"
{
    Properties
    {
        _Strength ("Strength", Range(0, 0.2)) = 0.07
        _DetailStrength ("Detail Strength", Range(0, 0.1)) = 0.012
        _NoiseScale ("Ripple Scale (Across)", Float) = 2
        _NoiseStretch ("Ripple Stretch (Along)", Float) = 1.2
        _NoiseSpeed ("Ripple Speed", Float) = 1.2
        _DetailScale ("Detail Scale", Float) = 9
        _InnerFade ("Inner Fade", Range(0.01, 1)) = 0.15
        _OuterFade ("Outer Fade", Range(0.01, 1)) = 0.1
        _TailPower ("Tail Fade Power", Range(0.2, 6)) = 0.9
        _HeadSoftness ("Head Softness", Range(0.001, 0.3)) = 0.05
        _Opacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-1"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SlashDistortion"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "SlashNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
                half _DetailStrength;
                float _NoiseScale;
                float _NoiseStretch;
                float _NoiseSpeed;
                float _DetailScale;
                half _InnerFade;
                half _OuterFade;
                half _TailPower;
                half _HeadSoftness;
                half _Opacity;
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
                float u = saturate(input.uv.x);
                float v = saturate(input.uv.y);
                float time = _Time.y;

                float lengthFade = pow(saturate(1.0 - u), _TailPower) * smoothstep(0.0, _HeadSoftness, u);
                float mask = smoothstep(0.0, _InnerFade, v) * smoothstep(1.0, 1.0 - _OuterFade, v) * lengthFade * input.color.a;

                float2 rippleUV = float2(u * _NoiseStretch - time * _NoiseSpeed, v * _NoiseScale);
                float2 ripple = float2(SlashFbm(rippleUV), SlashFbm(rippleUV + 13.7)) * 2.0;

                float2 detailUV = float2(u * _DetailScale * 0.6 - time * _NoiseSpeed * 2.0, v * _DetailScale);
                float2 detail = float2(SlashGradientNoise(detailUV), SlashGradientNoise(detailUV + 5.3)) * 2.0;

                float2 offset = (ripple * _Strength + detail * _DetailStrength) * mask;

                float2 screenUV = input.positionCS.xy / _ScaledScreenParams.xy;
                half3 sceneColor = SampleSceneColor(screenUV + offset);

                return half4(sceneColor, saturate(mask * 4.0) * _Opacity);
            }
            ENDHLSL
        }
    }
}
