using UnityEngine;

// 엘리트 패링 처리. 누적·그로기는 ParryStack, 그로기 전환은 EliteMonsterAI 가 맡는다.
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(ParryStack))]
public class EliteParryable : MonoBehaviour, IParryable
{
    private EliteRig _rig;

    public bool IsParryableAttackActive => _rig.Attack != null && _rig.Attack.IsParryableAttack;

    public bool IsHeavyAttackActive => _rig.Attack != null && _rig.Attack.IsHeavyAttack;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    public ParryResult OnParried(in ParryContext context)
    {
        if (_rig.Damageable != null && _rig.Damageable.IsDead)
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
        bool addsStack = _rig.Attack.Current.AddsParryStack;
        ParryResult result = addsStack ? _rig.ParryStack.Add() : ParryResult.Staggered;

        _rig.Attack.NotifyParried();

        // 패링한 타격이 이미 날린 검기는 막힌 것이므로 지운다. 남겨 두면 패링에 성공해도 검기에 맞는다.
        _rig.ClearSwordWaves();

        // 기획: 공격 모션은 그로기에 들어갈 때만 끊긴다.
        if (result == ParryResult.Groggy)
        {
            _rig.InterruptAttack(false);
        }

        return result;
    }
}
