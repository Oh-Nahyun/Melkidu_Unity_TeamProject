using UnityEngine;

// 런타임 머티리얼(디졸브, 격노 섞기)에 원본 머티리얼의 표면 값을 옮기는 공용 헬퍼.
public static class EliteMaterialUtility
{
    public static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    public static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
    public static readonly int SpecGlossMapId = Shader.PropertyToID("_SpecGlossMap");
    public static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    public static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
    public static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");

    // 기본 색·스페큘러 색·스무스니스·노멀 세기를 복사한다.
    public static void CopySurfaceValues(Material source, Material target)
    {
        CopyColor(source, target, BaseColorId);
        CopyColor(source, target, SpecColorId);
        CopyFloat(source, target, SmoothnessId);
        CopyFloat(source, target, BumpScaleId);
    }

    public static void CopyTexture(Material source, int sourceId, Material target, int targetId)
    {
        if (source.HasProperty(sourceId) && target.HasProperty(targetId))
        {
            target.SetTexture(targetId, source.GetTexture(sourceId));
        }
    }

    public static void CopyColor(Material source, Material target, int propertyId)
    {
        if (source.HasProperty(propertyId) && target.HasProperty(propertyId))
        {
            target.SetColor(propertyId, source.GetColor(propertyId));
        }
    }

    public static void CopyFloat(Material source, Material target, int propertyId)
    {
        if (source.HasProperty(propertyId) && target.HasProperty(propertyId))
        {
            target.SetFloat(propertyId, source.GetFloat(propertyId));
        }
    }

    public static void SetKeyword(Material material, string keyword, bool enabled)
    {
        if (enabled)
        {
            material.EnableKeyword(keyword);
        }
        else
        {
            material.DisableKeyword(keyword);
        }
    }
}
