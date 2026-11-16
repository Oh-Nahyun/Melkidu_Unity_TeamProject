using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 격노 연출용 머티리얼 교체 (세트1 ↔ 세트4). 전환 중에는 두 세트를 섞는 머티리얼(Elite/RageBlendLit)을 쓴다.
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

    [Tooltip("격노가 풀릴 때 세트4 → 세트1 로 돌아가는 시간(초). 0 이하면 바로 되돌린다.")]
    [SerializeField] private float _revertDuration = 1.5f;

    [Header("교체 대상")]
    [Tooltip("비워두면 자식의 모든 Renderer 를 사용한다.")]
    [SerializeField] private Renderer[] _targets;

    private readonly List<Material> _blendInstances = new List<Material>();

    private EliteRig _rig;
    private Material[][] _originalMaterials;
    private Material[][] _set4Materials;
    private Coroutine _revertRoutine;

    private bool _isSet4;
    private bool _isBlending;

    public bool IsSwapped => _isSet4;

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

    // 섞는 도중 꺼지면 코루틴이 멈추므로 목표 세트로 바로 마무리한다.
    private void OnDisable()
    {
        if (_rig != null)
        {
            _rig.Died -= OnDied;
        }

        if (_isBlending)
        {
            FinishBlend();
        }
    }

    private void OnDestroy()
    {
        DestroyBlendMaterials();
    }

    public void BeginSet4Transition()
    {
        if (_isSet4)
        {
            return;
        }

        _isSet4 = true;
        StartBlend(0f);
    }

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

    // 다시 불려도 다른 연출(사망 디졸브 등)이 바꾼 머티리얼을 덮어쓰지 않는다.
    public void CompleteSet4Transition()
    {
        if (_isSet4 && !_isBlending)
        {
            return;
        }

        _isSet4 = true;
        FinishBlend();
    }

    public void BeginSet1Transition()
    {
        if (!_isSet4)
        {
            return;
        }

        _isSet4 = false;
        StartBlend(1f);

        if (!_isBlending)
        {
            return;
        }

        if (_revertDuration <= 0f)
        {
            FinishBlend();
            return;
        }

        _revertRoutine = StartCoroutine(RevertRoutine());
    }

    // 섞는 도중 죽으면 사망 디졸브가 원본 머티리얼을 기억하기 전에 목표 세트로 마무리한다.
    private void OnDied()
    {
        if (_isBlending)
        {
            FinishBlend();
        }
    }

    private IEnumerator RevertRoutine()
    {
        float elapsed = 0f;
        while (elapsed < _revertDuration)
        {
            SetSet4Blend(1f - elapsed / _revertDuration);
            yield return null;
            elapsed += Time.deltaTime;
        }

        // FinishBlend 가 실행 중인 자기 자신을 멈추지 않도록 핸들을 먼저 비운다.
        _revertRoutine = null;
        FinishBlend();
    }

    private void StartBlend(float initialBlend)
    {
        StopRevertRoutine();
        DestroyBlendMaterials();

        if (_blendMaterial == null)
        {
            _isBlending = false;
            ApplyTargetMaterials();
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
        SetSet4Blend(initialBlend);
    }

    private void FinishBlend()
    {
        StopRevertRoutine();
        _isBlending = false;
        ApplyTargetMaterials();
        DestroyBlendMaterials();
    }

    private void StopRevertRoutine()
    {
        if (_revertRoutine != null)
        {
            StopCoroutine(_revertRoutine);
            _revertRoutine = null;
        }
    }

    private void ApplyTargetMaterials()
    {
        for (int i = 0; i < _targets.Length; i++)
        {
            _targets[i].sharedMaterials = _isSet4 ? _set4Materials[i] : _originalMaterials[i];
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
