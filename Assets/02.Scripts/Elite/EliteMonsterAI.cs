using UnityEngine;

// 엘리트 몬스터 상태 머신.
// 흐름: Idle → Chase → (사거리 진입) Approach(정지 + 회전) → Attack → 쿨다운 → 반복
//       패링 누적 3회 → Groggy → (첫 그로기 종료 시) Rage(세트4 각성) → 다시 추격
// 공격은 제자리에서 재생되고, 애니메이터가 Locomotion 으로 돌아오면 종료로 판정한다.
[RequireComponent(typeof(EliteMotor))]
public class EliteMonsterAI : MonoBehaviour
{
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
    [SerializeField] private float _attackRange = 2.5f;

    [Tooltip("이 각도 안에 플레이어가 들어와야 공격을 시작한다.")]
    [SerializeField] private float _facingAngle = 25f;

    [SerializeField] private float _attackCooldown = 1f;

    [Tooltip("트리거를 넣은 뒤 실제로 공격 상태로 넘어가지 않으면 이 시간 뒤에 포기한다.")]
    [SerializeField] private float _attackEntryTimeout = 2f;

    [Header("공격 예고")]
    [Tooltip("공격 모션이 시작되기 전에 지면 예고를 보여주는 시간(초). 0이면 예고 없이 바로 공격한다.")]
    [SerializeField] private float _telegraphDuration = 0.4f;

    [Tooltip("예고 중 플레이어가 이 거리 밖으로 벗어나면 공격을 취소한다.")]
    [SerializeField] private float _telegraphCancelRange = 4f;

    [Tooltip("격노 후 예고 시간 배율. 1보다 작으면 더 빠르게 공격한다.")]
    [SerializeField] private float _rageTelegraphMultiplier = 0.75f;

    [Tooltip("비워두면 같은 오브젝트에서 찾는다.")]
    [SerializeField] private EliteTelegraph _telegraph;

    [Tooltip("비워두면 같은 오브젝트에서 찾는다.")]
    [SerializeField] private EliteWeaponGlow _weaponGlow;

    [Tooltip("비워두면 같은 오브젝트에서 찾는다.")]
    [SerializeField] private EliteAttack _attack;

    [Header("격노")]
    [Tooltip("첫 그로기 이후 세트4로 각성할 때의 이동 속도 배율.")]
    [SerializeField] private float _rageSpeedMultiplier = 1.25f;

    [Tooltip("비워두면 같은 오브젝트에서 찾는다.")]
    [SerializeField] private EliteMaterialSwapper _materialSwapper;

    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");
    private static readonly int Hit1Hash = Animator.StringToHash("Hit1");
    private static readonly int Hit2Hash = Animator.StringToHash("Hit2");
    private static readonly int RageHash = Animator.StringToHash("Rage");

    private static readonly int[] AttackHashes =
    {
        Animator.StringToHash("Attack1"),
        Animator.StringToHash("Attack2"),
        Animator.StringToHash("Attack3"),
        Animator.StringToHash("Attack4"),
        Animator.StringToHash("Attack5"),
        Animator.StringToHash("Attack6"),
        Animator.StringToHash("Attack7"),
    };

    private EliteMotor _motor;
    private Animator _animator;
    private ParryStack _parryStack;
    private Transform _player;

    private State _state = State.Idle;
    private int _lastAttackIndex = -1;
    private int _telegraphIndex;
    private float _nextAttackTime;
    private float _attackEnterTime;
    private float _telegraphEnterTime;
    private float _telegraphDurationCurrent;
    private float _searchTimer;

    private bool _attackEntered;
    private bool _hasRaged;
    private bool _rageStarted;
    private float _rageEnterTime;

    public bool IsAttacking => _state == State.Attack;
    public bool IsChasing => _state == State.Chase;
    public bool IsGroggy => _state == State.Groggy;
    public bool IsDead => _state == State.Dead;
    public bool HasRaged => _hasRaged;

