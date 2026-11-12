// 일반 몬스터 Dead 상태. 이동·회전·공격을 멈추고 사망 연출을 시작한다.
// NormalMonsterAI가 Dead 이후의 일반 전환 요청을 거부하므로 이 상태에서 다른 상태로 나가지 않는다.
public class NormalMonsterDeadState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterDeadState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // TODO: 이동·회전·공격을 멈추고 사망 애니메이션을 재생한다.
        //       풀 반환은 기존 흐름(사망 애니메이션 이벤트 → EnemyDissolve → MonsterPool)을 그대로 쓴다.
    }

    public void Tick(float deltaTime)
    {
        // TODO: 사망 연출 중 매 프레임 할 일이 생기면 여기에 둔다.
    }

    public void Exit()
    {
        // TODO: 비활성화(풀 반환)될 때 OnDisable → Clear로 호출된다. 사망 연출 중 남은 값을 정리한다.
    }
}
