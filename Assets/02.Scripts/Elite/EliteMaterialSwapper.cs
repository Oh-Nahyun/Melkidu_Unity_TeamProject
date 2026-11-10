using System;
using UnityEngine;

// 격노 연출용 런타임 머티리얼 교체 (세트1 → 세트4).
// 엘리트는 머티리얼이 body / weapons 두 종류뿐이라 이름으로 슬롯을 구분한다.
public class EliteMaterialSwapper : MonoBehaviour
{
    [Header("세트4 머티리얼")]
    [Tooltip("M_body_set_4")]
    [SerializeField] private Material _bodyMaterial;

    [Tooltip("M_weapons_set_4")]
    [SerializeField] private Material _weaponMaterial;

    [Header("교체 대상")]
    [Tooltip("비워두면 자식의 모든 Renderer 를 사용한다.")]
    [SerializeField] private Renderer[] _targets;

    private Material[][] _originalMaterials;
    private bool _swapped;

    public bool IsSwapped => _swapped;

    private void Awake()
    {
        if (_targets == null || _targets.Length == 0)
        {
            _targets = GetComponentsInChildren<Renderer>(true);
        }

        _originalMaterials = new Material[_targets.Length][];
        for (int i = 0; i < _targets.Length; i++)
        {
            _originalMaterials[i] = _targets[i].sharedMaterials;
        }

        if (_bodyMaterial == null && _weaponMaterial == null)
        {
            Debug.LogWarning("[EliteMaterialSwapper] 세트4 머티리얼이 지정되지 않았습니다.", this);
        }
    }

    // 세트4로 교체한다. 한 번만 적용된다.
    public void ApplySet4()
    {
        if (_swapped)
        {
            return;
        }

        _swapped = true;

        for (int i = 0; i < _targets.Length; i++)
        {
            Material[] materials = _originalMaterials[i];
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

            _targets[i].sharedMaterials = swapped;
        }
    }

    private static bool HasName(Material material, string keyword)
    {
        return material.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
