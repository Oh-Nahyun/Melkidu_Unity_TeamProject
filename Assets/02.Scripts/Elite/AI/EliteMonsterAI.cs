using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(EliteRig))]
public class EliteMonsterAI : MonoBehaviour
{
    private const float MinSizeScale = 0.01f;

    // 도약 착지 지점 근처에서 NavMesh 를 찾는 반경 (m, 엘리트 크기 1 기준).
    private const float LandingSampleRadius = 1.5f;

    // 도약 경로가 기둥·벽에 막혔는지 검사하는 높이 (m, 엘리트 크기 1 기준).
    private const float LeapClearanceHeight = 1.2f;

    // 이보다 짧게 밀려나는 회피는 하지 않는다 (m, 엘리트 크기 1 기준).
    private const float MinDodgeDistance = 1f;

    private static readonly int LeapHash = Animator.StringToHash("Leap");
    private static readonly int DodgeHash = Animator.StringToHash("Dodge");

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
        Dodge,
        Leap,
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
    [Tooltip("격노 중 이동 속도 배율")]
    [SerializeField] private float _rageSpeedMultiplier = 1.25f;
    [Tooltip("격노 중 공격 쿨다운 배율. 1 = 일반과 동일, 1.5 = 1.5배 빠르게, 0.5 = 0.5배 느리게.")]
    [SerializeField] private float _rageAttackCooldownMultiplier = 1f;
    [Tooltip("격노가 유지되는 시간")]
    [SerializeField] private float _rageDuration = 10f;
    private bool _canRageAgain = true;

    [Header("점프 공통")]
    [Tooltip("뒤로 회피와 도약 접근이 함께 쓰는 대기 시간(초). 둘 중 하나를 시작하면 이 시간이 지나기 전에는 다른 조건을 모두 만족해도 둘 다 하지 않는다.")]
    [SerializeField, Min(0f)] private float _jumpCooldown = 3f;

