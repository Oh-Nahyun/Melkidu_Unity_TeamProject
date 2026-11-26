// 엘리트 낫 궤적 (EliteScytheSlash 메시). UV: x = 나이(0 방금 → 1 사라짐), y = 띠 안쪽 0 → 바깥 1, z = 궤적을 따라 잰 거리(m).
// 바깥 가장자리는 날카롭게 뜨겁고, 안쪽 경계는 찢긴 모양으로 시간이 지날수록 바깥으로 깎여 초승달처럼 가늘어진다.
// 결 무늬가 궤적을 따라 흐르고 꼬리는 노이즈로 부서진다. 안쪽은 어두운 연기층으로 뒤를 살짝 가려 대비를 만든다.
// 미리 곱한 알파(One, OneMinusSrcAlpha)로 밝은 부분은 더해지고 어두운 부분은 덮는다.
Shader "Melkidu/VFX/EliteScytheSlash"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (8, 3, 1.2, 1)
        [HDR] _MainColor ("Main Color", Color) = (2.6, 0.18, 0.06, 1)
        _DarkColor ("Dark Color", Color) = (0.12, 0.01, 0.01, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1

        _OuterSoft ("Outer Edge Softness", Range(0.005, 0.3)) = 0.04
        _EdgeWidth ("Edge Line Width", Range(0.005, 0.3)) = 0.06
        _CorePower ("Core Falloff", Range(0.5, 12)) = 4

        _InnerStart ("Inner Edge Start", Range(0, 0.8)) = 0.05
        _InnerEat ("Inner Edge Eat Over Age", Range(0, 1)) = 0.7
        _InnerSoft ("Inner Edge Softness", Range(0.005, 0.4)) = 0.08
        _JagFreq ("Jag Frequency (per m)", Float) = 1.6
        _JagAmp ("Jag Amount", Range(0, 1)) = 0.45

        _StreakFreq ("Streak Frequency (across)", Float) = 14
        _StreakStretch ("Streak Stretch (per m)", Float) = 0.35
        _StreakFlow ("Streak Flow Speed", Float) = 1.5

        _BreakFreq ("Breakup Frequency (per m)", Float) = 2.2
        _BreakAmount ("Breakup Amount", Range(0, 2)) = 1.15

        _HeadSoft ("Head Softness", Range(0.001, 0.2)) = 0.02
        _TailPower ("Tail Fade Power", Range(0.2, 6)) = 1.3
        _DarkAlpha ("Dark Layer Alpha", Range(0, 1)) = 0.5
        _DepthFade ("Depth Fade (m)", Range(0.01, 2)) = 0.35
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
            Name "ScytheSlash"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Slash/SlashNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MainColor;
                half4 _DarkColor;
                half _Intensity;
                half _OuterSoft;
                half _EdgeWidth;
                half _CorePower;
                half _InnerStart;
                half _InnerEat;
                half _InnerSoft;
                float _JagFreq;
                half _JagAmp;
                float _StreakFreq;
                float _StreakStretch;
                float _StreakFlow;
                float _BreakFreq;
                half _BreakAmount;
                half _HeadSoft;
                half _TailPower;
                half _DarkAlpha;
                half _DepthFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float age = saturate(input.uv.x);
                float v = saturate(input.uv.y);
                float dist = input.uv.z;
                float time = _Time.y;

                // 안쪽 경계: 궤적을 따라 들쭉날쭉하고, 나이가 들수록 바깥으로 깎여 들어간다.
                float jag = SlashFbm(float2(dist * _JagFreq, age * 1.7)) * 0.5 + 0.5;
                float innerEdge = _InnerStart + age * _InnerEat + jag * _JagAmp * (0.35 + age);
                float shape = smoothstep(innerEdge, innerEdge + _InnerSoft, v);
                shape *= smoothstep(1.0, 1.0 - _OuterSoft, v);

                // 길이 방향: 칼날 쪽 머리는 또렷하게, 꼬리는 사라지며 노이즈로 부서진다.
                shape *= smoothstep(0.0, _HeadSoft, age) * pow(saturate(1.0 - age), _TailPower);
                float breakup = SlashFbm(float2(dist * _BreakFreq, v * 3.0 - time * 0.6)) * 0.5 + 0.5;
                float threshold = age * age * _BreakAmount;
                shape *= smoothstep(threshold, threshold + 0.18, breakup);

                // 지면·몸과 겹치는 곳을 부드럽게 지운다.
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                shape *= saturate((sceneEye - input.eyeDepth) / _DepthFade);

                // 결 무늬: 궤적을 따라 길게 늘어난 가는 선 두 겹. 몸통은 이 선들만 남아 반투명하게 보인다.
                float fiber = SlashFbm(float2(dist * _StreakStretch - time * _StreakFlow, v * _StreakFreq)) * 0.5 + 0.5;
                float fineFiber = SlashGradientNoise(float2(dist * _StreakStretch * 3.0 - time * _StreakFlow * 1.7, v * _StreakFreq * 2.3)) * 0.5 + 0.5;
                float streaks = saturate(smoothstep(0.35, 0.85, fiber) * 0.8 + smoothstep(0.4, 0.9, fineFiber) * 0.5);

                // 바깥 끝이 가장 뜨겁고, 꼬리로 갈수록 식는다.
                float heat = pow(v, _CorePower);
                float cool = pow(saturate(1.0 - age), 1.5);
                float edgeLine = exp(-pow((1.0 - v) / _EdgeWidth, 2.0)) * cool;

                half3 body = lerp(_DarkColor.rgb, _MainColor.rgb * cool, saturate(v * 1.2) * streaks);
                half3 color = body + _CoreColor.rgb * (heat * heat * (0.4 + 0.6 * streaks) * cool + edgeLine);
                color *= _Intensity;

                // 밝은 날과 결 무늬는 더하고, 어두운 안쪽은 뒤를 살짝 덮는다.
                half alpha = shape * saturate(_DarkAlpha * (0.4 + 0.6 * streaks) + heat * 1.5 + edgeLine);
                return half4(color * shape, alpha);
            }
            ENDHLSL
        }
    }
}
