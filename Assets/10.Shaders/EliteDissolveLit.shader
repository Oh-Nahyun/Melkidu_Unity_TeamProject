// 엘리트 사망 디졸브용 셰이더.
// URP Lit 의 패스(Forward / GBuffer / Shadow / Depth)를 그대로 쓰고, 알베도·알파를 만드는 곳에만 디졸브 수식을 끼워 넣었다.
// 노이즈/테두리 수식은 AssetStore 의 DissolveFx 그래프와 같고, 스페큘러·스무스니스·노멀은 원본 머티리얼 값을 그대로 받는다.
// DissolveFx 그래프는 Specular/Smoothness 가 0 으로 고정이라, 스페큘러에 의존하는 격노(세트4) 색이 디졸브 때 어두워졌다.
// 디졸브 진행도는 DissolveFx 와 같은 _Cutoff (1 = 온전함, 0 = 완전히 사라짐) 이다.
Shader "Elite/DissolveLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        _Cutoff("Dissolve Amount", Range(0, 1)) = 1
        [NoScaleOffset] _NoiseTexture("Noise Texture", 2D) = "white" {}
        _NoiseScale("Noise Scale", Float) = 2
        _Edge_Size("Edge Size", Range(0, 0.2)) = 0.074
        [HDR] _Edge_Color("Edge Color", Color) = (11.98, 4.14, 0, 0)

        _Smoothness("Smoothness", Range(0, 1)) = 0.5
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2, 1)
        [NoScaleOffset] _SpecGlossMap("Specular (RGB) Smoothness (A)", 2D) = "white" {}
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1

        // URP Lit 입력이 읽는 나머지 값. 쓰지는 않지만 기본값을 맞춰 둔다.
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
        // 항상 스페큘러 워크플로 + 알파 클리핑으로 쓴다. (원본 엘리트 머티리얼이 _SPECULAR_SETUP 이다)
        #define _SPECULAR_SETUP 1
        #define _ALPHATEST_ON 1

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

        // 디졸브 전용 값. URP Lit 의 UnityPerMaterial 버퍼 밖에 둔다(SRP Batcher 를 쓰지 않는다. 사망 연출 하나뿐이다).
        TEXTURE2D(_NoiseTexture);
        SAMPLER(sampler_NoiseTexture);
        float _NoiseScale;
        float _Edge_Size;
        float4 _Edge_Color;

        // _Cutoff 가 디졸브 진행도이자 알파 클리핑 기준이다. 남는 곳 알파=1, 사라지는 곳 알파=0 이라 _Cutoff 가 0 보다 크면 알파 0 인 곳이 잘린다.
        // 수식은 DissolveFx 그래프와 같다. step(noise, amount) 은 amount 가 noise 이상일 때 1 이다.
        // _Cutoff 는 URP Lit 입력(LitInput.hlsl)이 선언하므로, 호출하는 쪽에서 값을 넘겨 받는다.
        half4 SampleDissolveAlbedoAlpha(float2 uv, float dissolveAmount, TEXTURE2D_PARAM(albedoAlphaMap, sampler_albedoAlphaMap))
        {
            half4 albedo = half4(SAMPLE_TEXTURE2D(albedoAlphaMap, sampler_albedoAlphaMap, uv));
            half4 noise = SAMPLE_TEXTURE2D(_NoiseTexture, sampler_NoiseTexture, uv * _NoiseScale);

            half amount = (half)dissolveAmount;
            half4 visible = step(noise, amount.xxxx);
            half4 inner = step(noise, (amount - (half)_Edge_Size).xxxx);
            half4 band = visible - inner;

            albedo.rgb += (band * (half4)_Edge_Color).rgb;
            albedo.a = visible.x;
            return albedo;
        }

        // 이 줄 이후 URP Lit 입력이 부르는 SampleAlbedoAlpha 가 디졸브 버전으로 바뀐다.
        #define SampleAlbedoAlpha(uv, textureArgs) SampleDissolveAlbedoAlpha(uv, _Cutoff, textureArgs)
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

            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local_fragment _ _METALLICSPECGLOSSMAP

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

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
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

            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local_fragment _ _METALLICSPECGLOSSMAP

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

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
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

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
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

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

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

            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
