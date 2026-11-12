#ifndef ELITE_RAGE_BLEND_INPUT_INCLUDED
#define ELITE_RAGE_BLEND_INPUT_INCLUDED

// 엘리트 격노 전환용 표면 입력.
// URP Lit 입력(LitInput.hlsl)을 그대로 쓰되, 표면 값을 만드는 InitializeStandardLitSurfaceData 만 바꿔치기한다.
// 원본 함수 이름을 잠시 다른 이름으로 돌려 놓고 포함한 뒤, 같은 이름으로 세트1/세트4 를 섞는 버전을 다시 정의한다.
// 이 파일 다음에 포함하는 URP 패스(Forward / GBuffer)는 이 버전을 호출한다.
#define InitializeStandardLitSurfaceData InitializeStandardLitSurfaceData_LitDefault
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
#undef InitializeStandardLitSurfaceData

// 세트4(격노) 텍스처. 세트1 텍스처는 URP Lit 의 _BaseMap / _SpecGlossMap / _BumpMap 을 그대로 쓴다.
// 런타임 머티리얼에만 쓰므로 SRP Batcher 용 UnityPerMaterial 버퍼 밖에 둔다.
TEXTURE2D(_RageBaseMap);
TEXTURE2D(_RageSpecGlossMap);
TEXTURE2D(_RageBumpMap);

// 0 = 세트1, 1 = 세트4.
float _RageBlend;

// 원본 엘리트 머티리얼(스페큘러 워크플로, 스펙/노멀 맵 사용)과 같은 방식으로 표면 값을 만든다. 텍스처만 두 세트를 섞는다.
inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    outSurfaceData = (SurfaceData)0;

    half blend = (half)saturate(_RageBlend);

    half4 albedoAlpha = lerp(
        SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap)),
        SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_RageBaseMap, sampler_BaseMap)),
        blend);
    outSurfaceData.alpha = Alpha(albedoAlpha.a, _BaseColor, _Cutoff);
    outSurfaceData.albedo = albedoAlpha.rgb * _BaseColor.rgb;

    half4 specGloss = lerp(
        half4(SAMPLE_TEXTURE2D(_SpecGlossMap, sampler_SpecGlossMap, uv)),
        half4(SAMPLE_TEXTURE2D(_RageSpecGlossMap, sampler_SpecGlossMap, uv)),
        blend);
    outSurfaceData.metallic = half(1.0);
    outSurfaceData.specular = specGloss.rgb;
    outSurfaceData.smoothness = specGloss.a * _Smoothness;

    outSurfaceData.normalTS = normalize(lerp(
        SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale),
        SampleNormal(uv, TEXTURE2D_ARGS(_RageBumpMap, sampler_BumpMap), _BumpScale),
        blend));

    outSurfaceData.occlusion = half(1.0);
    outSurfaceData.emission = half3(0.0, 0.0, 0.0);
}

#endif
