// 일반 몬스터 Chase 상태. 타깃을 추적하고 공격 가능 조건을 확인한다.
// 이동은 이 상태에 있는 동안만 한다. 어떤 상태로 나가든 Exit에서 멈추므로 다른 상태는 따로 멈출 필요가 없다.
public class NormalMonsterChaseState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterChaseState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        _ai.Move.StartChase(_ai.Target);
        _ai.Facing.SetTarget(_ai.Target);
    }

    public void Tick(float deltaTime)
    {
        // TODO: 공격 거리 안이고 공격 권한을 얻으면 Attack, 권한이 없으면 Surround로 전환한다.
        //       지금은 NormalMonsterMove가 공격 거리(정지 거리)에서 멈춰 서 있기만 한다.
        if (!_ai.HasTarget)
        {
            _ai.ChangeState(NormalMonsterStateType.Idle);
        }
    }

    public void Exit()
    {
        _ai.Move.Stop();
    }
}
