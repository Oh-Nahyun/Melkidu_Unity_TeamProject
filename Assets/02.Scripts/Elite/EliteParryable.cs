using UnityEngine;

// 엘리트가 패링당했을 때의 처리.
// 패링 누적과 그로기는 같은 오브젝트의 ParryStack 이 담당한다(RequireComponent 로 자동 추가).
// 그로기 진입/해제는 ParryStack.GroggyChanged 를 EliteMonsterAI 가 구독해서 처리한다.
[RequireComponent(typeof(ParryStack))]
public class EliteParryable : MonoBehaviour, IParryable
{
    [SerializeField] private EliteAttack _attack;
    [SerializeField] private EliteDamageable _damageable;

    private ParryStack _stack;

    // 지금 나가는 공격이 패링 가능한 상태인지.
    // 한 공격이 두 번 패링되지 않도록 EliteAttack 이 패링 여부를 기억한다.
    public bool IsParryableAttackActive => _attack != null && _attack.IsParryableAttack;

    private void Awake()
    {
        _stack = GetComponent<ParryStack>();

        if (_attack == null)
        {
            _attack = GetComponent<EliteAttack>();
        }

        if (_damageable == null)
        {
            _damageable = GetComponent<EliteDamageable>();
        }
    }

    public ParryResult OnParried(in ParryContext context)
    {
        if (_damageable != null && _damageable.IsDead)
        {
            return ParryResult.Blocked;
        }

        if (!IsParryableAttackActive)
        {
            return ParryResult.Blocked;
        }

        ParryResult result = _stack.Add();

        // 그로기 중이거나 저항 시간이면 막기만 하고 공격은 그대로 들어간다.
        if (result == ParryResult.Blocked)
        {
            return ParryResult.Blocked;
        }

        // 이번 공격은 무효. 창이 닫힐 때 데미지가 들어가지 않는다.
        _attack.NotifyParried();

        // 그로기는 ParryStack 이 GroggyChanged 로 알리고 EliteMonsterAI 가 처리한다.
        // 경직은 여기서 피격 모션을 재생한다.
        if (result == ParryResult.Staggered && _damageable != null)
        {
            _damageable.PlayHitReaction();
        }

        return result;
    }
}
