using UnityEngine;

// 일반 몬스터의 상태 패턴 AI. 상태 머신과 8개 상태를 소유하고, 외부와 각 상태의 전환 요청을 검사한다.
// 상태 머신은 공개하지 않는다. 모든 전환은 ChangeState(NormalMonsterStateType)를 거쳐야 아래 검사를 우회하지 못한다.
// 실제 이동은 NormalMonsterMove, 회전은 NormalMonsterFacing, Animator 제어는 NormalMonsterAnimation이 담당한다.
// 사망 뒤 풀 반환은 기존 흐름(사망 애니메이션 이벤트 → EnemyDissolve → MonsterPool)을 그대로 쓴다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterMove))]
[RequireComponent(typeof(NormalMonsterFacing))]
[RequireComponent(typeof(ParryStack))]
public class NormalMonsterAI : MonoBehaviour
{
    // 활성화할 때마다 처음 들어가는 상태.
    private const NormalMonsterStateType InitialStateType = NormalMonsterStateType.Idle;

    // 타깃으로 삼을 레이어. 플레이어만 찾는다.
    private const int TargetLayerMask = 1 << Layers.Player;

    // 플레이어는 한 명이므로 탐지 결과는 하나만 받는다.
    private const int DetectBufferSize = 1;

    // 탐지할 때마다 배열을 새로 만들지 않도록 재사용한다.
    private readonly Collider[] _detectBuffer = new Collider[DetectBufferSize];

    private NormalMonster _monster;
    private NormalMonsterMove _move;
    private NormalMonsterFacing _facing;
    private ParryStack _parryStack;

    // 추적·공격 대상. TryDetectTarget이 찾아 넣고, 비활성화될 때 비운다.
    private Transform _target;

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

    // 아래 프로퍼티는 상태 클래스가 쓴다. 상태는 이동·회전 컴포넌트와 타깃을 이 클래스를 통해서만 얻는다.
    public NormalMonsterMove Move => _move;
    public NormalMonsterFacing Facing => _facing;
    public Transform Target => _target;

    // 타깃이 있고 씬에서 활성 상태면 true. 타깃이 파괴되거나 꺼지면 false다.
    public bool HasTarget => _target != null && _target.gameObject.activeInHierarchy;

    // 패링 누적으로 그로기 중이면 true. 남은 시간은 ParryStack이 관리한다.
    public bool IsGroggy => _parryStack.IsGroggy;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _move = GetComponent<NormalMonsterMove>();
        _facing = GetComponent<NormalMonsterFacing>();
        _parryStack = GetComponent<ParryStack>();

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

        // 풀에서 다시 꺼냈을 때 이전 타깃을 그대로 쫓지 않고 다시 찾게 한다.
        _target = null;
    }

    private void Update()
    {
        if (_isInitialStatePending)
        {
            // ChangeState가 성공하면 예약 플래그도 끈다.
            ChangeState(InitialStateType);
        }

        ApplyForcedTransitions();
        _stateMachine.Tick(Time.deltaTime);
    }

    // 탐지 거리 안에서 플레이어를 찾아 타깃으로 삼는다. 찾으면 true를 돌려준다.
    // 물리 탐색이므로 매 프레임 부르지 않는다. Idle 상태가 일정 간격으로 호출한다.
    public bool TryDetectTarget()
    {
        int count = Physics.OverlapSphereNonAlloc(
            transform.position,
            _monster.Stat.DetectionRange,
            _detectBuffer,
            TargetLayerMask,
            QueryTriggerInteraction.Ignore
        );
        if (count == 0)
            return false;

        _target = _detectBuffer[0].transform;
        return true;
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

    // 어떤 상태에 있든 끊고 들어가는 전환을 처리한다. 우선순위는 사망 > 그로기다.
    // 이미 그 상태면 ChangeState가 거부하므로 매 프레임 불러도 다시 들어가지 않는다.
    // TODO: 넉백·피격은 StaggerController를 만들면 우선순위(사망 > 넉백 > 그로기 > 피격)에 맞춰 여기에 추가한다.
    private void ApplyForcedTransitions()
    {
        if (_monster.IsDead)
        {
            ChangeState(NormalMonsterStateType.Dead);
            return;
        }

        if (_parryStack.IsGroggy)
        {
            ChangeState(NormalMonsterStateType.Groggy);
        }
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
