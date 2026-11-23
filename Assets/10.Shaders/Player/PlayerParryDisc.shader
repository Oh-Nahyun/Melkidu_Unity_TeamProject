// 패링·가드 반투명 원판 + 물결 굴절. 공격 방향을 마주 보는(Local 정렬) 파티클 판에 쓴다.
// 1) 원판: 판 가운데의 타원 영역을 배경보다 살짝 밝게 비치게 하고 가장자리를 조금 더 진하게 한다(거의 무색).
//    첫 프레임에 최대 크기로 나타나 _DiscDuration 동안 살짝 커지며 사라진다.
// 2) 물결: 동심원 고리가 퍼지며 고리 부분의 불투명 화면(Opaque Texture)을 화면상 바깥 방향으로 밀어 읽는다.
// 3) 깊이 기반 굴절: 원판보다 앞에 있는 물체(플레이어)는 그리지 않고(ZTest), 밀어 읽은 위치가 원판보다 앞이면
//    밀지 않는다. 그래서 플레이어는 일렁이지 않고 플레이어 색이 배경으로 번지지도 않는다.
// 정점 스트림: Position, Color, Center(TEXCOORD0.xyz), AgePercent(TEXCOORD0.w), UV(TEXCOORD1.xy)
Shader "Melkidu/Player/ParryDisc"
{
    Properties
    {
        [Header(Disc)]
        _DiscRadius ("Disc Radius (판 기준)", Range(0.1, 1)) = 0.55
        _DiscGrow ("Disc Grow", Range(1, 1.5)) = 1.15
        _DiscDuration ("Disc Duration (수명 비율)", Range(0.05, 1)) = 0.43
        _DiscBrighten ("Disc Brighten", Range(0, 1)) = 0.25
        _RimBrighten ("Rim Brighten", Range(0, 2)) = 0.5
        _DiscTint ("Disc Tint", Color) = (1, 1, 1, 1)
        _DiscTintAmount ("Disc Tint Amount", Range(0, 0.3)) = 0.04

        [Header(Ripple)]
        _Strength ("Ripple Strength (화면 UV)", Range(0, 0.1)) = 0.045
        _RingCount ("Ring Count", Range(1, 3)) = 2
        _RingDelay ("Ring Delay (수명 비율)", Range(0, 0.4)) = 0.2
        _MaxRadius ("Ring Max Radius (판 기준)", Range(0.1, 1)) = 0.92
        _WidthStart ("Ring Width Start", Range(0.01, 0.5)) = 0.12
        _WidthEnd ("Ring Width End", Range(0.01, 0.5)) = 0.3
        _WaveFrequency ("Wave Frequency", Range(1, 8)) = 3.5
        _Wobble ("Ring Wobble", Range(0, 0.1)) = 0.03
        _Shimmer ("Shimmer", Range(0, 1)) = 0.35
        _DepthSoftness ("Depth Softness (m)", Float) = 0.15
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
            Name "ParryDisc"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _DiscRadius;
                float _DiscGrow;
                float _DiscDuration;
                float _DiscBrighten;
                float _RimBrighten;
                half4 _DiscTint;
                float _DiscTintAmount;
                float _Strength;
                float _RingCount;
                float _RingDelay;
                float _MaxRadius;
                float _WidthStart;
                float _WidthEnd;
                float _WaveFrequency;
                float _Wobble;
                float _Shimmer;
                float _DepthSoftness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 centerAge : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uvAge : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float4 centerScreenPos : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uvAge = float3(input.uv, input.centerAge.w);
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.centerScreenPos = ComputeScreenPos(TransformWorldToHClip(input.centerAge.xyz));
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 centered = input.uvAge.xy * 2.0 - 1.0;
                float radius = length(centered);
                float age = input.uvAge.z;
                float time = _Time.y;

                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float2 centerUV = input.centerScreenPos.xy / input.centerScreenPos.w;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 toPixel = (screenUV - centerUV) * float2(aspect, 1.0);
                float2 screenDirection = length(toPixel) > 1e-5 ? normalize(toPixel) : float2(0.0, 0.0);

                // ---------- 물결 ----------
                float angle = atan2(centered.y, centered.x);
                float wobble = (sin(angle * 5.0 + time * 7.0) + sin(angle * 9.0 - time * 5.0) * 0.6) * _Wobble;
                int ringCount = (int)round(_RingCount);
                float ringDuration = max(1.0 - (ringCount - 1) * _RingDelay, 0.05);

                float bend = 0.0;
                float crest = 0.0;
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

                    bend += sin(d * _WaveFrequency) * gauss * amplitude;
                    crest += gauss * amplitude;
                }

                float edgeFade = saturate((1.0 - radius) * 4.0) * input.color.a;
                float2 offset = screenDirection * bend * _Strength * edgeFade;
                float2 shimmerUV = centered * 6.0 + float2(time * 3.1, -time * 2.7);
                float2 shimmer = float2(sin(shimmerUV.x * 2.3 + shimmerUV.y * 1.7), cos(shimmerUV.y * 2.1 - shimmerUV.x * 1.3));
                offset += shimmer * crest * _Shimmer * _Strength * edgeFade;
                offset.x /= aspect;

                // ---------- 깊이 기반 굴절: 밀어 읽을 곳이 원판보다 앞(플레이어)이면 밀지 않는다 ----------
                float discDepth = input.screenPos.w;
                float sampledDepth = LinearEyeDepth(SampleSceneDepth(screenUV + offset), _ZBufferParams);
                float behind = saturate((sampledDepth - discDepth) / max(_DepthSoftness, 1e-3));
                offset *= behind;

                // ---------- 원판 ----------
                float discT = saturate(age / _DiscDuration);
                float discRadius = _DiscRadius * lerp(1.0, _DiscGrow, discT);
                float discFade = 1.0 - discT * discT;
                float discMask = 1.0 - smoothstep(discRadius * 0.9, discRadius, radius);
                float fill = (0.35 + 0.65 * (1.0 - saturate(radius / discRadius))) * discMask;
                float rimDistance = (radius - discRadius * 0.9) / (discRadius * 0.07);
                float rim = exp(-rimDistance * rimDistance);
                float disc = (fill * _DiscBrighten + rim * _RimBrighten) * discFade * input.color.a;

                half3 sceneColor = SampleSceneColor(screenUV + offset);
                half3 color = sceneColor * (1.0 + disc) + _DiscTint.rgb * _DiscTintAmount * (fill + rim) * discFade;

                half alpha = saturate(saturate(crest * 1.5) * edgeFade + saturate((fill + rim) * discFade * 2.0) * input.color.a);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
