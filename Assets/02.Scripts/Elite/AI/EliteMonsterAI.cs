using UnityEngine;

[RequireComponent(typeof(EliteRig))]
public class EliteMonsterAI : MonoBehaviour
{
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

    [Header("배회")]
    [Tooltip("공격 사이 대기 시간(공격 쿨다운) 동안 플레이어 주변을 좌우로 도는 속도(m/s). 엘리트 크기 1 기준이며 크기 배율이 곱해진다. 0이면 배회하지 않는다.")]
    [SerializeField] private float _strafeSpeed = 1.5f;
    [Tooltip("남은 대기 시간이 이보다 짧으면 배회를 시작하지 않는다(초). 너무 짧게 움찔거리는 것을 막는다.")]
    [SerializeField] private float _minStrafeTime = 0.4f;
    [Tooltip("배회 중 플레이어와 유지할 최소 거리. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _strafeMinDistance = 1.8f;

    [Header("격노")]
    [Tooltip("체력이 최대 체력의 이 비율 이하로 떨어지면 격노한다. 한 번 격노하면 죽을 때까지 유지된다.")]
    [SerializeField, Range(0f, 1f)] private float _rageHealthRatio = 0.5f;
    [Tooltip("격노 중 이동 속도 배율")]
    [SerializeField] private float _rageSpeedMultiplier = 1.25f;
    [Tooltip("격노 중 공격 쿨다운 배율. 1 = 일반과 동일, 1.5 = 1.5배 빠르게, 0.5 = 0.5배 느리게.")]
    [SerializeField] private float _rageAttackCooldownMultiplier = 1f;

    private EliteRig _rig;
    private EliteMotor _motor;
    private ParryStack _parryStack;
    private EliteTargetFinder _targetFinder;
    private EliteAttackSelector _attackSelector;
    private EliteRageController _rageController;

    private State _state = State.Idle;

    // 배회 방향(1 = 오른쪽, -1 = 왼쪽)과 유지할 거리. 마지막으로 배회한 프레임이 끊기면 다음 배회는 새로 정한다.
    private int _strafeDirection;
    private float _strafeDistance;
    private int _lastStrafeFrame = -1;

    public bool IsRaging => _rageController != null && _rageController.IsRaging;

    // 지금 교전 중인 대상. 대상이 없거나 죽었으면 null 이다. 전투 배경음악이 거리를 잴 때 쓴다.
    public Transform Target => _targetFinder != null && _targetFinder.HasTarget ? _targetFinder.Target : null;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _motor = _rig.Motor;
        _parryStack = _rig.ParryStack;

        _targetFinder = new EliteTargetFinder(transform, _targetSearchInterval);
        _attackSelector = new EliteAttackSelector(
            _rig, _attackCooldown, _attackEntryTimeout, _telegraphDuration, _telegraphCancelRange,
            _rageTelegraphMultiplier, _rageAttackCooldownMultiplier);
        _rageController = new EliteRageController(_rig, _rageSpeedMultiplier);

        if (_parryStack != null) _parryStack.GroggyChanged += OnGroggyChanged;
        if (_rig.Damageable != null) _rig.Damageable.Damaged += OnDamaged;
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
            if (_rig.Damageable != null) _rig.Damageable.Damaged -= OnDamaged;
            _rig.Died -= OnDied;
            _rig.AttackInterrupted -= OnAttackInterrupted;
        }

        _rageController?.CancelRoar();
    }

