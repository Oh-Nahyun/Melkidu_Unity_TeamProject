using UnityEngine;

// 엘리트 몬스터 상태 머신.
// 흐름: Idle → Chase → (사거리 진입) Approach(정지 + 회전) → Attack → 쿨다운 → 반복
// 공격은 제자리에서 재생되고, 애니메이터가 Locomotion 으로 돌아오면 종료로 판정한다.
[RequireComponent(typeof(EliteMotor))]
public class EliteMonsterAI : MonoBehaviour
{
    private enum State
    {
        Idle,
        Chase,
        Approach,
        Attack,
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

    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");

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
    private Transform _player;

    private State _state = State.Idle;
    private int _lastAttackIndex = -1;
    private float _nextAttackTime;
    private float _attackEnterTime;
    private float _searchTimer;

    private bool _attackEntered;

    public bool IsAttacking => _state == State.Attack;
    public bool IsChasing => _state == State.Chase;

    private void Awake()
    {
        _motor = GetComponent<EliteMotor>();
        _animator = GetComponent<Animator>();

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

    private void Update()
    {
        UpdateTarget();

        if (_player == null)
        {
            _state = State.Idle;
            _motor.StopMoving();
            return;
        }

        switch (_state)
        {
            case State.Idle:
                {
                    TickIdle();
                    break;
                }

            case State.Chase:
                {
                    TickChase();
                    break;
                }

            case State.Approach:
                {
                    TickApproach();
                    break;
                }

            case State.Attack:
                {
                    TickAttack();
                    break;
                }
        }
    }

    private void TickIdle()
    {
        _motor.StopMoving();

        if (DistanceToPlayer() <= _aggroRange)
            _state = State.Chase;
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
            _motor.FaceDirection(desiredVelocity);
        else
            _motor.FacePosition(_player.position);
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

        StartAttack();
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

    private void StartAttack()
    {
        int attackIndex = PickAttackIndex();
        _lastAttackIndex = attackIndex;

        // AnyState 트리거가 남아 있으면 엉뚱한 공격이 나가므로 항상 초기화한다.
        ResetAttackTriggers();
        _animator.SetTrigger(AttackHashes[attackIndex]);

        _attackEnterTime = Time.time;
        _attackEntered = false;
        _state = State.Attack;
    }

    private void EndAttack()
    {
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
