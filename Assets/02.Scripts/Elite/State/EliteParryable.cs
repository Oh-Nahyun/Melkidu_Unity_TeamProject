using UnityEngine;

// 엘리트 패링 처리. 누적·그로기는 ParryStack, 그로기 전환은 EliteMonsterAI 가 맡는다.
// 기획: 모든 공격을 패링할 수 있다. 낫으로 직접 베는 공격만 패링 누적이 오르고, 원거리 공격(투사체·범위 효과)은 막기만 한다.
// 기획: "공격이 플레이어에게 맞는 순간"이 플레이어가 패링을 누른 뒤 0.2초 안이면 패링, 그 뒤면 가드다.
// 그래서 공격이 맞는 순간의 피해를 한 프레임 보류하고(EliteAttack → EliteHitQueue), 그동안만 패링 가능 상태로 둔다.
// - 엘리트가 멀어도 패링되도록 맞은 자리에 대리 판정을 둔다 (EliteParryProxy).
// - 투사체(검기·돌)는 투사체 자체가 IParryable 이다 (EliteSwordWave → OnProjectileParried).
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(ParryStack))]
public class EliteParryable : MonoBehaviour, IParryable
{
    [Header("대리 패링 판정")]
    [Tooltip("대리 패링 판정의 반지름 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0.05f)] private float _proxyRadius = 0.3f;

    [Tooltip("대리 패링 판정을 플레이어 몸에서 엘리트 쪽으로 띄우는 거리 (m). 플레이어가 엘리트를 바라보고 패링해야 성공하게 한다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _proxyOffset = 0.5f;

    private EliteRig _rig;
    private EliteParryProxy _proxy;

    public bool IsParryableAttackActive => _rig.Attack != null && _rig.Attack.IsParryableAttack;

    public bool IsHeavyAttackActive => _rig.Attack != null && _rig.Attack.IsHeavyAttack;

    private bool IsDead => _rig.Damageable != null && _rig.Damageable.IsDead;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _proxy = EliteParryProxy.Create(this, _proxyRadius * _rig.SizeScale);
    }

    private void OnEnable()
    {
        if (_rig.Attack != null)
        {
            _rig.Attack.ContactQueued += OnContactQueued;
        }
    }

    private void OnDisable()
    {
        if (_rig.Attack != null)
        {
            _rig.Attack.ContactQueued -= OnContactQueued;
        }

        if (_proxy != null)
        {
            _proxy.Hide();
        }
    }

    private void OnDestroy()
    {
        if (_proxy != null)
        {
            Destroy(_proxy.gameObject);
        }
    }

    // 보류한 피해가 들어갔거나 패링으로 버려졌으면 대리 판정을 치운다.
    private void LateUpdate()
    {
        if (_proxy != null && !IsParryableAttackActive)
        {
            _proxy.Hide();
        }
    }

    // 맞은 대상 몸에서 엘리트 쪽으로 조금 앞에 둔다. 플레이어가 엘리트를 바라보고 패링해야 성공한다.
    // 플레이어의 패링 판정(Update)이 다음 프레임에 이 위치를 읽는다.
    private void OnContactQueued(Vector3 hitPoint)
    {
        if (_proxy == null || IsDead)
        {
            return;
        }

        Vector3 toElite = transform.position - hitPoint;
        toElite.y = 0f;
        Vector3 direction = toElite.sqrMagnitude > 0f ? toElite.normalized : transform.forward;

        _proxy.Place(hitPoint + direction * (_proxyOffset * _rig.SizeScale));
    }

    public ParryResult OnParried(in ParryContext context)
    {
        if (IsDead)
        {
            return ParryResult.Blocked;
        }

        if (!IsParryableAttackActive)
        {
            return ParryResult.Blocked;
        }

        // 그로기 중이거나 저항 시간이면 막기만 하고 공격은 그대로 들어간다.
        if (_rig.ParryStack.IsGroggy || _rig.ParryStack.IsResisting)
        {
            return ParryResult.Blocked;
        }

        // 낫 궤적이 아닌 공격(투사체·빔·범위 이펙트)은 패링으로 막을 수는 있지만 누적은 오르지 않는다.
        EliteAttackData attack = _rig.Attack.ParryingAttack;
        bool addsStack = attack.AddsParryStack;
        ParryResult result = addsStack ? _rig.ParryStack.Add() : ParryResult.Staggered;

        _rig.Attack.NotifyParried();

        // 패링한 타격이 이미 날린 검기는 막힌 것이므로 지운다. 남겨 두면 패링에 성공해도 검기에 맞는다.
        _rig.ClearSwordWaves();

        // 범위 효과(땅 솟구침·빔 등)는 바로 꺼서 막아 냈다는 느낌을 준다.
        if (!addsStack)
        {
            _rig.StopAttackVfx();
            _proxy.Hide();

            if (_rig.ParryFeedback != null)
            {
                _rig.ParryFeedback.PlayAreaParry(attack, context);
            }
        }

        // 기획: 공격 모션은 그로기에 들어갈 때만 끊긴다.
        if (result == ParryResult.Groggy)
        {
            _rig.InterruptAttack(false);
        }

        return result;
    }

    // 날아온 투사체(검기·돌)를 패링했을 때. 엘리트가 멀리 있어도 그 투사체만 맞받아친다. 패링 누적은 오르지 않는다.
    // 막아 낸 투사체는 투사체 쪽(EliteSwordWave)이 바로 지운다.
    public ParryResult OnProjectileParried(EliteAttackData attack, Vector3 position)
    {
        if (IsDead || _rig.ParryStack.IsGroggy || _rig.ParryStack.IsResisting)
        {
            return ParryResult.Blocked;
        }

        if (_rig.ParryFeedback != null)
        {
            _rig.ParryFeedback.PlayProjectileParry(position);
        }

        return ParryResult.Staggered;
    }
}
