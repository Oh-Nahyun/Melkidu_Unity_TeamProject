// 분노 모드 칼날 기운. 칼날 메시 위에 덧그려 진홍 연기가 칼끝 방향으로 넘실거리며 흐르게 한다.
// 색은 쌍검 슬래시(M_Slash_Crimson)의 Center/Edge 진홍을 따른다. 흰빛은 쓰지 않는다.
// 강도(_Intensity)는 PlayerRageVisual이 MaterialPropertyBlock으로 넣는다.
Shader "Melkidu/Player/BladeGlow"
{
    Properties
    {
        _DarkColor ("Dark Color (슬래시 Center)", Color) = (0.426, 0.03, 0.029, 1)
        _GlowColor ("Glow Color (슬래시 Edge)", Color) = (0.809, 0.048, 0.059, 1)
        _Intensity ("Intensity", Float) = 0
        _NoiseScale ("Noise Scale", Float) = 14
        _FlowSpeed ("Flow Speed", Float) = 0.9
        _WarpStrength ("Warp Strength", Float) = 1.2
        _Threshold ("Smoke Threshold", Range(0, 1)) = 0.38
        _Contrast ("Smoke Contrast", Float) = 2.6
        _BaseGlow ("Base Glow", Range(0, 1)) = 0.18
        _EdgePower ("Edge Power", Float) = 2.5
        _EdgeGlow ("Edge Glow", Range(0, 1)) = 0.35
        _Inflate ("Inflate", Float) = 0.003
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
            Name "BladeGlow"
            Tags { "LightMode" = "MelkiduRageOverlay" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DarkColor;
                half4 _GlowColor;
                float _Intensity;
                float _NoiseScale;
                float _FlowSpeed;
                float _WarpStrength;
                float _Threshold;
                float _Contrast;
                float _BaseGlow;
                float _EdgePower;
                float _EdgeGlow;
                float _Inflate;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);

                return lerp(
                    lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                         lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                         lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y),
                    f.z);
            }

            float Fbm(float3 p)
            {
                float value = 0.0;
                float amplitude = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    value += amplitude * ValueNoise(p);
                    p = p * 2.03 + 17.1;
                    amplitude *= 0.5;
                }
                return value;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 positionOS = input.positionOS.xyz + input.normalOS * _Inflate;
                float3 positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                output.positionOS = input.positionOS.xyz;
                output.fogCoord = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float time = _Time.y * _FlowSpeed;

                // 칼끝(+Y) 방향으로 흘려보내고, 다른 노이즈로 좌표를 비틀어 연기처럼 꿈틀대게 한다
                float3 p = input.positionOS * _NoiseScale - float3(0.0, time, 0.0);
                float3 warp = float3(
                    Fbm(p * 0.6 + float3(0.0, 0.0, time * 0.4)),
                    Fbm(p * 0.6 + float3(5.2, 1.3, -time * 0.3)),
                    0.0);
                float smoke = Fbm(p + (warp - 0.5) * _WarpStrength * 2.0);
                smoke = saturate((smoke - _Threshold) * _Contrast);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(input.viewDirWS);
                float edge = pow(saturate(1.0 - abs(dot(normalWS, viewDirWS))), _EdgePower);

                half3 color = lerp(_DarkColor.rgb, _GlowColor.rgb, smoke) * (_BaseGlow + smoke);
                color += _GlowColor.rgb * edge * _EdgeGlow;
                color *= _Intensity;
                color = MixFogColor(color, half3(0, 0, 0), input.fogCoord);
                return half4(color, 0);
            }
            ENDHLSL
        }
    }
}
