// 일반 몬스터 Dead 상태. 이동·회전·공격을 멈추고 사망 연출을 시작한다.
// NormalMonsterAI가 Dead 이후의 일반 전환 요청을 거부하므로 이 상태에서 다른 상태로 나가지 않는다.
// 이동은 Chase 상태가 나가면서 이미 멈췄고, 회전은 NormalMonsterFacing이 사망을 확인해 스스로 멈춘다.
public class NormalMonsterDeadState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterDeadState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // 풀 반환은 기존 흐름(사망 애니메이션 이벤트 → EnemyDissolve → MonsterPool)을 그대로 쓴다.
        _ai.Animation.PlayDeath();
        _ai.PlayDeathSound();

        // 웨이브는 사망한 순간 필드 수에서 뺀다. 풀 반납(디졸브 끝)까지 기다리지 않는다.
        _ai.ReportDeathToWave();

        // 다른 잡몹이 사망 모션·디졸브 중인 시체를 비켜 가지 않고 지나가도록 NavMeshAgent를 끈다.
        // 물리 충돌은 NormalMonster가 체력 0이 되는 순간 Corpse 레이어로 바꿔 이미 끊었다.
        _ai.Move.DisableForDeath();

        // TODO: 공격 상태를 구현하면 진행 중인 공격 판정도 여기서 끊는다.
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
