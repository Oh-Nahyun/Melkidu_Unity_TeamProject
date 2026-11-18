// 보스 피격 피 방울용 파티클 셰이더. 텍스처 없이 젖은 핏방울처럼 보이게 한다.
// - 모양: 가장자리가 울퉁불퉁한 방울. Stretch 렌더 모드에서는 이동 방향으로 늘어나 끝이 가늘어진다
// - 색: 두꺼운 가운데는 거의 검은 피, 얇은 가장자리는 빛이 비쳐 진홍으로 보인다
// - 광택: 한쪽 위에 작은 젖은 하이라이트
// 색·알파는 파티클 정점 색을 곱한다. Custom Vertex Streams 를 Position, Color, UV, StableRandom.x 순서로 켠다.
Shader "Boss/BloodDrop"
{
    Properties
    {
        [HDR] _CoreColor("Core Color", Color) = (0.045, 0.0, 0.003, 1)
        [HDR] _EdgeColor("Thin Edge Color", Color) = (0.32, 0.008, 0.022, 1)
        [HDR] _HighlightColor("Wet Highlight Color", Color) = (0.5, 0.22, 0.22, 1)
        _EdgeWidth("Edge Width", Range(0.05, 0.8)) = 0.3
        _HighlightSize("Highlight Size", Range(0, 0.4)) = 0.1
        _Roughness("Edge Roughness", Range(0, 0.6)) = 0.3
        _Softness("Edge Softness", Range(0.01, 0.3)) = 0.06
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "BloodDrop"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                half4 _HighlightColor;
                half _EdgeWidth;
                half _HighlightSize;
                half _Roughness;
                half _Softness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float seed : TEXCOORD1;
                half4 color : COLOR;
            };

            float Hash(float n)
            {
                return frac(sin(n) * 43758.5453);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv.xy;
                output.seed = input.uv.z * 100.0;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;

                // 늘어난 방향(UV.x)의 뒤쪽 끝은 가늘게 모아 꼬리처럼 만든다
                float tail = saturate(-p.x);
                p.y /= lerp(1.0, 0.35, tail * tail);

                float angle = atan2(p.y, p.x);
                float wobble = sin(angle * 3.0 + Hash(input.seed) * 6.28) * 0.5
                    + sin(angle * 5.0 + Hash(input.seed + 1.7) * 6.28) * 0.3
                    + sin(angle * 8.0 + Hash(input.seed + 3.1) * 6.28) * 0.2;
                float radius = 1.0 - _Roughness * 0.5 + wobble * _Roughness * 0.5;

                float d = length(p) / radius;
                float shape = 1.0 - smoothstep(1.0 - _Softness, 1.0, d);

                // 가운데(두꺼운 곳)는 어둡고 가장자리(얇은 곳)는 진홍으로 비친다
                float edge = smoothstep(1.0 - _EdgeWidth, 1.0, d);
                half3 color = lerp(_CoreColor.rgb, _EdgeColor.rgb, edge);

                // 앞쪽 위에 작은 젖은 광택
                float2 hp = p - float2(0.25, 0.3);
                float highlight = (1.0 - smoothstep(0.0, _HighlightSize, length(hp))) * (1.0 - edge);
                color += _HighlightColor.rgb * highlight * 0.6;

                color *= input.color.rgb;
                float alpha = shape * input.color.a;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
