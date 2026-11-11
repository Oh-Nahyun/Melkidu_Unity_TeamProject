using UnityEngine;
using UnityEngine.Rendering;

// 런타임에 만드는 반투명 이펙트 재질 (예고 표시, 검기).
// 프로젝트에 머티리얼 에셋을 추가하지 않기 위해 공통으로 쓴다.
public static class EliteEffectMaterial
{
    // additive 가 true 면 빛이 더해지는 발광 느낌, false 면 일반 반투명.
    public static Material CreateTransparent(Shader shader, string name, bool additive)
    {
        var material = new Material(shader)
        {
            name = name,
            hideFlags = HideFlags.DontSave,
        };

        material.SetOverrideTag("RenderType", "Transparent");
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.SetFloat("_AlphaClip", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.DisableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)RenderQueue.Transparent;

        return material;
    }
}
