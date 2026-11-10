using UnityEngine;

// 일반 몬스터가 받는 피격을 처리한다.
// TODO: 체력 감소, 사망, 경직 규칙은 아직 구현하지 않았다. 지금은 피격 애니메이션만 재생한다.
[RequireComponent(typeof(NormalMonsterAnimation))]
public class NormalMonsterHealth : MonoBehaviour, IDamageable
{
    private NormalMonsterAnimation _animation;

    private void Awake()
    {
        _animation = GetComponent<NormalMonsterAnimation>();
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        _animation.PlayHit();
    }
}