    private void Update()
    {
        _targetFinder.Update();

        if (_state == State.Dead) return;
        if (_state == State.Groggy) { _motor.StopMoving(); return; }
        if (_state == State.Rage) { if (_rageController.TickRoar()) _state = State.Chase; return; }

        if (!_targetFinder.HasTarget)
        {
            TickNoTarget();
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

        _rageController.OnGroggyEnd();
        _rageController.CancelRoar();
        enabled = false;
    }

    private void OnAttackInterrupted()
    {
        if (_state != State.Telegraph && _state != State.Attack) return;

        _state = State.Approach;
        _attackSelector.SetCooldown(_parryRecoveryTime);
    }

    // 대상이 없거나 죽었으면 멈춘다. 예고는 바로 거두고, 이미 휘두른 공격은 모션이 끝날 때까지 마무리한다.
    private void TickNoTarget()
    {
        _motor.StopMoving();

        if (_state == State.Attack)
        {
            if (_attackSelector.TickAttack(IsRaging)) _state = State.Idle;
            return;
        }

        if (_state == State.Telegraph) _rig.CancelEffects();

        _state = State.Idle;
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
        if (TickStrafe(targetPos)) return;

        _motor.StopMoving();
        _motor.FacePosition(targetPos);

        if (!_attackSelector.CanAttack || !_motor.IsFacing(targetPos, _facingAngle)) return;
        if (!_attackSelector.TryStartTelegraph(IsRaging, targetPos, distance)) return;

        _state = State.Telegraph;
    }

    // 공격 대기 시간 동안 플레이어를 바라보며 좌우로 돈다. 배회했으면 true.
    private bool TickStrafe(Vector3 targetPos)
    {
        if (_strafeSpeed <= 0f || _attackSelector.CanAttack) return false;

        float sizeScale = Mathf.Max(MinSizeScale, _rig.SizeScale);
        bool isContinuing = Time.frameCount - _lastStrafeFrame <= 1;
        if (!isContinuing)
        {
            if (_attackSelector.RemainingCooldown < _minStrafeTime) return false;

            _strafeDirection = Random.value < 0.5f ? -1 : 1;
            _strafeDistance = Mathf.Max(_targetFinder.DistanceToTarget(), _strafeMinDistance * sizeScale);
        }

        _lastStrafeFrame = Time.frameCount;
        float speed = _strafeSpeed * sizeScale;

        // 벽이나 NavMesh 끝에 막히면 반대쪽으로 돈다. 양쪽 다 막히면 제자리에서 기다린다.
        if (!_motor.Strafe(targetPos, _strafeDirection, speed, _strafeDistance))
        {
            _strafeDirection = -_strafeDirection;
            if (!_motor.Strafe(targetPos, _strafeDirection, speed, _strafeDistance)) _motor.StopMoving();
        }

        _motor.FaceDirection(targetPos - transform.position);
        return true;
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
        if (_attackSelector.TickAttack(IsRaging))
        {
            _state = State.Approach;
        }
    }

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

        // 그로기 중에 체력이 격노 기준 아래로 떨어졌으면 일어나자마자 격노한다.
        if (ShouldEnterRage())
        {
            EnterRage();
            return;
        }

        _state = State.Chase;
    }

    // 체력이 격노 기준 아래로 떨어지면 하던 공격을 끊고 바로 격노한다. 그로기 중이면 그로기가 끝날 때 들어간다.
    private void OnDamaged(DamageInfo damageInfo)
    {
        if (!ShouldEnterRage()) return;

        InterruptAndEnterRage();
    }

    // 테스트용. 체력과 상관없이 바로 격노한다. 이미 격노했거나 사망·그로기 중이면 무시한다.
    public void ForceRage()
    {
        if (_rageController == null || _rageController.IsRaging) return;

        InterruptAndEnterRage();
    }

    private void InterruptAndEnterRage()
    {
        if (_state == State.Dead || _state == State.Groggy || _state == State.Rage) return;

        if (_state == State.Telegraph || _state == State.Attack)
        {
            _rig.InterruptAttack(false);
        }

        EnterRage();
    }

    // 맞아서 체력이 0이 된 경우는 바로 사망 처리되므로 격노하지 않는다.
    private bool ShouldEnterRage()
    {
        EliteDamageable damageable = _rig.Damageable;
        if (_rageController.IsRaging || damageable == null || damageable.Health <= 0f) return false;

        return damageable.Health <= damageable.MaxHealth * _rageHealthRatio;
    }

    private void EnterRage()
    {
        _rageController.EnterRage(Target);
        _state = State.Rage;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _aggroRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _attackRange * GetComponent<EliteRig>().SizeScale);
    }
}
