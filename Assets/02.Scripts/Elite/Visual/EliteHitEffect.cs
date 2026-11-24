using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 엘리트 피격 연출. 엘리트 머티리얼은 Emission 키워드가 꺼져 있어, 번쩍임은 머티리얼을 잠깐 교체해서 만든다.
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(EliteDamageable))]
public class EliteHitEffect : MonoBehaviour
{
    [Header("임팩트 파티클")]
    [Tooltip("일반 피격 때 피격 지점에 띄울 파티클. 프리팹의 Stop Action 은 Destroy 여야 한다.")]
    [SerializeField] private ParticleSystem _hitEffectPrefab;

    [Tooltip("쌍검 공격(IsDualBlade) 피격 때 띄울 파티클. 비워두면 일반 파티클을 쓴다.")]
    [SerializeField] private ParticleSystem _dualBladeHitEffectPrefab;

    [Header("그로기 딜타임")]
    [Tooltip("그로기 중 피격 때 띄울 파티클. 비워두면 일반·쌍검 파티클을 키워서 쓴다.")]
    [SerializeField] private ParticleSystem _groggyHitEffectPrefab;

    [Tooltip("그로기 중 피격 파티클 크기 배율")]
    [SerializeField, Min(1f)] private float _groggyHitEffectScale = 1.8f;

    [Header("몸 번쩍임")]
    [Tooltip("번쩍일 때 모든 머티리얼 슬롯에 씌울 단색 머티리얼 (URP Unlit). 비워두면 번쩍임을 끈다.")]
    [SerializeField] private Material _flashMaterial;

    [Tooltip("번쩍이는 시간(초)")]
    [SerializeField] private float _flashDuration = 0.08f;

    private Renderer[] _targets;

    private EliteRig _rig;
    private EliteDamageable _damageable;

    private readonly List<Material> _materialBuffer = new List<Material>();
    private Material[][] _savedMaterials;
    private WaitForSeconds _flashWait;
    private Coroutine _flashRoutine;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _damageable = GetComponent<EliteDamageable>();

        if (_targets == null || _targets.Length == 0)
        {
            _targets = FindBodyRenderers();
        }

        if (_flashDuration <= 0f || float.IsNaN(_flashDuration) || float.IsInfinity(_flashDuration))
        {
            Debug.LogError($"{nameof(EliteHitEffect)}: _flashDuration은 0보다 큰 유한한 값이어야 합니다.", this);
            _flashMaterial = null;
            return;
        }

        _flashWait = new WaitForSeconds(_flashDuration);
    }

    private void OnEnable()
    {
        _damageable.Damaged += OnDamaged;
        _rig.Died += OnDied;
    }

    private void OnDisable()
    {
        _damageable.Damaged -= OnDamaged;
        _rig.Died -= OnDied;

        CancelFlash();
    }

    private void OnDamaged(DamageInfo damageInfo)
    {
        SpawnImpact(damageInfo);

        // 치명타는 곧바로 사망 디졸브로 넘어가므로 번쩍임을 건너뛴다.
        if (_damageable.Health > 0f)
        {
            PlayFlash();
        }
    }

    // 디졸브가 원본 머티리얼을 기억하기 전에 되돌려야 한다.
    private void OnDied()
    {
        CancelFlash();
    }

    private void SpawnImpact(DamageInfo damageInfo)
    {
        bool isGroggy = _rig.ParryStack != null && _rig.ParryStack.IsGroggy;
        ParticleSystem prefab = GetImpactPrefab(damageInfo, isGroggy);

        if (prefab != null)
        {
            Quaternion rotation = damageInfo.HitDirection.sqrMagnitude > 0f
                ? Quaternion.LookRotation(damageInfo.HitDirection)
                : Quaternion.identity;

            ParticleSystem impact = Instantiate(prefab, damageInfo.HitPoint, rotation);
            if (isGroggy)
            {
                EliteVfx.ApplyScale(impact.gameObject, _groggyHitEffectScale);
            }
        }

        if (isGroggy && _rig.Sound != null)
        {
            _rig.Sound.PlayGroggyHit(damageInfo.HitPoint);
        }
    }

    private ParticleSystem GetImpactPrefab(DamageInfo damageInfo, bool isGroggy)
    {
        if (isGroggy && _groggyHitEffectPrefab != null)
            return _groggyHitEffectPrefab;

        return damageInfo.IsDualBlade && _dualBladeHitEffectPrefab != null
            ? _dualBladeHitEffectPrefab
            : _hitEffectPrefab;
    }

    private void PlayFlash()
    {
        if (_flashMaterial == null || _targets.Length == 0)
            return;

        if (_flashRoutine != null)
        {
            StopCoroutine(_flashRoutine);
        }
        else
        {
            ApplyFlashMaterials();
        }

        _flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        yield return _flashWait;

        _flashRoutine = null;
        RestoreMaterials();
    }

    private void CancelFlash()
    {
        if (_flashRoutine == null)
            return;

        StopCoroutine(_flashRoutine);
        _flashRoutine = null;
        RestoreMaterials();
    }

    private void ApplyFlashMaterials()
    {
        _savedMaterials = new Material[_targets.Length][];

        for (int i = 0; i < _targets.Length; i++)
        {
            Renderer targetRenderer = _targets[i];
            if (targetRenderer == null)
                continue;

            targetRenderer.GetSharedMaterials(_materialBuffer);
            _savedMaterials[i] = _materialBuffer.ToArray();

            var flashMaterials = new Material[_materialBuffer.Count];
            Array.Fill(flashMaterials, _flashMaterial);
            targetRenderer.sharedMaterials = flashMaterials;
        }
    }

    // 번쩍이는 동안 다른 쪽(격노 머티리얼 교체 등)이 머티리얼을 바꿨다면 그 결과를 덮어쓰지 않는다.
    private void RestoreMaterials()
    {
        if (_savedMaterials == null)
            return;

        for (int i = 0; i < _targets.Length; i++)
        {
            Renderer targetRenderer = _targets[i];
            if (targetRenderer == null || _savedMaterials[i] == null)
                continue;

            targetRenderer.GetSharedMaterials(_materialBuffer);
            if (_materialBuffer.Count == 0 || _materialBuffer[0] != _flashMaterial)
                continue;

            targetRenderer.sharedMaterials = _savedMaterials[i];
        }

        _savedMaterials = null;
    }

    // 파티클 렌더러와 런타임으로 만드는 예고 메시를 피하려고 몸/무기 메시 렌더러만 모은다.
    private Renderer[] FindBodyRenderers()
    {
        var found = new List<Renderer>();
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);

        foreach (Renderer candidate in renderers)
        {
            if (candidate is SkinnedMeshRenderer || candidate is MeshRenderer)
            {
                found.Add(candidate);
            }
        }

        return found.ToArray();
    }
}