    [Header("뒤로 회피")]
    [Tooltip("공격 대기 중 타격을 받을 때 뒤로 점프해 피할 확률 (0 ~ 1). 아래 조건을 모두 만족할 때만 굴린다.")]
    [SerializeField, Range(0f, 1f)] private float _dodgeChance = 0.35f;
    [Tooltip("다음 공격까지 이 시간(초) 이상 남았을 때만 피한다.")]
    [SerializeField, Min(0f)] private float _dodgeMinRemainingCooldown = 0.2f;
    [Tooltip("한 번 피한 뒤 다시 피할 수 있기까지의 시간(초).")]
    [SerializeField, Min(0f)] private float _dodgeCooldown = 4f;
    [Tooltip("뒤로 물러나는 거리 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _dodgeDistance = 3f;
    [Tooltip("회피 점프 높이 (m). 점프 모션 위에 더해진다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _dodgeArcHeight = 0.6f;

    [Header("도약 접근")]
    [Tooltip("플레이어가 이 거리 이상 멀면 도약할 수 있다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _leapMinDistance = 6f;
    [Tooltip("플레이어가 이 거리보다 멀면 도약하지 않는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _leapMaxDistance = 13f;
    [Tooltip("도약할 수 있을 때 실제로 도약할 확률 (0 ~ 1). 아래 주기마다 한 번 굴린다.")]
    [SerializeField, Range(0f, 1f)] private float _leapChance = 0.5f;
    [Tooltip("도약 여부를 굴리는 주기(초).")]
    [SerializeField, Min(0.01f)] private float _leapDecisionInterval = 1f;
    [Tooltip("한 번 도약한 뒤 다시 도약할 수 있기까지의 시간(초).")]
    [SerializeField, Min(0f)] private float _leapCooldown = 8f;
    [Tooltip("플레이어 앞 몇 m 에 내려앉을지. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _leapLandDistance = 1.6f;
    [Tooltip("도약 높이 (m). 점프 모션 위에 더해진다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _leapArcHeight = 2.5f;
    [Tooltip("착지 직후 고를 근접 공격의 최대 사용 거리. 이 이하이고 최소 사용 거리가 0인, 강 공격이 아닌 공격 중에서 고른다.")]
    [SerializeField, Min(0f)] private float _leapMeleeMaxDistance = 3f;

    [Header("도약 모션 (anim_sword_Jump)")]
    [Tooltip("발이 땅에서 떨어지는 순간 (정규화 시간). 이때부터 수평으로 옮긴다.")]
    [SerializeField, Range(0f, 1f)] private float _leapTakeoffNormalizedTime = 0.24f;
    [Tooltip("착지 순간 (정규화 시간). 이때 목표 지점에 닿는다.")]
    [SerializeField, Range(0f, 1f)] private float _leapLandNormalizedTime = 0.59f;
    [Tooltip("회피가 끝나 다시 움직이는 순간 (정규화 시간).")]
    [SerializeField, Range(0f, 1f)] private float _leapExitNormalizedTime = 0.85f;

    private EliteRig _rig;
    private EliteMotor _motor;
    private ParryStack _parryStack;
    private EliteTargetFinder _targetFinder;
    private EliteAttackSelector _attackSelector;
    private EliteRageController _rageController;
    private EliteLeap _leap;

    private float _nextJumpTime;
    private float _nextDodgeTime;
    private float _nextLeapTime;
    private float _nextLeapDecisionTime;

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
        _rageController = new EliteRageController(_rig, _rageSpeedMultiplier, _rageDuration, _canRageAgain);
        _leap = new EliteLeap(_rig, _leapTakeoffNormalizedTime, _leapLandNormalizedTime, _leapExitNormalizedTime);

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

        _rageController?.CancelRoar();
    }

    private void Update()
    {
        _targetFinder.Update();

        if (_state == State.Dead) return;
        _rageController.TickRageTimer();
        if (_state == State.Groggy) { _motor.StopMoving(); return; }
        if (_state == State.Rage) { if (_rageController.TickRoar()) _state = State.Chase; return; }
        if (_state == State.Dodge) { TickDodge(); return; }
        if (_state == State.Leap) { TickLeap(); return; }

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
        CancelLeap();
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
        if (TryStartLeap(distance)) return;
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
        if (TryStartLeap(distance)) return;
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
            _attackSelector.StartAttack(_targetFinder.Target, IsRaging);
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
            CancelLeap();
            _rageController.OnGroggyStart();
            _state = State.Groggy;
            return;
        }

        _rageController.OnGroggyEnd();

        if (_state != State.Groggy) return;

        if (_rageController.CanEnterRage)
        {
            _rageController.EnterRage(Target);
            _state = State.Rage;
            return;
        }

        _state = State.Chase;
    }

    // 테스트용. 그로기 없이 바로 격노한다. 격노에 들어갈 수 없거나 사망·그로기·격노 중이면 무시한다.
    public void ForceRage()
    {
        if (_rageController == null || !_rageController.CanEnterRage) return;
        if (_state == State.Dead || _state == State.Groggy || _state == State.Rage) return;

        if (_state == State.Telegraph || _state == State.Attack)
        {
            _rig.InterruptAttack(false);
        }

        CancelLeap();
        _rageController.EnterRage(Target);
        _state = State.Rage;
    }

    // 공격 대기 중(다음 공격까지 남은 시간이 충분할 때) 타격을 받으면 확률적으로 뒤로 점프해 피한다. 피했으면 true 이고 그 타격은 들어가지 않는다.
    public bool TryDodge()
    {
        if (_state != State.Approach && _state != State.Chase) return false;
        if (_rig.IsDead || _rig.IsInvulnerable || !_targetFinder.HasTarget) return false;
        if (_attackSelector.RemainingCooldown < _dodgeMinRemainingCooldown) return false;
        if (Time.time < _nextJumpTime || Time.time < _nextDodgeTime || Random.value >= _dodgeChance) return false;

        float sizeScale = Mathf.Max(MinSizeScale, _rig.SizeScale);
        Vector3 position = transform.position;
        Vector3 away = position - _targetFinder.Target.position;
        away.y = 0f;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;

        // 뒤가 벽·낭떠러지면 그 앞까지만 물러난다. 너무 짧으면 피하지 않는다.
        Vector3 landing = position + away * (_dodgeDistance * sizeScale);
        if (NavMesh.Raycast(position, landing, out NavMeshHit hit, _rig.Agent.areaMask)) landing = hit.position;
        if ((landing - position).magnitude < MinDodgeDistance * sizeScale) return false;

        _nextDodgeTime = Time.time + _dodgeCooldown;
        _nextJumpTime = Time.time + _jumpCooldown;
        _rig.SetInvulnerable(true);
        _leap.Begin(DodgeHash, landing, _dodgeArcHeight * sizeScale, _targetFinder.Target, true);
        _state = State.Dodge;
        return true;
    }

    // 회피 중에는 무적이고, 착지하면 다시 맞는다. 모션이 끝나면 공격 대기로 돌아간다.
    private void TickDodge()
    {
        bool isFinished = _leap.Tick();
        if (_leap.HasLanded || isFinished) _rig.SetInvulnerable(false);
        if (isFinished) _state = State.Approach;
    }

    // 멀리 있는 플레이어 앞으로 도약한다. 공격할 수 있고 근접 공격이 있을 때만, 정해진 주기마다 확률로 정한다.
    private bool TryStartLeap(float distance)
    {
        if (distance < _leapMinDistance || distance > _leapMaxDistance) return false;
        if (!_attackSelector.CanAttack || Time.time < _nextJumpTime || Time.time < _nextLeapTime || Time.time < _nextLeapDecisionTime) return false;

        _nextLeapDecisionTime = Time.time + _leapDecisionInterval;
        if (Random.value >= _leapChance) return false;
        if (!TryGetLeapLanding(out Vector3 landing) || !IsLeapPathClear(landing)) return false;

        _nextLeapTime = Time.time + _leapCooldown;
        _nextJumpTime = Time.time + _jumpCooldown;
        _leap.Begin(LeapHash, landing, _leapArcHeight * Mathf.Max(MinSizeScale, _rig.SizeScale), _targetFinder.Target, false);
        _state = State.Leap;
        return true;
    }

    // 공중에서도 플레이어 앞으로 착지 지점을 고치고, 착지하는 순간 근접 공격을 바로 시작한다.
    private void TickLeap()
    {
        if (_targetFinder.HasTarget && TryGetLeapLanding(out Vector3 landing)) _leap.SetLanding(landing);

        bool isFinished = _leap.Tick();
        if (_leap.HasLanded)
        {
            _leap.Cancel();
            bool attacked = _targetFinder.HasTarget
                && _attackSelector.TryStartImmediateMelee(_targetFinder.Target, IsRaging, _leapMeleeMaxDistance);
            _state = attacked ? State.Attack : State.Approach;
            return;
        }

        if (isFinished) _state = State.Approach;
    }

    // 플레이어 앞 _leapLandDistance 지점 근처의 NavMesh 위 자리.
    private bool TryGetLeapLanding(out Vector3 landing)
    {
        float sizeScale = Mathf.Max(MinSizeScale, _rig.SizeScale);
        Vector3 target = _targetFinder.Target.position;
        Vector3 fromTarget = transform.position - target;
        fromTarget.y = 0f;
        fromTarget = fromTarget.sqrMagnitude > 0.0001f ? fromTarget.normalized : -transform.forward;

        Vector3 desired = target + fromTarget * (_leapLandDistance * sizeScale);
        bool found = NavMesh.SamplePosition(desired, out NavMeshHit hit, LandingSampleRadius * sizeScale, _rig.Agent.areaMask);
        landing = found ? hit.position : desired;
        return found;
    }

    // 도약 경로 아래가 끊기거나(낭떠러지) 기둥·벽이 가로막으면 도약하지 않는다.
    private bool IsLeapPathClear(Vector3 landing)
    {
        Vector3 position = transform.position;
        if (NavMesh.Raycast(position, landing, out _, _rig.Agent.areaMask)) return false;

        Vector3 clearance = Vector3.up * (LeapClearanceHeight * Mathf.Max(MinSizeScale, _rig.SizeScale));
        int obstacleMask = 1 << Layers.Environment;
        return !Physics.Linecast(position + clearance, landing + clearance, obstacleMask, QueryTriggerInteraction.Ignore);
    }

    private void CancelLeap()
    {
        if (_state == State.Dodge) _rig.SetInvulnerable(false);
        _leap?.Cancel();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _aggroRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _attackRange * GetComponent<EliteRig>().SizeScale);
    }
}
