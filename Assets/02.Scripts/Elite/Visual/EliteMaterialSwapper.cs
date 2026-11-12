using System;
using System.Collections.Generic;
using UnityEngine;

// 격노 연출용 런타임 머티리얼 교체 (세트1 → 세트4).
// 표효 모션 동안 세트1과 세트4 텍스처를 섞는 머티리얼(Elite/RageBlendLit)로 서서히 바꾸고, 끝나면 세트4 머티리얼로 교체한다.
// 엘리트는 머티리얼이 body / weapons 두 종류뿐이라 이름으로 슬롯을 구분한다.
public class EliteMaterialSwapper : MonoBehaviour
{
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int SpecGlossMapId = Shader.PropertyToID("_SpecGlossMap");
    private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
    private static readonly int RageBaseMapId = Shader.PropertyToID("_RageBaseMap");
    private static readonly int RageSpecGlossMapId = Shader.PropertyToID("_RageSpecGlossMap");
    private static readonly int RageBumpMapId = Shader.PropertyToID("_RageBumpMap");
    private static readonly int RageBlendId = Shader.PropertyToID("_RageBlend");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");

    [Header("세트4 머티리얼")]
    [Tooltip("M_body_set_4")]
    [SerializeField] private Material _bodyMaterial;

    [Tooltip("M_weapons_set_4")]
    [SerializeField] private Material _weaponMaterial;

    [Header("격노 전환")]
    [Tooltip("세트1 → 세트4 를 서서히 섞을 때 쓰는 머티리얼 (Elite/RageBlendLit 셰이더, M_EliteRageBlendLit). 비워두면 바로 교체한다.")]
    [SerializeField] private Material _blendMaterial;

    [Header("교체 대상")]
    [Tooltip("비워두면 자식의 모든 Renderer 를 사용한다.")]
    [SerializeField] private Renderer[] _targets;

    private readonly List<Material> _blendInstances = new List<Material>();

    private EliteRig _rig;
    private Material[][] _originalMaterials;
    private Material[][] _set4Materials;
    private bool _swapped;
    private bool _isBlending;

    public bool IsSwapped => _swapped;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();

        if (_targets == null || _targets.Length == 0)
        {
            _targets = GetComponentsInChildren<Renderer>(true);
        }

        _originalMaterials = new Material[_targets.Length][];
        _set4Materials = new Material[_targets.Length][];
        for (int i = 0; i < _targets.Length; i++)
        {
            _originalMaterials[i] = _targets[i].sharedMaterials;
            _set4Materials[i] = BuildSet4Materials(_originalMaterials[i]);
        }

