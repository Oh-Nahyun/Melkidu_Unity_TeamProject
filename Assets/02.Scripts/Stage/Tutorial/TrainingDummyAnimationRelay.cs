using UnityEngine;

// 훈련 더미의 모델(Animator가 있는 자식)에 붙여, 잡몹 애니메이션 클립의 이벤트를 받아 TrainingDummy로 넘긴다.
// 잡몹 클립을 그대로 쓰므로 이벤트 이름이 NormalMonsterAnimationEventRelay와 같아야 한다 (받는 쪽이 없으면 Unity가 오류를 낸다).
// 공격 판정 구간 외의 이벤트(발소리 · 소환 소리 · 할퀴기 궤적)는 더미에서 쓰지 않으므로 받기만 한다.
public class TrainingDummyAnimationRelay : MonoBehaviour
{
    [Tooltip("비워 두면 부모에서 찾는다")]
    [SerializeField] private TrainingDummy _dummy;

    private void Awake()
    {
        if (_dummy == null)
            _dummy = GetComponentInParent<TrainingDummy>();
    }

    // Punch2 이벤트: 공격 판정 구간 시작 (패링당해 역재생할 때는 무시)
    public void OnParryWindowBegin(AnimationEvent animationEvent)
    {
        if (_dummy == null || IsPlayingBackward(animationEvent))
            return;

        _dummy.BeginHitWindow();
    }

    // Punch2 이벤트: 공격 판정 구간 끝
    public void OnParryWindowEnd()
    {
        if (_dummy == null)
            return;

        _dummy.EndHitWindow();
    }

    // 아래는 더미에서 쓰지 않는 이벤트. 받는 쪽이 없다는 오류만 막는다
    public void OnClawTrailBegin(AnimationEvent animationEvent)
    {
    }

    public void OnAttackSwing(AnimationEvent animationEvent)
    {
    }

    public void OnClawTrailEnd()
    {
    }

    public void OnSpawnRiseSound()
    {
    }

    public void OnSpawnSettleSound()
    {
    }

    public void OnFootstep(AnimationEvent animationEvent)
    {
    }

    private static bool IsPlayingBackward(AnimationEvent animationEvent)
    {
        return animationEvent.animatorStateInfo.speed < 0f;
    }
}
