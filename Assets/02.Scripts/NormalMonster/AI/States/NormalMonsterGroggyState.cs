// 일반 몬스터 Groggy 상태. 패링으로 행동할 수 없는 상태다.
// 진입은 NormalMonsterAI가 ParryStack의 그로기를 보고 강제로 시킨다. 이동은 Chase 상태가 나가면서 이미 멈췄다.
public class NormalMonsterGroggyState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterGroggyState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: 공격을 멈춘다. 그로기 애니메이션은 NormalMonsterParry가 ParryStack.GroggyChanged로 이미 켠다.
        //       그로기 남은 시간은 ParryStack이 관리한다. 이 상태에 보관하지 않는다.
    }

    public void Tick(float deltaTime)
    {
        if (_ai.IsGroggy)
            return;

        // 그로기가 끝나면 Idle로 돌아가 타깃을 다시 찾는다.
        _ai.ChangeState(NormalMonsterStateType.Idle);
    }

    public void Exit()
    {
        // TODO: 그로기 연출을 정리한다.
    }
}
