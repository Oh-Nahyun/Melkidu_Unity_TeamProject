using UnityEngine;

// 일반 몬스터가 받는 피격을 처리한다. 체력만 깎고, 그 뒤의 반응(피격 경직·사망)은 NormalMonsterAI에 알려 상태가 처리하게 한다.
// 피격·사망 애니메이션은 Hit·Dead 상태가 재생한다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAI))]
public class NormalMonsterHealth : MonoBehaviour, IDamageable
{
    private NormalMonster _normalMonster;
    private NormalMonsterAI _ai;

    private void Awake()
    {
        _normalMonster = GetComponent<NormalMonster>();
        _ai = GetComponent<NormalMonsterAI>();
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        // 1. 이미 체력이 0 이하이거나 소환 중(무적)이면 아무것도 하지 않는다.
        if (_normalMonster.IsDead || _ai.IsSpawning)
        {
            return;
        }

        // 2. 피해량만큼 체력을 줄인다.
        _normalMonster.DecreaseHealth(damageInfo.Damage);

        // 3. 피해를 받았다고 AI에 알린다. 죽었으면 Dead, 아니면 Hit 상태로 갈지는 AI가 정한다.
        _ai.NotifyDamaged(damageInfo);
    }
}
