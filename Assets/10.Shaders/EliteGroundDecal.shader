// 엘리트 착지 자국용 지면 투영 데칼. 상자 메시 안에 들어온 화면 깊이 위치를 되살려 위를 향한 면에만 텍스처를 입힌다.
// 판을 까는 방식과 달리 지형 기복·소품 표면을 따라 그려진다. 깊이 텍스처(URP 에셋의 Depth Texture)가 켜져 있어야 한다.
// _RevealMap(R = 도착 시간)이 _Reveal 보다 작은 곳만 드러나 균열이 중심에서 선을 따라 퍼진다. _Reveal·_Alpha 는 EliteGroundDecal 이 넣는다.
Shader "Melkidu/VFX/EliteGroundDecal"
{
    Properties
    {
        _BaseMap ("Albedo (A = 모양)", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _RevealMap ("Reveal (R = 도착 시간)", 2D) = "black" {}
        _RevealSoftness ("Reveal Softness", Range(0.001, 0.3)) = 0.05
        _Smoothness ("Smoothness", Range(0, 1)) = 0.1
        _MinUpNormal ("Min Up Normal", Range(0, 1)) = 0.55
        _HeightFade ("Height Fade", Range(0.01, 0.5)) = 0.25
        _EdgeFade ("Edge Fade", Range(0, 0.5)) = 0
        [HideInInspector] _Reveal ("Reveal", Float) = 1
        [HideInInspector] _Alpha ("Alpha", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-1"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            // 상자 뒷면을 장면 표면보다 뒤에 있을 때만 그린다. 카메라가 상자 안에 들어와도 그려진다.
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest GEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_RevealMap); SAMPLER(sampler_RevealMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _RevealSoftness;
                half _Smoothness;
                half _MinUpNormal;
                half _HeightFade;
                half _EdgeFade;
                half _Reveal;
                half _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                #if UNITY_REVERSED_Z
                    float depth = SampleSceneDepth(screenUV);
                #else
                    float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(screenUV));
                #endif
                float3 positionWS = ComputeWorldSpacePosition(screenUV, depth, UNITY_MATRIX_I_VP);

                // 상자(-0.5 ~ 0.5) 밖의 표면은 버린다.
                float3 positionOS = TransformWorldToObject(positionWS);
                clip(0.5 - abs(positionOS));

                // 깊이로 되살린 표면 방향. 카메라 쪽을 보게 맞춘 뒤, 위를 향한 면에만 그린다(벽·캐릭터 옆면 제외).
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);
                float3 surfaceNormal = normalize(cross(ddy(positionWS), ddx(positionWS)));
                surfaceNormal = dot(surfaceNormal, viewDirWS) < 0 ? -surfaceNormal : surfaceNormal;
                float3 decalUp = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                half facing = saturate((dot(surfaceNormal, decalUp) - _MinUpNormal) / (1 - _MinUpNormal));
                half heightFade = saturate((0.5 - abs(positionOS.y)) / _HeightFade);

                // 텍스처 일부만 쓰는 데칼은 상자 앞뒤·좌우 가장자리에서 잘리는 선을 흐리게 지운다. 0 이면 끈다.
                float2 edgeDist = 0.5 - abs(positionOS.xz);
                half edgeFade = _EdgeFade > 0 ? saturate(min(edgeDist.x, edgeDist.y) / _EdgeFade) : 1;

                float2 boxUV = positionOS.xz + 0.5;
                float2 uv = TRANSFORM_TEX(boxUV, _BaseMap);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                half arrival = SAMPLE_TEXTURE2D(_RevealMap, sampler_RevealMap, uv).r;
                half shown = saturate((_Reveal - arrival) / _RevealSoftness);
                half alpha = albedo.a * shown * facing * heightFade * edgeFade * _Alpha;
                clip(alpha - 0.002h);

                // 상자의 가로·세로 축을 표면에 눕혀 노멀맵을 입힌다.
                float3 tangent = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                tangent = normalize(tangent - surfaceNormal * dot(tangent, surfaceNormal));
                float3 bitangent = normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                bitangent = normalize(bitangent - surfaceNormal * dot(bitangent, surfaceNormal) - tangent * dot(bitangent, tangent));
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale * shown);
                float3 normalWS = normalize(tangent * normalTS.x + bitangent * normalTS.y + surfaceNormal * normalTS.z);

                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
                inputData.fogCoord = ComputeFogFactor(TransformWorldToHClip(positionWS).z);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = screenUV;
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo.rgb;
                surface.alpha = alpha;
                surface.normalTS = normalTS;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;

                half4 color = UniversalFragmentBlinnPhong(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = alpha;
                return color;
            }
            ENDHLSL
        }
    }
}
