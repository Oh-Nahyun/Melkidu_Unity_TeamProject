using UnityEngine;

// 모델 자식 오브젝트(Animator가 있는 Demon)에 붙여, 받은 애니메이션 이벤트를 루트의 기능 컴포넌트로 넘긴다.
// 애니메이션 이벤트는 Animator와 같은 오브젝트의 컴포넌트만 받을 수 있어서 필요하다.
// 메서드 이름은 Punch2 클립에 저장된 이벤트 이름과 같아야 한다. 이름을 바꾸면 클립의 이벤트도 함께 바꿔야 한다.
public class NormalMonsterAnimationEventRelay : MonoBehaviour
{
    // 비워 두면 부모에서 찾는다.
    [SerializeField] private NormalMonsterAttack _attack;

    private void Awake()
    {
        if (_attack == null)
        {
            _attack = GetComponentInParent<NormalMonsterAttack>();
        }
    }

    // Punch2 이벤트: 공격 판정 구간 시작. 이때부터 패링할 수 있다.
    // 패링당해 역재생할 때도 이벤트 지점을 지나며 호출되므로, 역재생 중에는 무시한다.
    public void OnParryWindowBegin(AnimationEvent animationEvent)
    {
        if (_attack == null || IsPlayingBackward(animationEvent))
            return;

        _attack.BeginHitWindow();
    }

    // Punch2 이벤트: 공격 판정 구간 끝. 여기까지 패링되지 않았으면 피해가 들어간다.
    public void OnParryWindowEnd()
    {
        if (_attack == null)
            return;

        _attack.EndHitWindow();
    }

    private static bool IsPlayingBackward(AnimationEvent animationEvent)
    {
        return animationEvent.animatorStateInfo.speed < 0f;
    }
}
