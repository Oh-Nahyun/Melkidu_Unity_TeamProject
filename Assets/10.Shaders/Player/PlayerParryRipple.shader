// 패링·가드 타격점에서 물결처럼 퍼지는 투명 굴절 파동. 카메라를 향한 Billboard 파티클에 쓴다.
// 동심원 고리가 파티클 나이(AgePercent, TEXCOORD0.z)에 따라 바깥으로 퍼지고,
// 고리 바깥쪽은 바깥으로·안쪽은 안쪽으로 불투명 화면(Opaque Texture)을 밀어 읽어 고리 부분만 렌즈처럼 휜다.
// 고리 위에 흰 반투명 결을 얹고, 시작 순간 타격점 가운데에 흰 반투명 섬광 막이 번쩍였다 사라진다.
// 몸 뒤에서 터져도 보이도록 깊이 테스트를 하지 않는다.
Shader "Melkidu/Player/ParryRipple"
{
    Properties
    {
        _Strength ("Strength (화면 UV)", Range(0, 0.1)) = 0.035
        _RingCount ("Ring Count", Range(1, 3)) = 2
        _RingDelay ("Ring Delay (수명 비율)", Range(0, 0.4)) = 0.2
        _MaxRadius ("Max Radius (판 기준)", Range(0.1, 1)) = 0.92
        _WidthStart ("Ring Width Start", Range(0.01, 0.5)) = 0.12
        _WidthEnd ("Ring Width End", Range(0.01, 0.5)) = 0.3
        _Brighten ("Crest Brighten", Range(0, 0.5)) = 0.25
        _WhiteColor ("White Color", Color) = (1, 1, 1, 1)
        _RingWhite ("Ring White", Range(0, 1)) = 0.25
        _CoreFlash ("Core Flash", Range(0, 1)) = 0.4
        _CoreSize ("Core Size (판 기준)", Range(0.05, 1)) = 0.3
        _CoreDuration ("Core Duration (수명 비율)", Range(0.05, 1)) = 0.3
        _WaveFrequency ("Wave Frequency (고리 안 출렁임)", Range(1, 8)) = 3.5
        _Wobble ("Ring Wobble (판 기준)", Range(0, 0.1)) = 0.03
        _Shimmer ("Shimmer", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-10"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "ParryRipple"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _RingCount;
                float _RingDelay;
                float _MaxRadius;
                float _WidthStart;
                float _WidthEnd;
                float _Brighten;
                half4 _WhiteColor;
                float _RingWhite;
                float _CoreFlash;
                float _CoreSize;
                float _CoreDuration;
                float _WaveFrequency;
                float _Wobble;
                float _Shimmer;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float3 uvAge : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uvAge : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uvAge = input.uvAge;
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 centered = input.uvAge.xy * 2.0 - 1.0;
                float radius = length(centered);
                float2 direction = radius > 1e-4 ? centered / radius : float2(0.0, 0.0);
                float age = input.uvAge.z;

                // 마지막 고리가 수명 끝에 바깥에 닿도록 고리 하나의 진행 시간을 정한다
                int ringCount = (int)round(_RingCount);
                float ringDuration = max(1.0 - (ringCount - 1) * _RingDelay, 0.05);

                // 고리가 완벽한 원이 아니라 각도에 따라 꿈틀대도록 반경을 흔든다
                float angle = atan2(centered.y, centered.x);
                float time = _Time.y;
                float wobble = (sin(angle * 5.0 + time * 7.0) + sin(angle * 9.0 - time * 5.0) * 0.6) * _Wobble;

                float bend = 0.0;
                float crest = 0.0;
                float whiteCrest = 0.0;
                for (int i = 0; i < 3; i++)
                {
                    if (i >= ringCount) break;

                    float t = saturate((age - i * _RingDelay) / ringDuration);
                    float active = step(1e-4, t) * step(t, 0.9999);
                    float ringRadius = (1.0 - (1.0 - t) * (1.0 - t)) * _MaxRadius + wobble * t;
                    float width = lerp(_WidthStart, _WidthEnd, t);
                    float d = (radius - ringRadius) / width;
                    float gauss = exp(-d * d);
                    float amplitude = (1.0 - t) * active / (1.0 + i * 0.4);

                    // 고리 하나 안에서도 물결이 여러 번 출렁이게 한다
                    bend += sin(d * _WaveFrequency) * gauss * amplitude;
                    crest += gauss * amplitude;

                    // 흰 결은 고리 마루에만 얇게 모은다 (굴절 띠보다 좁게)
                    float sharp = gauss * gauss;
                    whiteCrest += sharp * sharp * amplitude;
                }

                // 시작 순간 가운데에서 번쩍이며 커졌다가 사라지는 흰 섬광 막
                float coreT = saturate(age / _CoreDuration);
                float coreRadius = _CoreSize * (0.6 + 0.8 * coreT);
                float coreShape = exp(-(radius * radius) / (coreRadius * coreRadius));
                float core = coreShape * (1.0 - coreT) * (1.0 - coreT) * _CoreFlash;

                float edgeFade = saturate((1.0 - radius) * 4.0);
                float fade = edgeFade * input.color.a;
                float2 offset = direction * bend * _Strength * fade;

                // 파동이 지나가는 자리에 아지랑이 같은 잔떨림을 더한다
                float2 shimmerUV = centered * 6.0 + float2(time * 3.1, -time * 2.7);
                float2 shimmer = float2(sin(shimmerUV.x * 2.3 + shimmerUV.y * 1.7), cos(shimmerUV.y * 2.1 - shimmerUV.x * 1.3));
                offset += shimmer * crest * _Shimmer * _Strength * fade;
                offset.x *= _ScreenParams.y / _ScreenParams.x;

                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                half3 sceneColor = SampleSceneColor(screenUV + offset) * (1.0 + crest * _Brighten);

                float white = saturate(whiteCrest * _RingWhite + core) * fade;
                half3 color = lerp(sceneColor, _WhiteColor.rgb, white);
                half alpha = saturate(saturate(crest * 1.5) + core) * fade;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
