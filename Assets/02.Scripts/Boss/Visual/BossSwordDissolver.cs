using System.Collections.Generic;
using UnityEngine;

// 검 오브젝트를 디졸브(가장자리부터 타들어 가며 사라지기 / 생겨나기)로 보여 주는 도우미.
// 검의 메시 렌더러 머티리얼을 디졸브 머티리얼(Elite/DissolveLit 셰이더) 복사본으로 잠시 바꾸고, 검의 텍스처·색을 옮겨 담는다.
// 연출이 끝나면 Restore 로 원래 머티리얼을 되돌리고 만든 복사본을 지운다.
public class BossSwordDissolver
{
    /// <summary>
    /// 디졸브 셰이더의 보이는 정도 (1 = 온전함, 0 = 완전히 사라짐)
    /// </summary>
    private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");

    /// <summary>
    /// 원래 검 머티리얼에서 옮겨 담을 텍스처·색 프로퍼티 (URP Lit / 기본 셰이더)
    /// </summary>
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private readonly List<Renderer> _renderers = new List<Renderer>();
    private readonly List<Material[]> _originalMaterials = new List<Material[]>();
    private readonly List<Material> _createdMaterials = new List<Material>();

    // target 아래 메시 렌더러의 머티리얼을 dissolveTemplate 복사본으로 바꾼다. 빛 꼬리·파티클 렌더러는 건드리지 않는다
    public BossSwordDissolver(GameObject target, Material dissolveTemplate)
    {
        if (target == null || dissolveTemplate == null) return;

        foreach (Renderer swordRenderer in target.GetComponentsInChildren<Renderer>(true))
        {
            if (swordRenderer is not MeshRenderer && swordRenderer is not SkinnedMeshRenderer) continue;

            Material[] originals = swordRenderer.sharedMaterials;
            var dissolveMaterials = new Material[originals.Length];

            for (int i = 0; i < originals.Length; i++)
            {
                dissolveMaterials[i] = CreateDissolveMaterial(dissolveTemplate, originals[i]);
                _createdMaterials.Add(dissolveMaterials[i]);
            }

            _renderers.Add(swordRenderer);
            _originalMaterials.Add(originals);
            swordRenderer.sharedMaterials = dissolveMaterials;
        }
    }

    // 1 이면 온전하고, 0 이면 완전히 사라진다
    public void SetVisibility(float visibility)
    {
        float cutoff = Mathf.Clamp01(visibility);

        foreach (Material material in _createdMaterials)
        {
            material.SetFloat(CutoffId, cutoff);
        }
    }

    // 바꾼 렌더러를 켜거나 끈다. 디졸브 셰이더는 보이는 정도가 정확히 0 이면 알파 클리핑이 꺼져 다시 다 보이므로,
    // 다 사라진 뒤에도 남겨 둘 때는 렌더러를 끈다 (보스 사망 연출)
    public void SetRenderersEnabled(bool isEnabled)
    {
        foreach (Renderer target in _renderers)
        {
            if (target != null)
                target.enabled = isEnabled;
        }
    }

    // 원래 머티리얼을 되돌리고 만든 복사본을 지운다 (꺼 둔 렌더러도 다시 켠다)
    public void Restore()
    {
        for (int i = 0; i < _renderers.Count; i++)
        {
            if (_renderers[i] != null)
            {
                _renderers[i].sharedMaterials = _originalMaterials[i];
                _renderers[i].enabled = true;
            }
        }

        foreach (Material material in _createdMaterials)
        {
            if (material != null)
                Object.Destroy(material);
        }

        _renderers.Clear();
        _originalMaterials.Clear();
        _createdMaterials.Clear();
    }

    private static Material CreateDissolveMaterial(Material template, Material original)
    {
        var material = new Material(template) { hideFlags = HideFlags.DontSave };

        if (original == null) return material;

        if (original.HasProperty(BaseMapId))
            material.SetTexture(BaseMapId, original.GetTexture(BaseMapId));
        else if (original.HasProperty(MainTexId))
            material.SetTexture(BaseMapId, original.GetTexture(MainTexId));

        if (original.HasProperty(BaseColorId))
            material.SetColor(BaseColorId, original.GetColor(BaseColorId));
        else if (original.HasProperty(ColorId))
            material.SetColor(BaseColorId, original.GetColor(ColorId));

        return material;
    }
}
