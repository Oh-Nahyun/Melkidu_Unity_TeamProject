// 보스 검기(날아가는 초승달)용 셰이더. BossSwordWave 가 만드는 호 메시에 쓴다.
// UV.x = 호를 따라 0~1 (양 끝은 가늘게 사라짐), UV.y = 안쪽 0 ~ 앞쪽 가장자리 1
// 구성 (참고 영상 기준)
// - 외곽선: 앞쪽 가장자리를 따라가는 얇고 날카로운 진홍·분홍 선과 가운데의 흰빛 심, 안쪽의 옅은 두 번째 선
// - 채움: 어두운 검붉은 연기처럼 얼룩덜룩하고 군데군데 비어 있는 면
// - 부서짐: _Dissolve(0~1)가 커질수록 채움이 연기 얼룩을 따라 깎여 검붉은 조각만 남는다
// _Fade, _Dissolve 는 스크립트가 날아간 거리와 사라지는 시간에 맞춰 바꾼다.
Shader "Boss/SwordWave"
{
    Properties
    {
        [Header(Fill)]
        [HDR] _BodyColor("Body Dark Color", Color) = (0.05, 0.0, 0.01, 1)
        [HDR] _CoreColor("Body Crimson Color", Color) = (0.5, 0.02, 0.06, 1)
        _BodyOpacity("Body Opacity", Range(0, 2)) = 1.4
        _InnerFade("Inner Fade", Range(0.01, 1)) = 0.45
        _EndTaper("End Taper", Range(0.01, 0.5)) = 0.2
        _CloudScale("Cloud Scale (Arc, Depth)", Vector) = (7, 2.5, 0, 0)
        _CloudContrast("Cloud Contrast (Min, Max)", Vector) = (0.25, 0.75, 0, 0)
        _FlowSpeed("Flow Speed", Float) = 0.8

        [Header(Lines)]
        [HDR] _RimColor("Rim Color", Color) = (2.0, 0.1, 0.15, 1)
        [HDR] _RimCoreColor("Rim Core Color", Color) = (2.2, 1.1, 1.1, 1)
        _RimWidth("Rim Width", Range(0.005, 0.2)) = 0.035
        _RimCoreWidth("Rim Core Width", Range(0.002, 0.1)) = 0.012
        [HDR] _InnerLineColor("Inner Line Color", Color) = (1.0, 0.05, 0.1, 1)
        _InnerLineDepth("Inner Line Depth", Range(0, 1)) = 0.55
        _InnerLineWidth("Inner Line Width", Range(0.002, 0.1)) = 0.015

        [Header(Script)]
        _Fade("Fade", Range(0, 1)) = 1
        _Dissolve("Dissolve", Range(0, 1)) = 0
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
            Name "SwordWave"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BodyColor;
                half4 _CoreColor;
                half _BodyOpacity;
                half _InnerFade;
                half _EndTaper;
                float4 _CloudScale;
                float4 _CloudContrast;
                float _FlowSpeed;
                half4 _RimColor;
                half4 _RimCoreColor;
                half _RimWidth;
                half _RimCoreWidth;
                half4 _InnerLineColor;
                half _InnerLineDepth;
                half _InnerLineWidth;
                half _Fade;
                half _Dissolve;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float n = ValueNoise(p) * 0.5;
                n += ValueNoise(p * 2.03 + 17.0) * 0.28;
                n += ValueNoise(p * 4.07 + 41.0) * 0.14;
                n += ValueNoise(p * 8.11 + 73.0) * 0.08;
                return n;
            }

            // 가장자리 v 에서 폭 width 만큼의 얇은 선
            float Line(float v, float center, float width)
            {
                return 1.0 - smoothstep(0.0, width, abs(v - center));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float arc = input.uv.x;
                float depth = saturate(input.uv.y);

                float endMask = smoothstep(0.0, _EndTaper, arc) * smoothstep(1.0, 1.0 - _EndTaper, arc);

                // 연기처럼 얼룩진 무늬. 호를 따라 천천히 흐른다
                float2 cloudUv = float2(arc - _Time.y * _FlowSpeed * 0.1, depth) * _CloudScale.xy;
                float cloud = smoothstep(_CloudContrast.x, _CloudContrast.y, Fbm(cloudUv));
                float detail = Fbm(cloudUv * 2.7 + 5.0);

                // 날아가며 얼룩 낮은 곳부터 깎여 조각만 남는다
                float pieces = smoothstep(_Dissolve, _Dissolve + 0.12, cloud * 0.8 + depth * 0.2);

                // 채움: 앞쪽 가장자리 쪽이 진하고 안쪽으로 갈수록 옅다
                float depthMask = smoothstep(0.0, _InnerFade, depth);
                float body = depthMask * endMask * lerp(0.55, 1.0, cloud) * pieces;
                half3 bodyColor = lerp(_BodyColor.rgb, _CoreColor.rgb, saturate(cloud * depth * 1.3 + detail * 0.2));
                float bodyAlpha = saturate(body * _BodyOpacity);

                // 외곽선: 진홍 빛 + 흰빛 심. 부서질 때 선도 군데군데 끊긴다
                float lineMask = smoothstep(0.0, _EndTaper * 0.6, arc) * smoothstep(1.0, 1.0 - _EndTaper * 0.6, arc);
                float lineBreak = smoothstep(_Dissolve * 0.9, _Dissolve * 0.9 + 0.1, detail);
                float rim = Line(depth, 1.0 - _RimWidth * 0.5, _RimWidth) * lineMask * lineBreak;
                float rimCore = Line(depth, 1.0 - _RimWidth * 0.5, _RimCoreWidth) * lineMask * lineBreak;
                float innerLine = Line(depth, _InnerLineDepth, _InnerLineWidth) * lineMask * lineBreak * cloud;

                half3 lineColor = _RimColor.rgb * rim + _RimCoreColor.rgb * rimCore + _InnerLineColor.rgb * innerLine;

                half3 color = (bodyColor * bodyAlpha + lineColor) * _Fade;
                float alpha = saturate(bodyAlpha + (rim + innerLine) * 0.5) * _Fade;

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
