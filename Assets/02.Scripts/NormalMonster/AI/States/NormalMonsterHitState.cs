// 일반 몬스터 Hit 상태. 일반 피격 경직 동안 행동을 멈춘다.
public class NormalMonsterHitState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterHitState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: 이동·공격을 멈추고 피격 애니메이션을 재생한다.
        //       경직 시간·연속 경직·경직 면역은 별도 StaggerController가 관리한다. 이 상태에 타이머를 따로 두지 않는다.
    }

    public void Tick(float deltaTime)
    {
        // TODO: StaggerController가 경직 종료를 알리면 다음 행동 상태로 전환한다.
    }

    public void Exit()
    {
        // TODO: Hit에서만 쓰는 값을 정리한다.
    }
}
