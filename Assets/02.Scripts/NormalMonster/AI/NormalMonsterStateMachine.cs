using UnityEngine;

// 일반 몬스터 AI의 현재 상태를 보관하고 Enter·Tick·Exit 호출 순서를 보장한다.
// 상태 교체만 담당한다. 사망·경직 면역 같은 게임 규칙은 NormalMonsterAI나 별도 컴포넌트가 판단한다.
// 규칙: 상태의 Enter·Exit 안에서는 다시 상태 전환을 요청하지 않는다.
//       전환 도중에 들어온 전환 요청은 Exit·Enter 순서를 깨뜨리므로 거부한다.
public class NormalMonsterStateMachine
{
    private INormalMonsterState _currentState;

    // Exit·Enter를 호출하는 중이면 true. 전환 중 다시 들어온 전환 요청을 막는 데 쓴다.
    private bool _isChangingState;

    // 현재 상태. 시작 전이거나 Clear 뒤에는 null이다.
    public INormalMonsterState CurrentState => _currentState;

    // 기존 상태.Exit → 상태 교체 → 새 상태.Enter 순서로 전환한다.
    // null이나 지금과 같은 상태 인스턴스, 전환 도중의 요청은 거부하고 false를 돌려준다.
    public bool ChangeState(INormalMonsterState nextState)
    {
        if (nextState == null || nextState == _currentState)
            return false;

        if (_isChangingState)
        {
            Debug.LogError($"{nameof(NormalMonsterStateMachine)}: 상태의 Enter·Exit 안에서 전환을 요청했습니다. 요청을 무시합니다.");
            return false;
        }

        _isChangingState = true;
        try
        {
            _currentState?.Exit();
            _currentState = nextState;
            _currentState.Enter();
        }
        finally
        {
            _isChangingState = false;
        }

        return true;
    }

    // 현재 상태만 갱신한다.
    public void Tick(float deltaTime)
    {
        _currentState?.Tick(deltaTime);
    }

    // 현재 상태 참조를 먼저 비운 뒤 기존 상태를 종료한다.
    // 참조를 먼저 비우므로 반복 호출하거나 Exit 안에서 다시 호출돼도 Exit가 두 번 실행되지 않는다.
    public void Clear()
    {
        if (_currentState == null)
            return;

        INormalMonsterState previousState = _currentState;
        _currentState = null;
        previousState.Exit();
    }
}
