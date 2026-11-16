// 일반 몬스터 AI 상태 하나가 구현하는 계약. NormalMonsterStateMachine이 호출한다.
// 상태 인스턴스는 NormalMonsterAI가 한 번 만들어 재사용하므로, 진입할 때마다 필요한 값은 Enter에서 초기화한다.
// 그로기 남은 시간처럼 상태가 바뀐 뒤에도 유지해야 하는 값은 상태 안에 두지 않는다.
public interface INormalMonsterState
{
    // 상태에 들어올 때 한 번 호출된다. 여기서 다시 상태 전환을 요청하지 않는다.
    void Enter();

    // 현재 상태일 때 매 프레임 호출된다.
    // 여기서 NormalMonsterAI.ChangeState를 호출해 전환에 성공하면 그 즉시 return한다.
    // 호출이 끝난 시점에는 이미 Exit가 실행되고 다른 상태가 Enter된 뒤라서,
    // 이어서 실행되는 코드는 끝난 상태의 값으로 새 상태를 덮어쓸 수 있다.
    void Tick(float deltaTime);

    // 상태에서 나갈 때 한 번 호출된다. 여기서 다시 상태 전환을 요청하지 않는다.
    void Exit();
}
