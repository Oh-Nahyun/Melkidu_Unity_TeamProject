using UnityEngine;

// 일반 몬스터의 애니메이터 제어를 한곳에서 담당한다.
// 체력·이동·공격 같은 기능 컴포넌트는 Animator를 직접 건드리지 않고 이 클래스의 메서드를 호출한다.
public class NormalMonsterAnimation : MonoBehaviour
{
    // NormalMonsterAC의 파라미터 이름과 같아야 한다.
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int DeathHash = Animator.StringToHash("Death");

    // 모델 자식 오브젝트(Demon)에 있는 Animator. 비워 두면 자식에서 찾는다.
    [SerializeField] private Animator _animator;

    private void Awake()
    {
        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }
    }

    // 피격 애니메이션을 재생한다.
    public void PlayHit()
    {
        _animator.SetTrigger(HitHash);
    }

    public void PlayDeath()
    {
        _animator.SetTrigger(DeathHash);
    }
}
