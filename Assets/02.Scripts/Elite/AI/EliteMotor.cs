using UnityEngine;
using UnityEngine.AI;

// 엘리트 몬스터의 이동 계층.
// NavMeshAgent 를 감싸고, AI 는 이 클래스의 명령만 호출한다.
// (나중에 NavMesh 를 포기해도 이 파일만 교체하면 된다)
[RequireComponent(typeof(EliteRig))]
public class EliteMotor : MonoBehaviour
{
    [Header("이동")]
    [Tooltip("목적지가 이 거리 이상 움직였을 때만 경로를 다시 계산한다.")]
    [SerializeField] private float _repathThreshold = 0.3f;

    [Tooltip("Animator 의 Speed 파라미터가 0~2 사이를 이동하는 속도(초당).")]
    [SerializeField] private float _speedBlendSpeed = 6f;

    [Tooltip("스폰 시 NavMesh 를 찾는 반경.")]
    [SerializeField] private float _navMeshSampleRadius = 3f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");

    private EliteRig _rig;
    private EliteTurn _turn;
    private NavMeshAgent _agent;
    private Vector3 _destination;
    private bool _hasDestination;
    private float _baseSpeed;

    public NavMeshAgent Agent => _agent;
    public Vector3 DesiredVelocity => _agent.desiredVelocity;
    public bool IsOnNavMesh => _agent.isOnNavMesh;

    // 경로가 끝까지 계산됐고 정지 거리 안에 들어왔는지.
    public bool IsAtDestination => !_agent.pathPending && _agent.hasPath && _agent.remainingDistance <= _agent.stoppingDistance + 0.1f;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _turn = GetComponent<EliteTurn>();
        _agent = _rig.Agent;
        _baseSpeed = _agent.speed;

        // 회전은 직접 제어한다 (제자리 공격 전에 플레이어를 정확히 바라봐야 함).
        _agent.updateRotation = false;

        EnsureOnNavMesh();
    }

    private void Start()
    {
        // NavMeshSurface 가 런타임에 데이터를 등록하는 경우가 있어 Start 에서 한 번 더 확인한다.
        EnsureOnNavMesh();
    }

    private void Update()
    {
        UpdateAnimatorSpeed();
    }

    // NavMesh 밖에 스폰되면 agent 가 영구 정지하므로, 시작할 때 한 번 안착시킨다.
    public bool EnsureOnNavMesh()
    {
        if (_agent.isOnNavMesh)
        {
            return true;
        }

        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, _navMeshSampleRadius, NavMesh.AllAreas))
        {
            Debug.LogWarning($"[EliteMotor] NavMesh 를 찾지 못했습니다. position={transform.position}", this);
            return false;
        }

        if (!_agent.Warp(hit.position))
        {
            Debug.LogWarning("[EliteMotor] NavMesh 위로 이동(Warp)에 실패했습니다.", this);
            return false;
        }

        return true;
    }

    // 추격. 목적지가 크게 바뀌지 않으면 경로를 유지한다.
    public bool Chase(Vector3 worldPosition)
    {
        if (!_agent.isOnNavMesh)
        {
            return false;
        }

        if (_agent.isStopped)
        {
            _agent.isStopped = false;
        }

        float threshold = _repathThreshold * _repathThreshold;
        if (!_hasDestination || (_destination - worldPosition).sqrMagnitude > threshold)
        {
            if (!_agent.SetDestination(worldPosition))
            {
                return false;
            }
            _destination = worldPosition;
            _hasDestination = true;
        }

        return true;
    }

    // 제자리 정지. 공격/피격/그로기 진입 시 호출한다.
    public void StopMoving()
    {
        _hasDestination = false;

        if (!_agent.isOnNavMesh)
        {
            return;
        }

        if (!_agent.isStopped)
        {
            _agent.isStopped = true;
        }

        if (_agent.hasPath)
        {
            _agent.ResetPath();
        }
    }

    // 이동 속도 배율을 적용한다 (격노 등). 1 = 원래 속도.
    public void SetSpeedMultiplier(float multiplier)
    {
        _agent.speed = _baseSpeed * Mathf.Max(0.1f, multiplier);
    }

    // 지정한 방향(수평)을 바라보게 회전한다.
    public void FaceDirection(Vector3 worldDirection)
    {
        if (_turn != null && _turn.IsTurning)
        {
            return;
        }

        worldDirection.y = 0f;
        if (worldDirection.sqrMagnitude < 0.0001f)
        {
            return;
        }

        var targetRotation = Quaternion.LookRotation(worldDirection.normalized, Vector3.up);

        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, _agent.angularSpeed * Time.deltaTime);
    }

    // 지정한 위치를 바라보게 회전한다. 큰 각도는 EliteTurn 을 통해 턴 애니메이션을 재생한다.
    public void FacePosition(Vector3 worldPosition)
    {
        if (_turn != null && _turn.TryTurn(worldPosition))
        {
            return;
        }

        FaceDirection(worldPosition - transform.position);
    }

    // 즉시 지정한 위치를 바라본다. 공격 예고가 뜨는 순간 방향을 확정할 때 쓴다.
    public void SnapFacePosition(Vector3 worldPosition)
    {
        if (_turn != null)
        {
            _turn.CancelTurn();
        }

        Vector3 direction = worldPosition - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    // 정면(수평) 기준으로 해당 위치가 angleDeg 안에 있는지.
    public bool IsFacing(Vector3 worldPosition, float angleDeg)
    {
        Vector3 toTarget = worldPosition - transform.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude < 0.0001f)
        {
            return true;
        }

        return Vector3.Angle(transform.forward, toTarget) <= angleDeg;
    }

    // 실제 이동 속도를 0~2(Idle/Walk/Run)로 정규화해서 Animator 에 넘긴다.
    private void UpdateAnimatorSpeed()
    {
        Animator animator = _rig.Animator;

        if (animator == null)
        {
            return;
        }

        float targetSpeed = 0f;
        if (_agent.isOnNavMesh)
        {
            targetSpeed = Mathf.Clamp01(_agent.velocity.magnitude / Mathf.Max(0.01f, _agent.speed)) * 2f;
        }

        float currentSpeed = animator.GetFloat(SpeedHash);
        float nextSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, _speedBlendSpeed * Time.deltaTime);

        animator.SetFloat(SpeedHash, nextSpeed);
    }
}
