// 엘리트가 던지는 돌. 스캔 돌 텍스처의 일부(_Crop)를 물체 공간 3방향 투영으로 입혀, 굴러도 옆면·바닥이 늘어나지 않는다.
// _TriSize 는 투영 한 장이 덮는 물체 공간 크기다. 돌 전체를 한 장으로 덮게 잡아 반복 무늬가 생기지 않게 한다.
// _EmissionMap(R = 틈새) 과 _EmissionColor 로 틈새를 용암처럼 빛나게 하고, _Char 로 표면을 그을린다. 둘 다 0 이면 일반 돌이다.
Shader "Melkidu/VFX/EliteRockTriplanar"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Crop ("Crop (xy = 크기, zw = 시작)", Vector) = (1, 1, 0, 0)
        _TriSize ("Projection Size", Float) = 1.25
        _BlendSharpness ("Blend Sharpness", Range(1, 16)) = 6
        _Smoothness ("Smoothness", Range(0, 1)) = 0.15
        _EmissionMap ("Emission Mask (R)", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionFlicker ("Emission Flicker", Range(0, 1)) = 0
        _Char ("Char", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            float4 _Crop;
            float _TriSize;
            half _BlendSharpness;
            half _Smoothness;
            half4 _EmissionColor;
            half _EmissionFlicker;
            half _Char;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            // 투영 한 장 좌표(-0.5~0.5 → 0~1)를 잘라 둔 텍스처 영역으로 옮긴다. 영역 밖은 가장자리 값을 쓴다.
            float2 CropUV(float2 p)
            {
                float2 uv = saturate(p / _TriSize + 0.5);
                return uv * _Crop.xy + _Crop.zw;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalOS);
                float3 w = pow(abs(n), _BlendSharpness);
                w /= (w.x + w.y + w.z);
                float3 s = sign(n);

                // 면 방향에 따라 가로를 뒤집어 반대편 면의 무늬가 거울상이 되지 않게 한다.
                float3 p = input.positionOS;
                float2 uvX = CropUV(float2(p.z * s.x, p.y));
                float2 uvY = CropUV(float2(p.x * s.y, p.z));
                float2 uvZ = CropUV(float2(p.x * -s.z, p.y));

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb * w.x
                    + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb * w.y
                    + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb * w.z;

                half emissionMask = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uvX).r * w.x
                    + SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uvY).r * w.y
                    + SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uvZ).r * w.z;

                // 화이트아웃 블렌드로 3방향 노멀을 합친다.
                half3 tnX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                half3 tnY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                half3 tnZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);
                tnX.x *= s.x;
                tnY.x *= s.y;
                tnZ.x *= -s.z;
                tnX = half3(tnX.xy + n.zy, abs(tnX.z) * n.x);
                tnY = half3(tnY.xy + n.xz, abs(tnY.z) * n.y);
                tnZ = half3(tnZ.xy + n.xy, abs(tnZ.z) * n.z);
                float3 normalOS = normalize(tnX.zyx * w.x + tnY.xzy * w.y + tnZ.xyz * w.z);
                float3 normalWS = normalize(TransformObjectToWorldNormal(normalOS));

                albedo *= _BaseColor.rgb;
                albedo = lerp(albedo, albedo * albedo * 0.6, _Char);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                // 틈새 빛이 물체마다 조금씩 다르게 일렁이게 한다.
                float seed = dot(UNITY_MATRIX_M._m03_m13_m23, float3(1.7, 3.1, 5.3));
                half flicker = 1 - _EmissionFlicker * (0.5 + 0.5 * sin(_Time.y * 13 + seed) * sin(_Time.y * 7.3 + seed * 2));

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.alpha = 1;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.emission = _EmissionColor.rgb * emissionMask * flicker;

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half4 frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
