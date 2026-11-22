using System.Collections;
using UnityEngine;

// 원거리 공격(범위 효과·투사체)을 패링했을 때 "받아쳤다"는 느낌을 주는 연출. 근거리 낫 패링은 기존대로 패링 누적·경직 연출을 쓴다.
// - 받아친 자리에서 엘리트 쪽으로 흙 파편·불씨가 튕겨 나가고, 짧고 날카로운 카메라 흔들림과 받아치는 소리가 난다.
// - 범위 공격은 꺼진 땅 효과 자리에 흙먼지를 남기고, 엘리트가 뒤로 밀리며 움찔한다 (공격 모션은 끊지 않는다).
// - 투사체는 엘리트가 멀리 있을 수 있어 엘리트는 움찔하지 않는다.
[RequireComponent(typeof(EliteRig))]
public class EliteParryFeedback : MonoBehaviour
{
    private const float VfxLifetime = 2f;

    // 이보다 짧은 방향은 방향을 정할 수 없는 것으로 본다.
    private const float MinDirectionSqr = 0.0001f;

    [Header("받아친 자리")]
    [Tooltip("받아친 자리에서 엘리트 쪽(로컬 z+)으로 튕겨 나가는 흙 파편·불씨 효과 (VFX_EliteParryDeflect)")]
    [SerializeField] private GameObject _deflectVfx;

    [Tooltip("받아친 효과 크기 배율. 엘리트 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _deflectVfxScale = 1f;

    [Tooltip("받아칠 때 일으킬 카메라 흔들림 (CS_Light 권장). 엘리트 반대쪽으로 밀리듯 흔든다. 비우면 흔들지 않는다.")]
    [SerializeField] private CameraShakePreset _cameraShake;

    [Tooltip("카메라 흔들림 세기 배율")]
    [SerializeField, Min(0f)] private float _cameraShakeStrength = 1f;

    [Header("범위 공격")]
    [Tooltip("범위 공격을 받아쳐 땅 효과가 꺼질 때, 그 자리에 남기는 흙먼지 (VFX_EliteParryDust). 공격 반지름에 맞춰 키운다.")]
    [SerializeField] private GameObject _residualDustVfx;

    [Tooltip("범위 공격을 받아쳤을 때 엘리트가 뒤로 밀리는 거리 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다. 0 이면 밀리지 않는다.")]
    [SerializeField, Min(0f)] private float _recoilDistance = 0.4f;

    [Tooltip("뒤로 밀리는 데 걸리는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _recoilDuration = 0.25f;

    private EliteRig _rig;
    private Coroutine _recoilRoutine;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    private void OnDisable()
    {
        StopRecoil();
    }

    // 범위 공격(솟구치기·대지 빔·점프 내려찍기 등)을 받아쳤을 때.
    public void PlayAreaParry(EliteAttackData attack, in ParryContext context)
    {
        Vector3 parryPoint = context.HitPoint;
        PlayDeflect(parryPoint);
        PlayResidualDust(attack, parryPoint);

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayHitReaction();
        }

        if (_rig.WeaponGlow != null)
        {
            _rig.WeaponGlow.Flash(false, null);
        }

        Vector3 parrierPosition = context.Parrier != null ? context.Parrier.transform.position : parryPoint;
        StartRecoil(transform.position - parrierPosition);
    }

    // 날아온 투사체(검기·돌)를 받아쳤을 때.
    public void PlayProjectileParry(Vector3 position)
    {
        PlayDeflect(position);
    }

    // 받아친 자리에서 엘리트 쪽으로 파편이 튕겨 나가고, 소리와 흔들림이 난다.
    private void PlayDeflect(Vector3 position)
    {
        Vector3 toElite = transform.position - position;
        toElite.y = 0f;
        Quaternion rotation = toElite.sqrMagnitude > MinDirectionSqr
            ? Quaternion.LookRotation(toElite)
            : Quaternion.LookRotation(-transform.forward);

        float sizeScale = _rig.SizeScale;
        EliteVfx.SpawnParticle(_deflectVfx, position, rotation, VfxLifetime, _deflectVfxScale * sizeScale);

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayParryDeflect(position);
        }

        if (_cameraShake != null)
        {
            _cameraShake.Play(position, -toElite, _cameraShakeStrength);
        }
    }

    // 꺼진 땅 효과 자리에 흙먼지를 남겨, 효과가 그냥 사라진 것처럼 보이지 않게 한다. 빔은 받아친 자리에 남긴다.
    private void PlayResidualDust(EliteAttackData attack, Vector3 parryPoint)
    {
        if (_residualDustVfx == null || attack == null)
            return;

        float sizeScale = _rig.SizeScale;
        Vector3 position = attack.Shape == EliteAttack.AttackShape.Line
            ? parryPoint
            : EliteAttackHitbox.GetHitCenter(transform, attack, sizeScale);
        position.y = transform.position.y;

        float scale = attack.Shape == EliteAttack.AttackShape.Line ? sizeScale : attack.Radius * sizeScale;
        EliteVfx.SpawnParticle(_residualDustVfx, position, Quaternion.identity, VfxLifetime, scale);
    }

    private void StartRecoil(Vector3 direction)
    {
        StopRecoil();

        direction.y = 0f;
        if (_recoilDistance <= 0f || direction.sqrMagnitude <= MinDirectionSqr)
            return;

        _recoilRoutine = StartCoroutine(RecoilRoutine(direction.normalized * (_recoilDistance * _rig.SizeScale)));
    }

    // 처음에 빠르고 점점 느려지게 NavMesh 위에서 밀어낸다. 공격 모션과 바라보는 방향은 바꾸지 않는다.
    private IEnumerator RecoilRoutine(Vector3 offset)
    {
        float elapsed = 0f;
        float previousEased = 0f;

        while (elapsed < _recoilDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _recoilDuration);
            float eased = 1f - (1f - t) * (1f - t);

            if (_rig.IsDead || _rig.Agent == null || !_rig.Agent.isActiveAndEnabled || !_rig.Agent.isOnNavMesh)
                break;

            _rig.Agent.Move(offset * (eased - previousEased));
            previousEased = eased;
            yield return null;
        }

        _recoilRoutine = null;
    }

    private void StopRecoil()
    {
        if (_recoilRoutine == null)
            return;

        StopCoroutine(_recoilRoutine);
        _recoilRoutine = null;
    }
}
