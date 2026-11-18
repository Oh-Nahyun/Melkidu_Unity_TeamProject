// 분노 모드 열기 아지랑이. 불투명 화면(Opaque Texture)을 위로 흐르는 노이즈만큼 살짝 어긋나게 읽어 일렁이게 한다.
// 화면 탈색을 함께 받아야 하므로 후처리 이후 단계가 아닌 일반 투명 단계에서 그린다.
// 파티클 가운데가 가장 세고 가장자리로 갈수록 0이 된다. 세기는 파티클 색의 알파를 곱한다.
Shader "Melkidu/Player/HeatHaze"
{
    Properties
    {
        _Strength ("Strength (화면 UV)", Range(0, 0.03)) = 0.004
        _NoiseScale ("Noise Scale", Float) = 4
        _RiseSpeed ("Rise Speed", Float) = 1.2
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
            Name "HeatHaze"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _NoiseScale;
                float _RiseSpeed;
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
                float4 screenPos : TEXCOORD1;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 x)
            {
                float2 i = floor(x);
                float2 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float radius = length(input.uv * 2.0 - 1.0);
                float mask = saturate(1.0 - radius);
                mask *= mask * input.color.a;

                // 아래에서 위로 흐르는 노이즈 두 개로 가로·세로 어긋남을 만든다
                float2 flow = float2(0.0, -_Time.y * _RiseSpeed);
                float2 p = input.uv * _NoiseScale + flow;
                float2 offset = float2(ValueNoise(p), ValueNoise(p + float2(7.3, 2.9))) - 0.5;
                offset *= 2.0 * _Strength * mask;

                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                half3 sceneColor = SampleSceneColor(screenUV + offset);
                return half4(sceneColor, mask);
            }
            ENDHLSL
        }
    }
}
