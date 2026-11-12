using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 엘리트가 맞을 때의 시각 연출.
// 피격 지점에 임팩트 파티클을 띄우고, 몸 전체를 단색 머티리얼로 잠깐 바꿔 번쩍이게 한다.
// 엘리트 머티리얼은 Emission 키워드가 꺼져 있어서 MaterialPropertyBlock 으로는 번쩍임을 만들 수 없다.
// 그래서 머티리얼을 잠깐 교체했다가 되돌리는 방식을 쓴다. 패링 연출은 플레이어 쪽 담당이라 여기서 다루지 않는다.
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(EliteDamageable))]
public class EliteHitEffect : MonoBehaviour
{
    [Header("임팩트 파티클")]
    [Tooltip("일반 피격 때 피격 지점에 띄울 파티클. 프리팹의 Stop Action 은 Destroy 여야 한다.")]
    [SerializeField] private ParticleSystem _hitEffectPrefab;

    [Tooltip("쌍검 공격(IsDualBlade) 피격 때 띄울 파티클. 비워두면 일반 파티클을 쓴다.")]
    [SerializeField] private ParticleSystem _dualBladeHitEffectPrefab;

    [Header("몸 번쩍임")]
    [Tooltip("번쩍일 때 모든 머티리얼 슬롯에 씌울 단색 머티리얼 (URP Unlit). 비워두면 번쩍임을 끈다.")]
    [SerializeField] private Material _flashMaterial;

    [Tooltip("번쩍이는 시간(초)")]
    [SerializeField] private float _flashDuration = 0.08f;

    [Tooltip("비워두면 자식의 SkinnedMeshRenderer / MeshRenderer 를 사용한다.")]
    [SerializeField] private Renderer[] _targets;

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

    // 사망하면 머티리얼을 즉시 원래대로 돌린다. 디졸브가 원본 머티리얼을 기억하기 전에 정리해야 한다.
    private void OnDied()
    {
        CancelFlash();
    }

    private void SpawnImpact(DamageInfo damageInfo)
    {
        ParticleSystem prefab = damageInfo.IsDualBlade && _dualBladeHitEffectPrefab != null
            ? _dualBladeHitEffectPrefab
            : _hitEffectPrefab;

        if (prefab == null)
            return;

        Quaternion rotation = damageInfo.HitDirection.sqrMagnitude > 0f
            ? Quaternion.LookRotation(damageInfo.HitDirection)
            : Quaternion.identity;

        Instantiate(prefab, damageInfo.HitPoint, rotation);
    }

    private void PlayFlash()
    {
        if (_flashMaterial == null || _targets.Length == 0)
            return;

        // 이미 번쩍이는 중이면 머티리얼은 그대로 두고 타이머만 다시 시작한다.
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
