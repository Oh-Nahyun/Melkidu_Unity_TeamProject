// 일반 몬스터 Idle 상태. 정지한 채 타깃을 찾는다.
public class NormalMonsterIdleState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterIdleState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: 이동을 멈추고 Locomotion을 Idle(Speed 0)로 되돌린다.
    }

    public void Tick(float deltaTime)
    {
        // TODO: 타깃을 찾으면 Chase로 전환한다.
    }

    public void Exit()
    {
        // TODO: Idle에서만 쓰는 값을 정리한다.
    }
}
