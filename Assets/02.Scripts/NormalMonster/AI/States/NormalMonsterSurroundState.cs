// 일반 몬스터 Surround 상태. 타깃 주변에서 공격 차례를 기다린다.
public class NormalMonsterSurroundState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterSurroundState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: 타깃 주변의 대기 위치를 정한다.
    }

    public void Tick(float deltaTime)
    {
        // TODO: 대기 위치를 유지하며 타깃을 바라본다.
        // TODO: 공격 권한을 얻으면 Attack, 타깃이 멀어지면 Chase로 전환한다.
        //       동시 공격 수 제한은 별도 공용 관리자가 담당한다. 이 상태는 권한을 요청만 한다.
    }

    public void Exit()
    {
        // TODO: 대기 위치 이동을 멈춘다.
    }
}
