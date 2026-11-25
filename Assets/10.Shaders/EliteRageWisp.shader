// 격노 오라 불길 혀 파티클. 불꽃 조각 플립북(Hun0FX Tx_Fire_directional_13, 2x4)의 알파로 모양을 잡고 색은 직접 입힌다.
// Stretched Billboard로 그리면 텍스처의 가로(불길이 흐르는 쪽)가 파티클이 움직이는 방향으로 늘어난다.
// 밝은 하늘 위에서 분홍으로 번지지 않게 미리 곱한 알파로 뒤 배경을 조금 가린다.
Shader "Melkidu/VFX/EliteRageWisp"
{
    Properties
    {
        _MainTex ("Flipbook (Alpha)", 2D) = "white" {}
        [HDR] _CoreColor ("Core Color", Color) = (3, 0.9, 0.25, 1)
        [HDR] _MidColor ("Mid Color", Color) = (1.8, 0.06, 0.02, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (0.25, 0, 0.01, 1)
        _Opacity ("Opacity", Range(0, 2)) = 1
        _Cover ("Cover (뒤 배경을 가리는 정도)", Range(0, 1)) = 0.6
        [Toggle] _FlipX ("Flip Flow Direction", Float) = 0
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
            Name "RageWisp"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _CoreColor;
                half4 _MidColor;
                half4 _EdgeColor;
                half _Opacity;
                half _Cover;
                half _FlipX;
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
                // 칸 안에서 가로만 뒤집는다 (2열이므로 칸 너비 0.5)
                float2 uv = input.uv;
                if (_FlipX > 0.5)
                {
                    float cellStart = floor(uv.x * 2.0) * 0.5;
                    uv.x = cellStart + (0.5 - (uv.x - cellStart));
                }

                half shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;

                // 파티클 색 알파가 낮아질수록 얇은 가장자리부터 사라진다
                half life = input.color.a;
                half mask = saturate((shape - (1.0 - life)) / max(life, 0.001));
                if (mask <= 0.0)
                {
                    discard;
                }

                // 가장자리는 어둡게, 안쪽은 붉게. 파티클 색 G(갓 생긴 불길일수록 큼)만큼 안쪽이 주황으로 달아오른다.
                half3 color = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.6, shape));
                half heat = smoothstep(0.75, 1.0, shape) * smoothstep(0.5, 1.0, input.color.g);
                color = lerp(color, _CoreColor.rgb, heat);

                half alpha = mask * _Opacity;
                return half4(color * alpha, saturate(alpha * _Cover));
            }
            ENDHLSL
        }
    }
}
