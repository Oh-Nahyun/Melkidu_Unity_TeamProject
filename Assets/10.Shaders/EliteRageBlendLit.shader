// 엘리트 격노 전환용 셰이더.
// URP Lit 의 패스(Forward / GBuffer / Shadow / Depth)를 그대로 쓰고, 표면 값만 세트1과 세트4 텍스처를 _RageBlend 로 섞어서 만든다.
// 표효 모션 동안만 런타임 머티리얼로 쓰고, 끝나면 원래 세트4 머티리얼(URP Lit)로 돌아간다.
// 원본 엘리트 머티리얼처럼 스페큘러 워크플로이고 스펙/노멀 맵을 항상 쓴다.
Shader "Elite/RageBlendLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map (Set1)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _SpecGlossMap("Specular (RGB) Smoothness (A) (Set1)", 2D) = "white" {}
        [NoScaleOffset] _BumpMap("Normal Map (Set1)", 2D) = "bump" {}

        [NoScaleOffset] _RageBaseMap("Base Map (Set4)", 2D) = "white" {}
        [NoScaleOffset] _RageSpecGlossMap("Specular (RGB) Smoothness (A) (Set4)", 2D) = "white" {}
        [NoScaleOffset] _RageBumpMap("Normal Map (Set4)", 2D) = "bump" {}
        _RageBlend("Rage Blend", Range(0, 1)) = 0

        _Smoothness("Smoothness", Range(0, 1)) = 0.5
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2, 1)
        _BumpScale("Normal Scale", Float) = 1

        // URP Lit 입력이 읽는 나머지 값. 쓰지는 않지만 기본값을 맞춰 둔다.
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _Metallic("Metallic", Range(0, 1)) = 0
        _OcclusionStrength("Occlusion Strength", Range(0, 1)) = 1
        _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _Parallax("Parallax", Float) = 0.005
        _ClearCoatMask("Clear Coat Mask", Float) = 0
        _ClearCoatSmoothness("Clear Coat Smoothness", Float) = 0
        _DetailAlbedoMapScale("Detail Albedo Scale", Float) = 1
        _DetailNormalMapScale("Detail Normal Scale", Float) = 1
        _Surface("Surface", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        // 원본 엘리트 머티리얼과 같게 스페큘러 워크플로 + 노멀 맵으로 고정한다.
        #define _SPECULAR_SETUP 1
        #define _NORMALMAP 1
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            // PC_Renderer 는 Forward+ 다. 이 두 키워드가 없으면 추가 조명·반사 프로브·환경 반사를 받지 못해 원본 Lit 보다 어둡게 나온다.
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Assets/10.Shaders/EliteRageBlendInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }

        // Deferred 렌더러에서만 쓰는 패스다. 현재 PC_Renderer 는 Forward+ 라서 위 ForwardLit 패스로 그린다.
        Pass
        {
            Name "GBuffer"
            Tags { "LightMode" = "UniversalGBuffer" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma exclude_renderers gles3 glcore
            #pragma vertex LitGBufferPassVertex
            #pragma fragment LitGBufferPassFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _RENDER_PASS_ENABLED
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Assets/10.Shaders/EliteRageBlendInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitGBufferPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Assets/10.Shaders/EliteRageBlendInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #pragma multi_compile_instancing

            #include "Assets/10.Shaders/EliteRageBlendInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        // 노멀은 세트1 노멀 맵만 쓴다(SSAO 용 깊이·노멀이라 섞지 않아도 차이가 거의 없다).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment

            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Assets/10.Shaders/EliteRageBlendInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
