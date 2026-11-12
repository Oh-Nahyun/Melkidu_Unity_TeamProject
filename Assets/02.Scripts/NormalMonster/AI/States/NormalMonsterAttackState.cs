// 일반 몬스터 Attack 상태. 예고 → 판정 → 후딜을 내부 단계로 처리한다.
public class NormalMonsterAttackState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterAttackState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: 이동을 멈추고 공격 단계를 예고부터 시작한다.
    }

    public void Tick(float deltaTime)
    {
        // TODO: 예고 → 판정 → 후딜 단계를 진행한다. 판정 시작·종료 시점은 애니메이션 이벤트 기준이다.
        // TODO: 후딜이 끝나면 다음 행동 상태로 전환한다.
    }

    public void Exit()
    {
        // TODO: 피격·넉백·사망으로 중간에 끊겨도 공격 판정과 예고 효과를 정리한다.
        // TODO: 공격 권한을 공용 관리자에 반납한다.
    }
}