    private void Awake()
    {
        _motor = GetComponent<EliteMotor>();
        _animator = GetComponent<Animator>();
        _parryStack = GetComponent<ParryStack>();

        if (_telegraph == null)
        {
            _telegraph = GetComponent<EliteTelegraph>();
        }

        if (_weaponGlow == null)
        {
            _weaponGlow = GetComponent<EliteWeaponGlow>();
        }

        if (_attack == null)
        {
            _attack = GetComponent<EliteAttack>();
        }

        if (_materialSwapper == null)
        {
            _materialSwapper = GetComponent<EliteMaterialSwapper>();
        }

        if (_parryStack != null)
        {
            _parryStack.GroggyChanged += OnGroggyChanged;
        }

        if (_animator == null)
        {
            Debug.LogError("[EliteMonsterAI] 같은 오브젝트에 Animator 가 없습니다.", this);
        }
    }

    private void Start()
    {
        _motor.StopMoving();
        _player = FindPlayer();
    }

    private void OnDestroy()
    {
        if (_parryStack != null)
        {
            _parryStack.GroggyChanged -= OnGroggyChanged;
        }
    }

    private void Update()
    {
        UpdateTarget();

        if (_state == State.Dead)
        {
            return;
        }

        if (_state == State.Groggy)
        {
            _motor.StopMoving();
            return;
        }

        if (_state == State.Rage)
        {
            TickRage();
            return;
        }

        // 피격 모션이 끼어들면 이동/공격을 멈춘다.
        if (IsPlayingHitReaction())
        {
            _motor.StopMoving();

            if (_state == State.Telegraph || _state == State.Attack)
            {
                CancelTelegraph();
                _state = State.Approach;
                _nextAttackTime = Time.time + _attackCooldown;
            }

            return;
        }

        if (_player == null)
        {
            _state = State.Idle;
            _motor.StopMoving();
            return;
        }

        switch (_state)
        {
            case State.Idle:
                TickIdle();
                break;

            case State.Chase:
                TickChase();
                break;

            case State.Approach:
                TickApproach();
                break;

            case State.Telegraph:
                TickTelegraph();
                break;

            case State.Attack:
                TickAttack();
                break;
        }
    }

    // EliteDamageable 이 사망 시 호출한다.
    public void OnDeath()
    {
        CancelTelegraph();
        _state = State.Dead;
        _motor.StopMoving();
        enabled = false;
    }

    private void TickIdle()
    {
        _motor.StopMoving();

        if (DistanceToPlayer() <= _aggroRange)
        {
            _state = State.Chase;
        }
    }

    private void TickChase()
    {
        float distance = DistanceToPlayer();

        if (distance > _loseRange)
        {
            _state = State.Idle;
            return;
        }

        if (distance <= _attackRange)
        {
            _state = State.Approach;
            _motor.StopMoving();
            return;
        }

        _motor.Chase(_player.position);

        // 이동 중에는 진행 방향을, 멈춰 있으면 플레이어를 바라본다.
        Vector3 desiredVelocity = _motor.DesiredVelocity;
        if (desiredVelocity.sqrMagnitude > 0.01f)
        {
            _motor.FaceDirection(desiredVelocity);
        }
        else
        {
            _motor.FacePosition(_player.position);
        }
    }

    private void TickApproach()
    {
        float distance = DistanceToPlayer();

        if (distance > _loseRange)
        {
            _state = State.Idle;
            return;
        }

        if (distance > _attackRange * 1.2f)
        {
            _state = State.Chase;
            return;
        }

        _motor.StopMoving();
        _motor.FacePosition(_player.position);

        if (Time.time < _nextAttackTime)
        {
            return;
        }

        if (!_motor.IsFacing(_player.position, _facingAngle))
        {
            return;
        }

        StartTelegraph();
    }

