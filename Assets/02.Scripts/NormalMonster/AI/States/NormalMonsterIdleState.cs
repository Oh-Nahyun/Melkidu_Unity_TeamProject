// 일반 몬스터 Idle 상태. 정지한 채 타깃을 찾는다. 타깃은 거리와 상관없이 찾고, 찾으면 바로 Chase로 간다.
// 이동은 Chase 상태가 나갈 때 이미 멈췄고, Locomotion의 Speed는 NormalMonsterMove가 매 프레임 넘긴다.
public class NormalMonsterIdleState : INormalMonsterState
{
    // 타깃을 찾는 간격(초). 물리 탐색을 매 프레임 하지 않기 위한 값이다.
    private const float DetectInterval = 0.2f;

    private readonly NormalMonsterAI _ai;

    // 다음 탐색까지 남은 시간(초).
    private float _detectTimer;

    public NormalMonsterIdleState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // 들어온 뒤 첫 Tick에서 바로 한 번 찾는다.
        _detectTimer = 0f;
    }

    public void Tick(float deltaTime)
    {
        _detectTimer -= deltaTime;
        if (_detectTimer > 0f)
            return;

        _detectTimer = DetectInterval;

        if (_ai.TryFindTarget())
        {
            _ai.ChangeState(NormalMonsterStateType.Chase);
        }
    }

    public void Exit()
    {
    }
}