        if (_bodyMaterial == null && _weaponMaterial == null)
        {
            Debug.LogWarning("[EliteMaterialSwapper] 세트4 머티리얼이 지정되지 않았습니다.", this);
        }
    }

    private void OnEnable()
    {
        if (_rig != null)
        {
            _rig.Died += OnDied;
        }
    }

    private void OnDisable()
    {
        if (_rig != null)
        {
            _rig.Died -= OnDied;
        }
    }

    private void OnDestroy()
    {
        DestroyBlendMaterials();
    }

    // 표효 시작. 세트1과 세트4 를 섞는 머티리얼로 바꾼다. 한 번만 적용된다.
    // 섞는 머티리얼이 없으면 바로 세트4 로 교체한다.
    public void BeginSet4Transition()
    {
        if (_swapped)
        {
            return;
        }

        _swapped = true;

        if (_blendMaterial == null)
        {
            ApplySet4Materials();
            return;
        }

        for (int i = 0; i < _targets.Length; i++)
        {
            Material[] originals = _originalMaterials[i];
            Material[] set4 = _set4Materials[i];
            var blended = new Material[originals.Length];

            for (int j = 0; j < originals.Length; j++)
            {
                blended[j] = originals[j] != null && set4[j] != originals[j]
                    ? CreateBlendMaterial(originals[j], set4[j])
                    : originals[j];
            }

            _targets[i].sharedMaterials = blended;
        }

        _isBlending = true;
        SetSet4Blend(0f);
    }

    // 세트4 로 바뀐 정도. 0 = 세트1, 1 = 세트4. 표효 진행도에 맞춰 매 프레임 호출한다.
    public void SetSet4Blend(float blend)
    {
        if (!_isBlending)
        {
            return;
        }

        float clamped = Mathf.Clamp01(blend);
        for (int i = 0; i < _blendInstances.Count; i++)
        {
            _blendInstances[i].SetFloat(RageBlendId, clamped);
        }
    }

    // 전환을 끝내고 세트4 머티리얼로 교체한다. 표효가 끝나거나 표효 중 사망하면 호출된다.
    // 이미 끝난 뒤에 다시 불려도 다른 연출(사망 디졸브 등)이 바꾼 머티리얼을 덮어쓰지 않는다.
    public void CompleteSet4Transition()
    {
        if (!_swapped)
        {
            _swapped = true;
            ApplySet4Materials();
            return;
        }

        if (!_isBlending)
        {
            return;
        }

        _isBlending = false;
        ApplySet4Materials();
        DestroyBlendMaterials();
    }

    // 표효 중에 죽으면 사망 디졸브가 원본 머티리얼을 기억하기 전에 세트4 로 마무리한다.
    private void OnDied()
    {
        if (_isBlending)
        {
            CompleteSet4Transition();
        }
    }

    private void ApplySet4Materials()
    {
        for (int i = 0; i < _targets.Length; i++)
        {
            _targets[i].sharedMaterials = _set4Materials[i];
        }
    }

    private Material[] BuildSet4Materials(Material[] materials)
    {
        var swapped = new Material[materials.Length];

        for (int j = 0; j < materials.Length; j++)
        {
            Material material = materials[j];

            if (material == null)
            {
                swapped[j] = null;
                continue;
            }

            if (_bodyMaterial != null && HasName(material, "body"))
            {
                swapped[j] = _bodyMaterial;
            }
            else if (_weaponMaterial != null && HasName(material, "weapon"))
            {
                swapped[j] = _weaponMaterial;
            }
            else
            {
                swapped[j] = material;
            }
        }

        return swapped;
    }

    // 세트1 머티리얼의 표면 값에 세트4 텍스처를 더한 섞기용 머티리얼을 만든다.
    private Material CreateBlendMaterial(Material set1, Material set4)
    {
        var blend = new Material(_blendMaterial)
        {
            hideFlags = HideFlags.DontSave,
        };

        CopyTexture(set1, BaseMapId, blend, BaseMapId);
        CopyTexture(set1, SpecGlossMapId, blend, SpecGlossMapId);
        CopyTexture(set1, BumpMapId, blend, BumpMapId);
        CopyTexture(set4, BaseMapId, blend, RageBaseMapId);
        CopyTexture(set4, SpecGlossMapId, blend, RageSpecGlossMapId);
        CopyTexture(set4, BumpMapId, blend, RageBumpMapId);

        CopyColor(set1, blend, BaseColorId);
        CopyColor(set1, blend, SpecColorId);
        CopyFloat(set1, blend, SmoothnessId);
        CopyFloat(set1, blend, BumpScaleId);

        _blendInstances.Add(blend);
        return blend;
    }

    private void DestroyBlendMaterials()
    {
        for (int i = 0; i < _blendInstances.Count; i++)
        {
            if (_blendInstances[i] != null)
            {
                Destroy(_blendInstances[i]);
            }
        }

        _blendInstances.Clear();
    }

    private static void CopyTexture(Material source, int sourceId, Material target, int targetId)
    {
        if (source.HasProperty(sourceId))
        {
            target.SetTexture(targetId, source.GetTexture(sourceId));
        }
    }

    private static void CopyColor(Material source, Material target, int propertyId)
    {
        if (source.HasProperty(propertyId))
        {
            target.SetColor(propertyId, source.GetColor(propertyId));
        }
    }

    private static void CopyFloat(Material source, Material target, int propertyId)
    {
        if (source.HasProperty(propertyId))
        {
            target.SetFloat(propertyId, source.GetFloat(propertyId));
        }
    }

    private static bool HasName(Material material, string keyword)
    {
        return material.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
