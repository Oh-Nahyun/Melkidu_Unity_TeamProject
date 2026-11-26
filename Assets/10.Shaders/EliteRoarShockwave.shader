// 엘리트 포효 파동. 카메라를 향한 사각형 위에 퍼져 나가는 고리를 그리고, 고리 자리의 화면을 바깥쪽으로 밀어 일그러뜨린다.
// _Radius(0~1, 사각형 반지름 기준)와 _Fade는 EliteRoarShockwave가 MaterialPropertyBlock으로 매 프레임 넣는다.
// URP 에셋의 Opaque Texture가 켜져 있어야 화면이 일그러진다(PC_RPAsset은 켜져 있다). 꺼져 있으면 테두리 빛만 보인다.
Shader "Melkidu/VFX/EliteRoarShockwave"
{
    Properties
    {
        _Radius ("Radius (0~1)", Range(0, 1)) = 0.5
        _Width ("Ring Width", Range(0.01, 0.5)) = 0.06
        _Strength ("Distortion Strength (화면 UV)", Range(0, 0.1)) = 0.035
        _RimColor ("Rim Color", Color) = (0.255, 0.85, 0.284, 1)
        _RimIntensity ("Rim Intensity", Range(0, 2)) = 0.1
        _Fade ("Fade", Range(0, 1)) = 1
        // 처치 파동처럼 땅에 묻히지 않아야 하면 Always로 둔다.
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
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
            Name "RoarShockwave"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Radius;
                half _Width;
                half _Strength;
                half4 _RimColor;
                half _RimIntensity;
                half _Fade;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 사각형 가운데를 원점으로 한 좌표. 가장자리까지 거리가 1이다.
                float2 centered = input.uv * 2.0 - 1.0;
                float fromCenter = length(centered);

                // 반지름 자리에서 가장 진하고 _Width만큼 떨어지면 0이 되는 고리
                half ring = saturate(1.0 - abs(fromCenter - _Radius) / _Width);
                ring = ring * ring * (3.0 - 2.0 * ring) * _Fade;

                float2 direction = fromCenter > 0.0001 ? centered / fromCenter : float2(0.0, 0.0);
                float2 screenUV = input.positionCS.xy / _ScaledScreenParams.xy;
                half3 sceneColor = SampleSceneColor(screenUV + direction * ring * _Strength);
                half3 color = sceneColor + _RimColor.rgb * ring * _RimIntensity;

                return half4(color, ring);
            }
            ENDHLSL
        }
    }
}
