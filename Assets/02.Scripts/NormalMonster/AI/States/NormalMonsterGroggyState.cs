// 일반 몬스터 Groggy 상태. 패링으로 행동할 수 없는 상태다.
public class NormalMonsterGroggyState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterGroggyState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: 이동·공격을 멈추고 그로기 연출을 시작한다.
        //       그로기 남은 시간은 상태 밖에서 관리한다. 이 상태에 보관하지 않는다.
    }

    public void Tick(float deltaTime)
    {
        // TODO: 그로기가 끝나면 다음 행동 상태로 전환한다.
    }

    public void Exit()
    {
        // TODO: 그로기 연출을 정리한다.
    }
}
