using UnityEngine;

// 일반 몬스터가 받는 피격을 처리한다.
// TODO: 사망 처리와 경직 규칙은 아직 구현하지 않았다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAnimation))]
public class NormalMonsterHealth : MonoBehaviour, IDamageable
{
    private NormalMonsterAnimation _animation;
    private NormalMonster _normalMonster;

    private void Awake()
    {
        _animation = GetComponent<NormalMonsterAnimation>();
        _normalMonster = GetComponent<NormalMonster>();
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        // 1. 이미 체력이 0 이하면 아무것도 하지 않는다.
        if (_normalMonster.IsDead)
        {
            return;
        }

        // 2. 피해량만큼 체력을 줄인다.
        _normalMonster.DecreaseHealth(damageInfo.Damage);

        // 3. 이번 피해로 체력이 0 이하가 되면 피격 애니메이션을 재생하지 않는다.
        // TODO: 사망 애니메이션과 사망 처리를 여기에 연결한다.
        if (_normalMonster.IsDead)
        {
            _animation.PlayDeath();
            return;
        }

        _animation.PlayHit();
    }
}