    // 예고 단계. 방향을 확정하고 지면 표시를 띄운 뒤, 시간이 지나면 공격을 시작한다.
    private void StartTelegraph()
    {
        _telegraphIndex = PickAttackIndex();
        _lastAttackIndex = _telegraphIndex;

        float multiplier = _hasRaged ? _rageTelegraphMultiplier : 1f;
        _telegraphDurationCurrent = Mathf.Max(0f, _telegraphDuration) * multiplier;

        _motor.StopMoving();

        // 예고가 뜨는 순간 방향을 확정한다. 이후에는 쫓지 않는다 (피할 수 있어야 한다).
        _motor.SnapFacePosition(_player.position);

        EliteAttack.AttackData attack = _attack != null ? _attack.GetAttack(_telegraphIndex) : null;

        if (_telegraph != null && attack != null && _telegraphDurationCurrent > 0f)
        {
            _telegraph.Begin(attack, _telegraphDurationCurrent);
        }

        if (_weaponGlow != null)
        {
            _weaponGlow.Charge(attack == null || attack.Parryable);
        }

        _telegraphEnterTime = Time.time;
        _state = State.Telegraph;
    }

    private void TickTelegraph()
    {
        _motor.StopMoving();

        if (_player == null)
        {
            CancelTelegraph();
            _state = State.Idle;
            return;
        }

        // 너무 멀어지면 예고를 접고 다시 쫓는다.
        if (DistanceToPlayer() > _telegraphCancelRange)
        {
            CancelTelegraph();
            _state = State.Chase;
            _nextAttackTime = Time.time + _attackCooldown * 0.5f;
            return;
        }

        if (Time.time - _telegraphEnterTime < _telegraphDurationCurrent)
        {
            return;
        }

        StartAttack(_telegraphIndex);
    }

    private void CancelTelegraph()
    {
        if (_telegraph != null)
        {
            _telegraph.Cancel();
        }

        if (_weaponGlow != null)
        {
            _weaponGlow.Off();
        }
    }

    private void TickAttack()
    {
        if (_animator == null)
        {
            return;
        }

        AnimatorStateInfo stateInfo = _animator.GetCurrentAnimatorStateInfo(0);

        // 아직 공격 상태로 진입하지 않은 구간.
        if (!_attackEntered)
        {
            if (stateInfo.shortNameHash != LocomotionHash)
            {
                _attackEntered = true;
                return;
            }

            if (Time.time - _attackEnterTime >= _attackEntryTimeout)
            {
                Debug.LogWarning("[EliteMonsterAI] 공격 상태로 진입하지 못했습니다.", this);
                EndAttack();
            }

            return;
        }

        // 애니메이터가 Locomotion 으로 복귀하면 공격 종료.
        if (stateInfo.shortNameHash == LocomotionHash)
        {
            EndAttack();
        }
    }

    private void TickRage()
    {
        _motor.StopMoving();

        if (_animator == null)
        {
            _state = State.Chase;
            return;
        }

        // Rage 모션으로 진입하는 것을 한 번 확인한 뒤 복귀를 기다린다.
        if (!_rageStarted)
        {
            AnimatorStateInfo stateInfo = _animator.GetCurrentAnimatorStateInfo(0);

            if (_animator.IsInTransition(0) || stateInfo.shortNameHash == RageHash)
            {
                _rageStarted = true;
            }
            else if (Time.time - _rageEnterTime > 1f)
            {
                // Rage 트리거가 소비되지 않은 경우 (안전장치).
                _state = State.Chase;
            }

            return;
        }

        if (!_animator.IsInTransition(0) &&
            _animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionHash)
        {
            _state = State.Chase;
        }
    }

    private void StartAttack(int attackIndex)
    {
        // AnyState 트리거가 남아 있으면 엉뚱한 공격이 나가므로 항상 초기화한다.
        ResetAttackTriggers();
        _animator.SetTrigger(AttackHashes[attackIndex]);

        _attackEnterTime = Time.time;
        _attackEntered = false;
        _state = State.Attack;
    }

    private void EndAttack()
    {
        if (_telegraph != null)
        {
            _telegraph.End();
        }

        if (_weaponGlow != null)
        {
            _weaponGlow.Off();
        }

        _nextAttackTime = Time.time + _attackCooldown;
        _state = State.Approach;
    }

