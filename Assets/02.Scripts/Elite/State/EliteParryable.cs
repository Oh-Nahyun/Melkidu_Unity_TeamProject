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

        ParryResult result = _rig.ParryStack.Add();

        // 그로기 중이거나 저항 시간이면 막기만 하고 공격은 그대로 들어간다.
        if (result == ParryResult.Blocked)
        {
            return ParryResult.Blocked;
        }

        _rig.Attack.NotifyParried();

        // 기획: 공격 모션은 그로기에 들어갈 때만 끊긴다.
        if (result == ParryResult.Groggy)
        {
            _rig.InterruptAttack(false);
        }

        return result;
    }
}
