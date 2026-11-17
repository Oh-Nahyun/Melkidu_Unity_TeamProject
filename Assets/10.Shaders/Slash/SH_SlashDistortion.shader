Shader "Melkidu/VFX/SlashDistortion"
{
    Properties
    {
        _Strength ("Strength", Range(0, 0.1)) = 0.025
        _NoiseScale ("Noise Scale", Float) = 12
        _NoiseStretch ("Noise Stretch", Float) = 3
        _NoiseSpeed ("Noise Speed", Float) = 3
        _EdgePower ("Edge Focus", Range(0.2, 6)) = 1.5
        _InnerFade ("Inner Fade", Range(0.01, 1)) = 0.25
        _TailPower ("Tail Fade Power", Range(0.2, 6)) = 1.2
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

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
                float _NoiseScale;
                float _NoiseStretch;
                float _NoiseSpeed;
                half _EdgePower;
                half _InnerFade;
                half _TailPower;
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

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = Hash(i);
                float b = Hash(i + float2(1.0, 0.0));
                float c = Hash(i + float2(0.0, 1.0));
                float d = Hash(i + float2(1.0, 1.0));
                float2 s = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, s.x), lerp(c, d, s.x), s.y);
            }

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

                float mask = pow(v, _EdgePower) * smoothstep(0.0, _InnerFade, v) * pow(1.0 - u, _TailPower) * input.color.a;

                float2 noiseUV = float2(v * _NoiseScale, u * _NoiseStretch - _Time.y * _NoiseSpeed);
                float2 offset = float2(ValueNoise(noiseUV), ValueNoise(noiseUV + 31.7)) - 0.5;
                offset *= 2.0 * _Strength * mask;

                float2 screenUV = input.positionCS.xy / _ScaledScreenParams.xy;
                half3 sceneColor = SampleSceneColor(screenUV + offset);

                return half4(sceneColor, saturate(mask * 3.0) * _Opacity);
            }
            ENDHLSL
        }
    }
}
