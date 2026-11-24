using UnityEngine;

// 엘리트 패링 처리. 낫 궤적 공격만 패링 누적이 오르고, 나머지는 막기만 한다.
// 공격이 맞는 순간의 피해를 한 프레임 보류해 그동안만 패링 가능 상태로 둔다.
// 엘리트가 멀어도 패링되도록 맞은 자리에 대리 판정(EliteParryProxy)을 둔다.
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

    // 패링 가능 상태가 아니면 대리 판정을 숨긴다.
    private void LateUpdate()
    {
        if (_proxy != null && !IsParryableAttackActive)
        {
            _proxy.Hide();
        }
    }

    // 맞은 자리에서 엘리트 방향으로 대리 판정을 배치한다.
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

        // 그로기·저항 중이면 막기만 한다.
        if (_rig.ParryStack.IsGroggy || _rig.ParryStack.IsResisting)
        {
            return ParryResult.Blocked;
        }

        // 낫 궤적이 아닌 공격은 누적 없이 막기만 한다.
        EliteAttackData attack = _rig.Attack.ParryingAttack;
        bool addsStack = attack.AddsParryStack;
        ParryResult result = addsStack ? _rig.ParryStack.Add() : ParryResult.Staggered;

        _rig.Attack.NotifyParried();

        // 이미 날린 검기를 지운다.
        _rig.ClearSwordWaves();

        if (!addsStack)
        {
            _proxy.Hide();

            if (_rig.ParryFeedback != null)
            {
                _rig.ParryFeedback.PlayAreaParry(attack, context);
            }
        }

        // 그로기에 들어갈 때만 공격 모션을 끊는다.
        if (result == ParryResult.Groggy)
        {
            _rig.InterruptAttack(false);
        }

        return result;
    }

    // 날아온 투사체를 패링했을 때. 누적 없이 막기만 하고, 투사체 쪽이 직접 지운다.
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
