using UnityEngine;

// 일반 몬스터의 상태 패턴 AI. 상태 머신과 8개 상태를 소유하고, 외부와 각 상태의 전환 요청을 검사한다.
// 상태 머신은 공개하지 않는다. 모든 전환은 ChangeState(NormalMonsterStateType)를 거쳐야 아래 검사를 우회하지 못한다.
// 실제 이동은 NormalMonsterMove, 회전은 NormalMonsterFacing, Animator 제어는 NormalMonsterAnimation이 담당한다.
// 사망 뒤 풀 반환은 기존 흐름(사망 애니메이션 이벤트 → EnemyDissolve → MonsterPool)을 그대로 쓴다.
public class NormalMonsterAI : MonoBehaviour
{
    // 활성화할 때마다 처음 들어가는 상태.
    private const NormalMonsterStateType InitialStateType = NormalMonsterStateType.Idle;

    private NormalMonsterStateMachine _stateMachine;

    private NormalMonsterIdleState _idleState;
    private NormalMonsterChaseState _chaseState;
    private NormalMonsterSurroundState _surroundState;
    private NormalMonsterAttackState _attackState;
    private NormalMonsterHitState _hitState;
    private NormalMonsterGroggyState _groggyState;
    private NormalMonsterKnockbackState _knockbackState;
    private NormalMonsterDeadState _deadState;

    private NormalMonsterStateType _currentStateType;

    // OnEnable에서 켜고 첫 Update에서 초기 상태로 들어간다.
    // 그 전에 유효한 전환이 성공하면 끈다. 예약된 초기 상태가 그 전환을 덮어쓰지 않게 하기 위해서다.
    private bool _isInitialStatePending;

    // 현재 상태가 있으면 true. 첫 Update 전이거나 비활성화된 뒤에는 false다.
    public bool HasCurrentState => _stateMachine != null && _stateMachine.CurrentState != null;

    // 현재 상태 종류. HasCurrentState가 true일 때만 의미가 있다.
    public NormalMonsterStateType CurrentStateType => _currentStateType;

    private void Awake()
    {
        // 상태 인스턴스는 여기서 한 번만 만들고, 풀에서 다시 꺼내도 재사용한다.
        _stateMachine = new NormalMonsterStateMachine();

        _idleState = new NormalMonsterIdleState(this);
        _chaseState = new NormalMonsterChaseState(this);
        _surroundState = new NormalMonsterSurroundState(this);
        _attackState = new NormalMonsterAttackState(this);
        _hitState = new NormalMonsterHitState(this);
        _groggyState = new NormalMonsterGroggyState(this);
        _knockbackState = new NormalMonsterKnockbackState(this);
        _deadState = new NormalMonsterDeadState(this);
    }

    // 풀에서 다시 꺼낼 때도 호출된다. 이전 Dead 상태는 OnDisable에서 이미 비웠으므로 초기 상태로 다시 시작한다.
    // 다른 컴포넌트의 Awake·OnEnable이 먼저 실행될지 나중에 실행될지 모르므로 여기서는 예약만 한다.
    private void OnEnable()
    {
        _isInitialStatePending = true;
    }

    private void OnDisable()
    {
        _isInitialStatePending = false;
        _stateMachine.Clear();
    }

    private void Update()
    {
        if (_isInitialStatePending)
        {
            // ChangeState가 성공하면 예약 플래그도 끈다.
            ChangeState(InitialStateType);
        }

        // TODO: 상태 공통 전환 우선순위(사망 > 넉백 > 그로기 > 피격 > 일반 행동 등)를 정해 여기나 각 상태에서 처리한다.
        // TODO: 타깃(플레이어) 탐색과 보관 방식을 정한다. 각 상태는 이 클래스를 통해 타깃을 얻는다.
        _stateMachine.Tick(Time.deltaTime);
    }

    // 상태 전환을 요청한다. 전환에 성공하면 true를 돌려준다.
    // 다음 경우에는 거부한다.
    // - 이 컴포넌트가 활성 상태가 아닐 때
    // - 이미 Dead 상태일 때 (풀 재사용은 OnDisable·OnEnable로 다시 시작한다)
    // - 지금과 같은 상태이거나 상태의 Enter·Exit 안에서 요청했을 때 (NormalMonsterStateMachine이 거부)
    public bool ChangeState(NormalMonsterStateType nextStateType)
    {
        if (!isActiveAndEnabled || _stateMachine == null)
            return false;

        if (HasCurrentState && _currentStateType == NormalMonsterStateType.Dead)
            return false;

        INormalMonsterState nextState = GetState(nextStateType);
        if (nextState == null)
            return false;

        // 새 상태의 Enter에서 값을 읽어도 맞도록 종류를 먼저 바꾸고, 실패하면 되돌린다.
        NormalMonsterStateType previousStateType = _currentStateType;
        _currentStateType = nextStateType;

        if (!_stateMachine.ChangeState(nextState))
        {
            _currentStateType = previousStateType;
            return false;
        }

        _isInitialStatePending = false;
        return true;
    }

    private INormalMonsterState GetState(NormalMonsterStateType stateType)
    {
        switch (stateType)
        {
            case NormalMonsterStateType.Idle:
                return _idleState;
            case NormalMonsterStateType.Chase:
                return _chaseState;
            case NormalMonsterStateType.Surround:
                return _surroundState;
            case NormalMonsterStateType.Attack:
                return _attackState;
            case NormalMonsterStateType.Hit:
                return _hitState;
            case NormalMonsterStateType.Groggy:
                return _groggyState;
            case NormalMonsterStateType.Knockback:
                return _knockbackState;
            case NormalMonsterStateType.Dead:
                return _deadState;
            default:
                Debug.LogError($"{nameof(NormalMonsterAI)}: 처리하지 않는 상태 종류입니다. ({stateType})", this);
                return null;
        }
    }
}