    // 직전에 쓴 공격만 제외하고 나머지에서 고른다.
    private int PickAttackIndex()
    {
        if (AttackHashes.Length <= 1)
        {
            return 0;
        }

        int index;
        do
        {
            index = Random.Range(0, AttackHashes.Length);
        }
        while (index == _lastAttackIndex);

        return index;
    }

    private void ResetAttackTriggers()
    {
        for (int i = 0; i < AttackHashes.Length; i++)
        {
            _animator.ResetTrigger(AttackHashes[i]);
        }
    }

    // 패링 누적이 임계치에 도달하면 ParryStack 이 알려준다.
    private void OnGroggyChanged(bool groggy)
    {
        if (_state == State.Dead)
        {
            return;
        }

        if (groggy)
        {
            CancelTelegraph();
            _state = State.Groggy;
            _motor.StopMoving();

            if (_animator != null)
            {
                // 그로기 전용 클립이 없어 강한 피격 모션으로 대체한다.
                _animator.ResetTrigger(Hit1Hash);
                _animator.ResetTrigger(Hit2Hash);
                _animator.SetTrigger(Hit2Hash);
            }

            return;
        }

        if (_state != State.Groggy)
        {
            return;
        }

        // 첫 그로기에서만 세트4로 각성한다.
        if (!_hasRaged)
        {
            EnterRage();
            return;
        }

        _state = State.Chase;
    }

    private void EnterRage()
    {
        _hasRaged = true;
        _state = State.Rage;
        _rageStarted = false;
        _rageEnterTime = Time.time;

        CancelTelegraph();
        _motor.StopMoving();
        _motor.SetSpeedMultiplier(_rageSpeedMultiplier);

        if (_materialSwapper != null)
        {
            _materialSwapper.ApplySet4();
        }

        if (_animator != null)
        {
            _animator.ResetTrigger(RageHash);
            _animator.SetTrigger(RageHash);
        }
    }

    // 피격(Hit1/Hit2) 모션이 재생 중인지. 전환 중이면 다음 상태까지 확인한다.
    private bool IsPlayingHitReaction()
    {
        if (_animator == null)
        {
            return false;
        }

        AnimatorStateInfo stateInfo = _animator.GetCurrentAnimatorStateInfo(0);
        if (stateInfo.shortNameHash == Hit1Hash || stateInfo.shortNameHash == Hit2Hash)
        {
            return true;
        }

        if (_animator.IsInTransition(0))
        {
            AnimatorStateInfo nextInfo = _animator.GetNextAnimatorStateInfo(0);
            return nextInfo.shortNameHash == Hit1Hash || nextInfo.shortNameHash == Hit2Hash;
        }

        return false;
    }

    private void UpdateTarget()
    {
        if (_player != null)
        {
            return;
        }

        _searchTimer -= Time.deltaTime;
        if (_searchTimer > 0f)
        {
            return;
        }

        _searchTimer = _targetSearchInterval;
        _player = FindPlayer();
    }

    private float DistanceToPlayer()
    {
        if (_player == null)
        {
            return float.MaxValue;
        }

        Vector3 self = transform.position;
        Vector3 target = _player.position;
        self.y = 0f;
        target.y = 0f;

        return Vector3.Distance(self, target);
    }

    // 프리팹은 씬 오브젝트를 참조할 수 없으므로 런타임에 찾는다.
    // 여러 마리일 때를 대비해 가장 가까운 플레이어를 쓴다.
    private Transform FindPlayer()
    {
        CharacterController[] controllers = FindObjectsByType<CharacterController>(FindObjectsSortMode.None);

        Transform nearest = null;
        float nearestSqrDistance = float.MaxValue;

        Vector3 self = transform.position;
        self.y = 0f;

        foreach (CharacterController controller in controllers)
        {
            if (controller.gameObject.layer != Layers.Player)
            {
                continue;
            }

            Vector3 target = controller.transform.position;
            target.y = 0f;

            float sqrDistance = (target - self).sqrMagnitude;
            if (sqrDistance < nearestSqrDistance)
            {
                nearestSqrDistance = sqrDistance;
                nearest = controller.transform;
            }
        }

        return nearest;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, _aggroRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _attackRange);
    }
}
