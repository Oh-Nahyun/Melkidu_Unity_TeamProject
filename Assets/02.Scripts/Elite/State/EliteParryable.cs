using UnityEngine;

// 엘리트가 패링당했을 때의 처리.
// 패링 누적과 그로기는 같은 오브젝트의 ParryStack 이 담당한다(RequireComponent 로 자동 추가).
// 그로기 진입/해제는 ParryStack.GroggyChanged 를 EliteMonsterAI 가 구독해서 처리한다.
[RequireComponent(typeof(EliteRig))]
[RequireComponent(typeof(ParryStack))]
public class EliteParryable : MonoBehaviour, IParryable
{
    private EliteRig _rig;

    // 지금 나가는 공격이 패링 가능한 상태인지.
    // 한 공격이 두 번 패링되지 않도록 EliteAttack 이 패링 여부를 기억한다.
    public bool IsParryableAttackActive => _rig.Attack != null && _rig.Attack.IsParryableAttack;

    // 지금 패링할 수 있는 공격이 강 공격(빨간 예고)인지. 플레이어가 패링 버퍼 적용 여부를 정할 때 읽는다.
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

        // 이번 공격은 무효. 창이 닫힐 때 데미지가 들어가지 않는다.
        _rig.Attack.NotifyParried();

        // 기획: 공격 모션은 그로기에 들어갈 때만 끊긴다. 그로기 전 패링(Staggered)은 데미지만 막고 공격 모션은 끝까지 재생한다.
        // 그로기는 ParryStack 이 GroggyChanged 로 알리고 EliteMonsterAI 가 처리하며 Groggy 모션이 이어받는다.
        // 연출 세기는 반환값으로 플레이어가 정한다.
        if (result == ParryResult.Groggy)
        {
            _rig.InterruptAttack(false);
        }

        return result;
    }
}
