using UnityEngine;
using UnityEngine.AI;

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

    public bool IsAtDestination => !_agent.pathPending && _agent.hasPath && _agent.remainingDistance <= _agent.stoppingDistance + 0.1f;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _turn = GetComponent<EliteTurn>();
        _agent = _rig.Agent;
        _baseSpeed = _agent.speed;

        _agent.updateRotation = false;

        EnsureOnNavMesh();
    }

    private void Start()
    {
        EnsureOnNavMesh();
    }

    private void Update()
    {
        UpdateAnimatorSpeed();
    }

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

    public void SetSpeedMultiplier(float multiplier)
    {
        _agent.speed = _baseSpeed * Mathf.Max(0.1f, multiplier);
    }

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

    public void FacePosition(Vector3 worldPosition)
    {
        if (_turn != null && _turn.TryTurn(worldPosition))
        {
            return;
        }

        FaceDirection(worldPosition - transform.position);
    }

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
