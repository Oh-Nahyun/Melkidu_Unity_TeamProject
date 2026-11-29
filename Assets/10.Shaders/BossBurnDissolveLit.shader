// 보스 사망 연출용 실사풍 불타는 디졸브 셰이더 (엔딩 화면이 타 들어가는 효과를 3D 메시에 옮긴 것).
// Elite/DissolveLit 처럼 URP Lit 의 패스를 그대로 쓰고, 알베도 · 알파 · 발광을 만드는 곳에만 불타는 수식을 끼워 넣었다.
// 타는 가장자리부터 안쪽으로 : 스스로 빛나는 얇은 불꽃 테두리 → 일렁이는 붉은 잔불이 남은 검게 그을린 띠 → 원래 몸.
// 진행도는 _Cutoff (1 = 온전함, 0 쪽으로 갈수록 타 없어짐) 이다. 알파 클리핑 기준이기도 해서 정확히 0 이면 다시 다 보이므로,
// 다 탄 뒤에는 0 보다 조금 큰 값에서 멈추고 렌더러를 끈다 (BossDeathCinematic).
Shader "Boss/BurnDissolveLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        _Cutoff("Dissolve Amount", Range(0, 1)) = 1
        [NoScaleOffset] _NoiseTexture("Burn Noise Texture", 2D) = "white" {}
        _NoiseScale("Noise Scale", Float) = 3

        _Edge_Size("Flame Edge Width", Range(0, 0.1)) = 0.018
        [HDR] _Edge_Color("Flame Edge Color", Color) = (8, 2.6, 0.45, 1)
        _CharWidth("Char Band Width", Range(0, 0.4)) = 0.12
        _CharColor("Char Color", Color) = (0.025, 0.012, 0.01, 1)
        [HDR] _CharGlowColor("Char Ember Glow Color", Color) = (1.6, 0.22, 0.04, 1)
        _CharGlowScale("Char Ember Noise Scale", Float) = 9
        _CharGlowSpeed("Char Ember Flicker Speed", Float) = 1.6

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
        // 항상 스페큘러 워크플로 + 알파 클리핑으로 쓴다.
        #define _SPECULAR_SETUP 1
        #define _ALPHATEST_ON 1

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

        // 불타는 효과 전용 값. URP Lit 의 UnityPerMaterial 버퍼 밖에 둔다 (SRP Batcher 를 쓰지 않는다. 사망 연출 하나뿐이다).
        TEXTURE2D(_NoiseTexture);
        SAMPLER(sampler_NoiseTexture);
        float _NoiseScale;
        float _Edge_Size;
        float4 _Edge_Color;
        float _CharWidth;
        float4 _CharColor;
        float4 _CharGlowColor;
        float _CharGlowScale;
        float _CharGlowSpeed;

        // 남은 정도 (1 = 남음, 0 = 타 없어짐), 불꽃 테두리 띠, 그을린 띠 (테두리 안쪽까지)
        void GetBurnBands(float2 uv, float amount, out half visible, out half flame, out half charred)
        {
            half noise = SAMPLE_TEXTURE2D(_NoiseTexture, sampler_NoiseTexture, uv * _NoiseScale).r;
            visible = step(noise, (half)amount);
            flame = visible - step(noise, (half)(amount - _Edge_Size));
            charred = visible - step(noise, (half)(amount - _Edge_Size - _CharWidth));
        }

        // 그을린 띠는 어둡게 칠하고, 남는 곳만 알파 1 로 둔다
        half4 SampleBurnAlbedoAlpha(float2 uv, float dissolveAmount, TEXTURE2D_PARAM(albedoAlphaMap, sampler_albedoAlphaMap))
        {
            half4 albedo = half4(SAMPLE_TEXTURE2D(albedoAlphaMap, sampler_albedoAlphaMap, uv));
            half visible, flame, charred;
            GetBurnBands(uv, dissolveAmount, visible, flame, charred);

            albedo.rgb = lerp(albedo.rgb, (half3)_CharColor.rgb, charred);
            albedo.a = visible;
            return albedo;
        }

        // 불꽃 테두리는 스스로 빛나고, 그을린 띠에는 붉은 잔불이 일렁인다 (빛 없이도 보이게 발광으로 낸다)
        half3 SampleBurnEmission(float2 uv, float dissolveAmount)
        {
            half visible, flame, charred;
            GetBurnBands(uv, dissolveAmount, visible, flame, charred);

            float2 flickerUv = uv * _CharGlowScale + float2(_Time.y * _CharGlowSpeed * 0.07, _Time.y * _CharGlowSpeed * 0.11);
            half ember = SAMPLE_TEXTURE2D(_NoiseTexture, sampler_NoiseTexture, flickerUv).r;
            half emberGlow = saturate((ember - 0.45h) * 2.5h) * (charred - flame);

            return flame * (half3)_Edge_Color.rgb + emberGlow * (half3)_CharGlowColor.rgb;
        }

        // 이 줄 이후 URP Lit 입력이 부르는 SampleAlbedoAlpha · SampleEmission 이 불타는 버전으로 바뀐다.
        #define SampleAlbedoAlpha(uv, textureArgs) SampleBurnAlbedoAlpha(uv, _Cutoff, textureArgs)
        #define SampleEmission(uv, emissionColor, textureArgs) SampleBurnEmission(uv, _Cutoff)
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
