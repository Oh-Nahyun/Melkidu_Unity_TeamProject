Shader "Melkidu/VFX/SlashArc"
{
    Properties
    {
        [HDR] _InnerColor ("Inner Color", Color) = (0.35, 0.45, 0.55, 1)
        [HDR] _OuterColor ("Outer Color", Color) = (0.85, 0.95, 1.1, 1)
        [HDR] _RimColor ("Rim Color", Color) = (2.2, 2.5, 3.0, 1)
        _BodyOpacity ("Body Opacity", Range(0, 1)) = 0.3
        _OpacityPower ("Opacity Power (Inner To Outer)", Range(0.5, 8)) = 2.5
        _ColorPower ("Color Power (Inner To Outer)", Range(0.5, 8)) = 1.5
        _RimWidth ("Rim Width", Range(0.005, 0.3)) = 0.06
        _RimSharpness ("Rim Sharpness", Range(0.5, 8)) = 3
        _HeadGlow ("Head Glow", Range(0, 4)) = 1.2
        _TailPower ("Tail Fade Power", Range(0.2, 6)) = 1.5
        _StreakScale ("Streak Density", Float) = 60
        _StreakStretch ("Streak Stretch", Float) = 1.5
        _StreakStrength ("Streak Strength", Range(0, 1)) = 0.6
        _StreakSpeed ("Streak Speed", Float) = 2
        _MistScale ("Mist Scale", Float) = 5
        _MistStrength ("Mist Strength", Range(0, 1)) = 0.6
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
            Name "SlashArc"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _InnerColor;
                half4 _OuterColor;
                half4 _RimColor;
                half _BodyOpacity;
                half _OpacityPower;
                half _ColorPower;
                half _RimWidth;
                half _RimSharpness;
                half _HeadGlow;
                half _TailPower;
                float _StreakScale;
                float _StreakStretch;
                half _StreakStrength;
                float _StreakSpeed;
                float _MistScale;
                half _MistStrength;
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

                float streakFine = ValueNoise(float2(v * _StreakScale, u * _StreakStretch - _Time.y * _StreakSpeed));
                float streakWide = ValueNoise(float2(v * _StreakScale * 0.35 + 17.0, u * _StreakStretch * 0.5));
                float streak = lerp(1.0, streakFine * 0.7 + streakWide * 0.6, _StreakStrength);

                float lengthFade = pow(1.0 - u, _TailPower);
                float headBoost = 1.0 + _HeadGlow * pow(1.0 - u, 6.0);

                float2 mistUV = float2(v * _MistScale + u * 2.0, u * _MistScale * 1.5 - _Time.y * 0.8);
                float mist = ValueNoise(mistUV) * 0.65 + ValueNoise(mistUV * 2.7 + 9.1) * 0.35;
                float mistMask = lerp(1.0, saturate(mist * 1.8 - 0.2), _MistStrength * (1.0 - v * 0.6));

                float body = pow(v, _OpacityPower) * _BodyOpacity * streak * mistMask;
                float alpha = saturate(body * lengthFade * input.color.a);
                half3 bodyColor = lerp(_InnerColor.rgb, _OuterColor.rgb, pow(v, _ColorPower));

                float rim = pow(saturate(1.0 - (1.0 - v) / _RimWidth), _RimSharpness);
                half3 rimColor = _RimColor.rgb * rim * lengthFade * headBoost * input.color.a * lerp(1.0, streakWide + 0.4, 0.4);

                return half4(bodyColor * alpha * headBoost + rimColor, alpha);
            }
            ENDHLSL
        }
    }
}
