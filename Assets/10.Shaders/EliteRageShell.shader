// 격노 오라 불꽃 껍질. 엘리트 몸 메시를 같은 뼈대로 살짝 부풀려 한 번 더 그린다.
// 윤곽(프레넬)이 위로 흐르는 노이즈를 따라 타오르고, 정면에는 균열 같은 불빛이 흐른다. 정면은 어둡게 남아 실루엣이 불에 휩싸여 보인다.
// _Appear·_Fade는 EliteRageAuraVisual이 MaterialPropertyBlock으로 넣는다.
Shader "Melkidu/VFX/EliteRageShell"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (3, 0.9, 0.25, 1)
        [HDR] _MidColor ("Mid Color", Color) = (2, 0.08, 0.02, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (0.3, 0, 0.01, 1)

        [Header(Body Shell)]
        _Extrude ("Extrude (m)", Range(0, 0.1)) = 0.035
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 3.2
        _NoiseScale ("Noise Scale (가로, 세로)", Vector) = (3, 2.2, 0, 0)
        _ScrollSpeed ("Scroll Speed", Float) = 1.6
        _Threshold ("Flame Threshold", Range(0, 1.5)) = 0.5
        _Softness ("Edge Softness", Range(0.01, 0.5)) = 0.12
        _InnerGlow ("Inner Glow (균열 불빛)", Range(0, 1)) = 0.12

        [Header(Script)]
        _Appear ("Appear", Range(0, 1)) = 1
        _Fade ("Fade", Range(0, 1)) = 1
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

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _CoreColor;
            half4 _MidColor;
            half4 _EdgeColor;
            half _Extrude;
            half _FresnelPower;
            float4 _NoiseScale;
            half _ScrollSpeed;
            half _Threshold;
            half _Softness;
            half _InnerGlow;
            half _Appear;
            half _Fade;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
        };

        float Hash(float2 p)
        {
            return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
        }

        float ValueNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = Hash(i);
            float b = Hash(i + float2(1.0, 0.0));
            float c = Hash(i + float2(0.0, 1.0));
            float d = Hash(i + float2(1.0, 1.0));
            return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
        }

        float Fbm(float2 p)
        {
            return ValueNoise(p) * 0.6 + ValueNoise(p * 2.3 + 17.0) * 0.3 + ValueNoise(p * 5.1 + 41.0) * 0.1;
        }

        // 월드 높이를 따라 위로 흐르는 좌표. 가로는 수평 위치를 섞어 어느 방향에서 봐도 이어지게 한다.
        float2 FlowCoord(float3 positionWS, float2 scale, float speed)
        {
            float2 p = float2(positionWS.x + positionWS.z, positionWS.y) * scale;
            p.y -= _Time.y * speed;
            return p;
        }

        half3 FlameColor(float heat)
        {
            half3 color = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.25, heat));
            return lerp(color, _CoreColor.rgb, smoothstep(0.35, 0.8, heat));
        }

        float Rim(float3 normalWS, float3 positionWS, float power)
        {
            float3 viewWS = normalize(GetWorldSpaceViewDir(positionWS));
            return pow(1.0 - saturate(abs(dot(normalWS, viewWS))), power);
        }
        ENDHLSL

        Pass
        {
            Name "RageShellBody"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                positionWS += normalWS * _Extrude * _Appear;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float fresnel = Rim(normalWS, input.positionWS, _FresnelPower);

                float2 p = FlowCoord(input.positionWS, _NoiseScale.xy, _ScrollSpeed);
                float warp = Fbm(p);
                float noise = Fbm(p * 1.6 + warp * 2.2 + 3.0);

                float flame = fresnel * (0.4 + 1.2 * noise) * _Appear;
                float flameMask = saturate((flame - _Threshold) / _Softness);
                float inner = pow(noise, 4.0) * _InnerGlow * _Appear;

                half3 result = FlameColor(saturate((flame - _Threshold) * 1.5)) * flameMask + _MidColor.rgb * inner;
                return half4(result * _Fade, 1.0);
            }
            ENDHLSL
        }
    }
}
