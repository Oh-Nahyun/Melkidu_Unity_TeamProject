// 한손검 스킬 내려찍기 바닥 연출. 바닥에 눕힌 파티클(Horizontal Billboard) 한 장에 그린다.
// Ring  : 바깥으로 퍼지는 충격파 고리
// Crack : 착지점 중심의 원형 서리 균열. 균열선이 청백으로 빛나고 바깥으로 갈수록 옅어진다
// 파티클 색(Color over Lifetime)의 알파로 사라짐을 조절한다. 기본 패스로 그려 Bloom을 받는다.
Shader "Melkidu/Player/SkillGround"
{
    Properties
    {
        [KeywordEnum(Ring, Crack)] _Shape ("Shape", Float) = 0
        [HDR] _Color ("Glow Color", Color) = (1.5, 2.2, 3.0, 1)
        [HDR] _FrostColor ("Frost Base Color", Color) = (0.75, 0.85, 1.0, 1)
        _FrostOpacity ("Frost Base Opacity", Range(0, 1)) = 0.25

        [Header(Ring)]
        _RingRadius ("Ring Radius", Range(0.1, 1)) = 0.85
        _RingWidth ("Ring Width", Range(0.01, 0.5)) = 0.08
        _RingInnerGlow ("Ring Inner Glow", Range(0, 1)) = 0.25

        [Header(Crack)]
        _CrackScale ("Crack Cell Scale", Float) = 7
        _CrackWidth ("Crack Line Width", Range(0.005, 0.2)) = 0.045
        _CrackWarp ("Crack Warp", Range(0, 1)) = 0.35
        _RadialLines ("Radial Line Count", Float) = 11
        _RadialWidth ("Radial Line Width", Range(0, 0.2)) = 0.03
        _CenterGlow ("Center Glow", Range(0, 4)) = 1.2
        _EdgeFade ("Edge Fade Start", Range(0, 1)) = 0.55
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
            Name "SkillGround"
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma shader_feature_local _SHAPE_RING _SHAPE_CRACK

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FrostColor;
                half _FrostOpacity;
                half _RingRadius;
                half _RingWidth;
                half _RingInnerGlow;
                float _CrackScale;
                half _CrackWidth;
                half _CrackWarp;
                float _RadialLines;
                half _RadialWidth;
                half _CenterGlow;
                half _EdgeFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0; // xy: UV, z: 파티클별 랜덤 시드 (Custom Vertex Streams: StableRandom.x)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
                float fogCoord : TEXCOORD1;
            };

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash22(i).x;
                float b = Hash22(i + float2(1, 0)).x;
                float c = Hash22(i + float2(0, 1)).x;
                float d = Hash22(i + float2(1, 1)).x;
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // 보로노이 셀 경계까지의 거리. 0에 가까울수록 균열선 위다
            float VoronoiEdge(float2 p)
            {
                float2 cell = floor(p);
                float2 local = frac(p);
                float2 nearestOffset = 0;
                float nearestDist = 8.0;

                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 neighbor = float2(x, y);
                        float2 offset = neighbor + Hash22(cell + neighbor) - local;
                        float dist = dot(offset, offset);
                        if (dist < nearestDist)
                        {
                            nearestDist = dist;
                            nearestOffset = offset;
                        }
                    }
                }

                float edgeDist = 8.0;
                for (int y2 = -1; y2 <= 1; y2++)
                {
                    for (int x2 = -1; x2 <= 1; x2++)
                    {
                        float2 neighbor = float2(x2, y2);
                        float2 offset = neighbor + Hash22(cell + neighbor) - local;
                        float2 diff = offset - nearestOffset;
                        if (dot(diff, diff) > 1e-5)
                        {
                            edgeDist = min(edgeDist, dot(0.5 * (nearestOffset + offset), normalize(diff)));
                        }
                    }
                }

                return edgeDist;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv.xyz;
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv.xy * 2.0 - 1.0;
                float radius = length(centered);
                if (radius > 1.0) discard;

                half3 color = 0;
                half alpha = 0;

            #if defined(_SHAPE_RING)
                // 고리 띠 + 안쪽으로 번지는 옅은 빛
                half band = 1.0 - saturate(abs(radius - _RingRadius) / _RingWidth);
                band = band * band;
                half inner = saturate(radius / _RingRadius) * step(radius, _RingRadius) * _RingInnerGlow;
                color = _Color.rgb * (band + inner * 0.5);
                alpha = saturate(band + inner);
            #else
                float seed = input.uv.z * 97.0;
                float angle = atan2(centered.y, centered.x);

                // 노이즈로 휘게 한 보로노이 균열 (안쪽일수록 셀이 잘다)
                float2 warp = float2(ValueNoise(centered * 3.0 + seed), ValueNoise(centered * 3.0 - seed)) - 0.5;
                float2 crackUv = centered * _CrackScale * (1.25 - radius * 0.5) + warp * _CrackWarp * 2.0 + seed;
                half cellLine = 1.0 - smoothstep(0.0, _CrackWidth, VoronoiEdge(crackUv));

                // 중심에서 뻗어 나가는 방사 균열
                float wobble = (ValueNoise(float2(radius * 6.0, seed)) - 0.5) * 0.6;
                float spoke = abs(frac((angle / TWO_PI) * _RadialLines + wobble + seed) - 0.5) * 2.0;
                half radialLine = (1.0 - smoothstep(0.0, _RadialWidth / max(radius, 0.15), 1.0 - spoke));
                radialLine *= smoothstep(0.05, 0.2, radius) * (1.0 - smoothstep(0.5, 0.95, radius));

                // 바깥 경계를 노이즈로 흔들어 원판처럼 반듯한 테두리가 보이지 않게 한다
                float edgeNoise = ValueNoise(float2(angle * 2.5, seed)) + ValueNoise(centered * 5.0 + seed) * 0.5 - 0.75;
                float noisyRadius = radius + edgeNoise * 0.35;

                half crack = saturate(cellLine * 0.8 + radialLine) * lerp(1.0, 0.45, radius);
                half edgeMask = 1.0 - smoothstep(_EdgeFade, 1.0, noisyRadius);
                half centerGlow = pow(saturate(1.0 - radius), 3.0) * _CenterGlow;

                half frostNoise = saturate(ValueNoise(centered * 6.0 + seed) * 1.4 - 0.2);
                half frost = _FrostOpacity * (1.0 - smoothstep(0.2, 0.85, noisyRadius)) * frostNoise;
                color = _FrostColor.rgb * frost + _Color.rgb * (crack + centerGlow) * edgeMask;
                alpha = saturate(frost + (crack + centerGlow) * edgeMask);
            #endif

                color *= input.color.rgb;
                alpha *= input.color.a;
                color = MixFogColor(color, half3(0, 0, 0), input.fogCoord);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
