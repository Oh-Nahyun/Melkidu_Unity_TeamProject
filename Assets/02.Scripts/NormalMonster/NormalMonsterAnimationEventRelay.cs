using UnityEngine;

// 모델 자식 오브젝트(Animator가 있는 Demon)에 붙여, 받은 애니메이션 이벤트를 루트의 기능 컴포넌트로 넘긴다.
// 애니메이션 이벤트는 Animator와 같은 오브젝트의 컴포넌트만 받을 수 있어서 필요하다.
public class NormalMonsterAnimationEventRelay : MonoBehaviour
{
    // 비워 두면 부모에서 찾는다.
    [SerializeField] private NormalMonsterParry _parry;

    private void Awake()
    {
        if (_parry == null)
        {
            _parry = GetComponentInParent<NormalMonsterParry>();
        }
    }

    // Punch2 이벤트: 패링 가능 구간 시작.
    // 패링당해 역재생할 때도 이벤트 지점을 지나며 호출되므로, 역재생 중에는 무시한다.
    public void OnParryWindowBegin(AnimationEvent animationEvent)
    {
        if (_parry == null || IsPlayingBackward(animationEvent))
            return;

        _parry.OpenParryWindow();
    }

    // Punch2 이벤트: 패링 가능 구간 끝.
    public void OnParryWindowEnd()
    {
        if (_parry == null)
            return;

        _parry.CloseParryWindow();
    }

    private static bool IsPlayingBackward(AnimationEvent animationEvent)
    {
        return animationEvent.animatorStateInfo.speed < 0f;
    }
}
