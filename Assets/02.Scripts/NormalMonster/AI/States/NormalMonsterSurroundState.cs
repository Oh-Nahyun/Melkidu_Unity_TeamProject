// 일반 몬스터 Surround 상태. 공격 토큰을 기다리며 타깃 주위를 둘러싸고 맴돈다.
// 맴돌 위치(포위 슬롯)는 AttackManager가 나눠 주고, 슬롯이 천천히 돌아서 따라가면 맴도는 모양이 된다.
// 슬롯까지는 경로(SetDestination)로 걸으므로 NavMeshAgent 회피 덕분에 다른 몬스터와 겹치지 않는다.
// 걷는 동안에도 타깃을 바라보며(Facing) Walk2 모션으로 옆걸음질한다. 들어올 때 켜고, 어떤 상태로 나가든 Exit에서 끈다.
public class NormalMonsterSurroundState : INormalMonsterState
{
    // 타깃이 최대 맴돌기 거리보다 이 거리(m) 넘게 멀어지면 다시 쫓는다.
    // 맴도는 속도가 느려서 타깃이 달아나면 슬롯을 따라가는 것만으로는 따라가지 못하기 때문이다.
    private const float LeaveMargin = 1f;

    private readonly NormalMonsterAI _ai;

    public NormalMonsterSurroundState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        _ai.Move.StartSurround();
        _ai.Facing.SetTarget(_ai.Target);
        _ai.Facing.SetFaceTargetWhileMoving(true);
        _ai.Animation.SetSurround(true);
    }

    public void Tick(float deltaTime)
    {
        if (!_ai.HasTarget)
        {
            _ai.ChangeState(NormalMonsterStateType.Idle);
            return;
        }

        if (!_ai.IsTargetWithin(_ai.Stat.SurroundMaxDistance + LeaveMargin))
        {
            _ai.ChangeState(NormalMonsterStateType.Chase);
            return;
        }

        _ai.Move.SetSurroundDestination(_ai.GetSurroundPosition());

        // 차례가 오면 Chase로 가서 공격 거리까지 다가간다. 등장 연출 시간 중에는 요청하지 않는다.
        if (!_ai.IsAttackBlocked && _ai.TryAcquireAttackToken())
        {
            _ai.ChangeState(NormalMonsterStateType.Chase);
        }
    }

    public void Exit()
    {
        _ai.Move.Stop();
        _ai.Facing.SetFaceTargetWhileMoving(false);
        _ai.Animation.SetSurround(false);

        // 대기열에서 빠진다. 토큰을 받아 공격하러 나가면 슬롯은 비워 두고(NormalMonsterAI가 공격이 끝나면 정리) 토큰도 그대로 둔다.
        // 슬롯을 비워 두지 않으면 남은 몬스터가 그 자리를 메워, 공격을 마친 몬스터가 무리 안쪽에 갇힌다.
        _ai.WithdrawAttackRequest();
        if (!_ai.HasAttackToken)
        {
            _ai.LeaveSurround();
        }
    }
}
