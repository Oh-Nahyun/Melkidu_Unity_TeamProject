// 보스 VFX 의 빛나는 꼬리용 셰이더. TrailRenderer(Texture Mode = Stretch)에 쓴다.
// UV.x = 꼬리 길이 방향 (0 = 지금 위치, 1 = 끝), UV.y = 폭 방향.
// 가운데 얇은 밝은 심과 그 바깥의 진홍 빛이 꼬리 끝으로 갈수록 옅어진다. 정점 색(Color Gradient)을 곱한다.
Shader "Boss/GlowTrail"
{
    Properties
    {
        [HDR] _GlowColor("Glow Color", Color) = (1.6, 0.06, 0.1, 1)
        [HDR] _CoreColor("Core Color", Color) = (2.4, 1.6, 1.6, 1)
        _CoreWidth("Core Width", Range(0.01, 1)) = 0.25
        _TailPower("Tail Fade Power", Range(0.2, 4)) = 1.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GlowTrail"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half4 _CoreColor;
                half _CoreWidth;
                half _TailPower;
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
                float tail = pow(saturate(1.0 - input.uv.x), _TailPower);
                float across = 1.0 - abs(input.uv.y * 2.0 - 1.0);

                float glow = smoothstep(0.0, 1.0, across);
                float core = smoothstep(1.0 - _CoreWidth, 1.0, across);

                float alpha = saturate(glow * tail) * input.color.a;
                half3 color = (_GlowColor.rgb * glow + _CoreColor.rgb * core) * tail * input.color.rgb * input.color.a;

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
