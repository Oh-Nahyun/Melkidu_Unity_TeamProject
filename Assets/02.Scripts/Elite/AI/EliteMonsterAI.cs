using UnityEngine;

// 엘리트 몬스터 상태 머신.
// 흐름: Idle → Chase → (사거리 진입) Approach → Telegraph → Attack → 쿨다운 → 반복
//       공격은 플레이어와의 거리가 각 공격의 사용 거리(Min/MaxUseDistance) 안에 있는 것 중에서 고른다.
//       원거리 공격을 쓸 수 있는 거리면 추격 중에도 멈춰서 공격한다.
//       패링 누적 3회 → Groggy → (그로기 종료 시) Rage(표효 중 무적, 세트4 각성) → 다시 추격 → 격노 지속 시간이 지나면 일반 상태로 복귀
//       공격은 EliteAttackData 에셋의 일반/격노 공격 풀(UseInNormal / UseInRage) 중 지금 상태의 풀에서 고른다.
[RequireComponent(typeof(EliteRig))]
public class EliteMonsterAI : MonoBehaviour
{
    // 크기 배율이 0 이하로 들어와 거리 계산이 깨지는 것을 막는 하한.
    private const float MinSizeScale = 0.01f;

    private enum State
    {
        Idle,
        Chase,
        Approach,
        Telegraph,
        Attack,
        Groggy,
        Rage,
        Dead,
    }

    [Header("감지")]
    [SerializeField] private float _aggroRange = 15f;
    [SerializeField] private float _loseRange = 20f;
    [Tooltip("플레이어를 잃었을 때 다시 찾는 주기(초).")]
    [SerializeField] private float _targetSearchInterval = 1f;

