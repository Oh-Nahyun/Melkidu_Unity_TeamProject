// 일반 몬스터 Chase 상태. 타깃을 추적하고 공격 가능 조건을 확인한다.
public class NormalMonsterChaseState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterChaseState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: NormalMonsterMove에 추적 시작을 요청하고, NormalMonsterFacing에 타깃을 넘긴다.
    }

    public void Tick(float deltaTime)
    {
        // TODO: 공격 거리 안이고 공격 권한을 얻으면 Attack, 권한이 없으면 Surround로 전환한다.
        // TODO: 타깃을 잃으면 Idle로 전환한다.
    }

    public void Exit()
    {
        // TODO: 추적 이동을 멈춘다.
    }
}
