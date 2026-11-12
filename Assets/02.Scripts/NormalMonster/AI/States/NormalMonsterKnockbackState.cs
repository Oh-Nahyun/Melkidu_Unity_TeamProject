// 일반 몬스터 Knockback 상태. 기존 행동을 끊고, 강제 이동이 끝나면 복귀를 판단한다.
public class NormalMonsterKnockbackState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterKnockbackState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: 기존 이동을 멈추고 넉백 애니메이션과 강제 이동을 시작한다.
    }

    public void Tick(float deltaTime)
    {
        // TODO: 강제 이동이 끝나면 다음 행동 상태를 판단해 전환한다.
    }

    public void Exit()
    {
        // TODO: 강제 이동이 남아 있으면 멈춘다.
    }
}