    [Header("공격")]
    [Tooltip("이 거리 안에 들어오면 멈춰서 공격을 준비한다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _attackRange = 2.5f;
    [Tooltip("이 각도 안에 플레이어가 들어와야 공격을 시작한다.")]
    [SerializeField] private float _facingAngle = 35f;
    [SerializeField] private float _attackCooldown = 0.5f;
    [Tooltip("트리거를 넣은 뒤 실제로 공격 상태로 넘어가지 않으면 이 시간 뒤에 포기한다.")]
    [SerializeField] private float _attackEntryTimeout = 2f;

    [Header("공격 예고")]
    [Tooltip("공격 모션이 시작되기 전에 지면 예고를 보여주는 시간(초). 0이면 예고 없이 바로 공격한다.")]
    [SerializeField] private float _telegraphDuration = 0.3f;
    [Tooltip("예고 중 플레이어가 이 거리 밖으로 벗어나면 공격을 취소한다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _telegraphCancelRange = 4f;
    [Tooltip("격노 후 예고 시간 배율. 1보다 작으면 더 빠르게 공격한다.")]
    [SerializeField] private float _rageTelegraphMultiplier = 0.75f;

    [Header("패링")]
    [Tooltip("패링으로 공격이 끊긴 뒤 다시 공격하기까지 기다리는 시간(초).")]
    [SerializeField] private float _parryRecoveryTime = 0.5f;

    [Header("격노")]
    [Tooltip("격노(세트4 각성) 중 이동 속도 배율.")]
    [SerializeField] private float _rageSpeedMultiplier = 1.25f;
    [Tooltip("표효가 끝난 뒤 격노가 유지되는 시간(초). 지나면 일반 상태로 돌아간다.")]
    [SerializeField] private float _rageDuration = 10f;
    [Tooltip("격노가 풀린 뒤 다음 그로기가 끝날 때 다시 격노할지. 해제하면 첫 그로기 뒤 한 번만 격노한다.")]
    [SerializeField] private bool _canRageAgain = true;

    private EliteRig _rig;
    private EliteMotor _motor;
    private ParryStack _parryStack;
    private EliteTargetFinder _targetFinder;
    private EliteAttackSelector _attackSelector;
    private EliteRageController _rageController;

    private State _state = State.Idle;

    public bool IsAttacking => _state == State.Attack;
    public bool IsChasing => _state == State.Chase;
    public bool IsGroggy => _state == State.Groggy;
    public bool IsDead => _state == State.Dead;
    public bool IsRaging => _rageController != null && _rageController.IsRaging;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _motor = _rig.Motor;
        _parryStack = _rig.ParryStack;

        _targetFinder = new EliteTargetFinder(transform, _targetSearchInterval);
        _attackSelector = new EliteAttackSelector(
            _rig, _attackCooldown, _attackEntryTimeout, _telegraphDuration, _telegraphCancelRange, _rageTelegraphMultiplier);
        _rageController = new EliteRageController(_rig, _rageSpeedMultiplier, _rageDuration, _canRageAgain);

        if (_parryStack != null) _parryStack.GroggyChanged += OnGroggyChanged;
        _rig.Died += OnDied;
        _rig.AttackInterrupted += OnAttackInterrupted;
    }

    private void Start()
    {
        _motor.StopMoving();
        _targetFinder.Initialize();
    }

    private void OnDestroy()
    {
        if (_parryStack != null) _parryStack.GroggyChanged -= OnGroggyChanged;
        if (_rig != null)
        {
            _rig.Died -= OnDied;
            _rig.AttackInterrupted -= OnAttackInterrupted;
        }
    }

    private void Update()
    {
        _targetFinder.Update();

        if (_state == State.Dead) return;
        _rageController.TickRageTimer();
        if (_state == State.Groggy) { _motor.StopMoving(); return; }
        if (_state == State.Rage) { if (_rageController.TickRoar()) _state = State.Chase; return; }

        if (!_targetFinder.HasTarget)
        {
            _state = State.Idle;
            _motor.StopMoving();
            return;
        }

        switch (_state)
        {
            case State.Idle: TickIdle(); break;
            case State.Chase: TickChase(); break;
            case State.Approach: TickApproach(); break;
            case State.Telegraph: TickTelegraph(); break;
            case State.Attack: TickAttack(); break;
        }
    }

    private void OnDied()
    {
        _rig.CancelEffects();
        _state = State.Dead;
        _motor.StopMoving();

        // Groggy 값이 남아 있으면 Any State 전환이 사망 모션을 덮어쓴다.
        _rageController.OnGroggyEnd();
        enabled = false;
    }

    // 패링으로 공격이 끊겼다. 그로기 패링이면 이미 Groggy 상태라 건드리지 않는다.
    private void OnAttackInterrupted()
    {
        if (_state != State.Telegraph && _state != State.Attack) return;

        _state = State.Approach;
        _attackSelector.SetCooldown(_parryRecoveryTime);
    }

    private void TickIdle()
    {
        _motor.StopMoving();
        if (_targetFinder.DistanceToTarget() <= _aggroRange) _state = State.Chase;
    }

    private void TickChase()
    {
        if (_targetFinder.DistanceToTarget() > _loseRange) { _state = State.Idle; return; }

        float distance = AttackDistanceToTarget();
        if (distance <= _attackRange) { _state = State.Approach; _motor.StopMoving(); return; }

        // 원거리 공격(UpAttack 등)을 쓸 수 있는 거리면 멈춰서 공격을 준비한다.
        if (_attackSelector.CanAttack && _attackSelector.HasUsableAttack(distance, IsRaging))
        {
            _state = State.Approach;
            _motor.StopMoving();
            return;
        }

        Vector3 targetPos = _targetFinder.Target.position;
        _motor.Chase(targetPos);
        Vector3 desiredVelocity = _motor.DesiredVelocity;
        if (desiredVelocity.sqrMagnitude > 0.01f) _motor.FaceDirection(desiredVelocity);
        else _motor.FacePosition(targetPos);
    }

    private void TickApproach()
    {
        if (_targetFinder.DistanceToTarget() > _loseRange) { _state = State.Idle; return; }

        float distance = AttackDistanceToTarget();
        if (distance > _attackRange * 1.2f && !_attackSelector.HasUsableAttack(distance, IsRaging)) { _state = State.Chase; return; }

        Vector3 targetPos = _targetFinder.Target.position;
        _motor.StopMoving();
        _motor.FacePosition(targetPos);

        if (!_attackSelector.CanAttack || !_motor.IsFacing(targetPos, _facingAngle)) return;
        if (!_attackSelector.TryStartTelegraph(IsRaging, targetPos, distance)) return;

        _state = State.Telegraph;
    }

    private void TickTelegraph()
    {
        _motor.StopMoving();
        if (!_targetFinder.HasTarget)
        {
            _rig.CancelEffects();
            _state = State.Idle;
            return;
        }

        if (AttackDistanceToTarget() > _attackSelector.TelegraphCancelRange)
        {
            _rig.CancelEffects();
            _state = State.Chase;
            _attackSelector.SetCooldown(_attackCooldown * 0.5f);
            return;
        }

        if (_attackSelector.IsTelegraphCompleted())
        {
            _attackSelector.StartAttack();
            _state = State.Attack;
        }
    }

    private void TickAttack()
    {
        if (_attackSelector.TickAttack())
        {
            _state = State.Approach;
        }
    }

    // 공격 판단(공격 사거리, 공격별 사용 거리, 예고 취소 거리)에 쓰는 플레이어와의 거리.
    // 엘리트가 커지면 판정 범위도 같은 배율로 커지므로, 실제 거리를 크기 배율로 나눠 크기 1 기준 거리로 바꾼다.
    // 감지·추격 포기 거리(_aggroRange / _loseRange)는 덩치와 무관하므로 실제 거리를 그대로 쓴다.
    private float AttackDistanceToTarget()
    {
        return _targetFinder.DistanceToTarget() / Mathf.Max(MinSizeScale, _rig.SizeScale);
    }

    private void OnGroggyChanged(bool groggy)
    {
        if (_state == State.Dead) return;

        if (groggy)
        {
            _rageController.OnGroggyStart();
            _state = State.Groggy;
            return;
        }

        _rageController.OnGroggyEnd();

        if (_state != State.Groggy) return;

        if (_rageController.CanEnterRage)
        {
            _rageController.EnterRage();
            _state = State.Rage;
            return;
        }

        _state = State.Chase;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _aggroRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _attackRange * GetComponent<EliteRig>().SizeScale);
    }
}
