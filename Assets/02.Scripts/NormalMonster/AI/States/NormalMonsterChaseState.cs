// 일반 몬스터 Chase 상태. 타깃을 추적하고, 공격할 수 있는 위치에 서면 Attack 상태로 넘긴다.
// 타깃이 탐지 거리 밖에 있으면 걸어서 다가가고, 안에 들어오면 달려서 쫓는다.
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
        UpdatePace();
    }

    public void Tick(float deltaTime)
    {
        if (!_ai.HasTarget)
        {
            _ai.ChangeState(NormalMonsterStateType.Idle);
            return;
        }

        UpdatePace();

        // 공격 거리까지 다가가 멈춰 섰고, 타깃을 정면으로 보고 있고, 공격 모션을 시작할 수 있으면 공격한다.
        // 아직 비스듬하면 NormalMonsterFacing이 타깃 쪽으로 몸을 돌릴 때까지 기다린다.
        // TODO: 공격 권한(동시 공격 수 제한)이 생기면 권한을 얻었을 때만 Attack으로, 못 얻으면 Surround로 전환한다.
        // 스폰 직후 등장 연출 시간 동안은 다가가기만 하고 공격하지 않는다.
        if (_ai.IsAttackBlocked)
            return;

        if (_ai.Move.HasReachedTarget && _ai.Attack.CanBegin && _ai.Attack.IsAimedAt(_ai.Target.position))
        {
            _ai.ChangeState(NormalMonsterStateType.Attack);
        }
    }

    public void Exit()
    {
        _ai.Move.Stop();
    }

    // 타깃이 탐지 거리 안이면 달리고, 밖이면 걷게 한다.
    // 여기서는 어느 쪽인지만 알려 준다. 속도를 서서히 바꾸는 것은 NormalMonsterMove가 한다.
    private void UpdatePace()
    {
        _ai.Move.SetRunning(_ai.IsTargetInDetectionRange);
    }
}
