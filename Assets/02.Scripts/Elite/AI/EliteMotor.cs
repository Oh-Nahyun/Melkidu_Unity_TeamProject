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

    [Header("배회")]
    [Tooltip("Animator 의 Strafe 파라미터가 -1(왼쪽)~1(오른쪽) 사이를 이동하는 속도(초당).")]
    [SerializeField] private float _strafeBlendSpeed = 5f;

    [Tooltip("배회 방향으로 이 거리(m) 안에 NavMesh 경계가 있으면 막힌 것으로 본다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _strafeProbeDistance = 0.8f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int StrafeHash = Animator.StringToHash("Strafe");

    private EliteRig _rig;
    private EliteTurn _turn;
    private NavMeshAgent _agent;
    private Vector3 _destination;
    private bool _hasDestination;
    private float _baseSpeed;
    private bool _hasStrafeParameter;
    private float _strafeInput;
    private int _lastStrafeFrame = -1;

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
        _hasStrafeParameter = HasFloatParameter(_rig.Animator, StrafeHash);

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

    // center 를 중심으로 원을 그리며 옆걸음질한다. direction 은 1(오른쪽) / -1(왼쪽)이고, 반지름은 preferredDistance 로 천천히 맞춘다.
    // 매 프레임 호출해야 하며, 호출이 끊기면 다음 프레임부터 Strafe 파라미터가 0(기존 이동)으로 돌아간다.
    // 진행 방향이 NavMesh 경계로 막혀 있으면 움직이지 않고 false 를 돌려준다.
    public bool Strafe(Vector3 center, int direction, float speed, float preferredDistance)
    {
        if (!_agent.isOnNavMesh || direction == 0)
        {
            return false;
        }

        Vector3 position = transform.position;
        Vector3 fromCenter = position - center;
        fromCenter.y = 0f;

        float distance = fromCenter.magnitude;
        if (distance < 0.0001f)
        {
            return false;
        }

        Vector3 radial = fromCenter / distance;

        // 중심(플레이어)을 바라볼 때의 오른쪽이 direction = 1 이다.
        Vector3 tangent = Vector3.Cross(Vector3.up, -radial) * direction;
        float probeDistance = _strafeProbeDistance * _rig.SizeScale;
        if (NavMesh.Raycast(position, position + tangent * probeDistance, out _, _agent.areaMask))
        {
            return false;
        }

        StopMoving();

        float step = speed * Time.deltaTime;
        float nextDistance = Mathf.MoveTowards(distance, preferredDistance, step);
        float angle = step / distance * Mathf.Rad2Deg;
        Vector3 nextRadial = Quaternion.AngleAxis(-angle * direction, Vector3.up) * radial;
        Vector3 nextPosition = center + nextRadial * nextDistance;
        nextPosition.y = position.y;

        _agent.Move(nextPosition - position);

        _strafeInput = direction;
        _lastStrafeFrame = Time.frameCount;
        return true;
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

        if (!_hasStrafeParameter)
        {
            return;
        }

        // 실행 순서와 상관없이 이번 프레임이나 직전 프레임에 Strafe 를 호출했으면 배회 중으로 본다.
        bool isStrafing = Time.frameCount - _lastStrafeFrame <= 1;
        float targetStrafe = isStrafing ? _strafeInput : 0f;
        float currentStrafe = animator.GetFloat(StrafeHash);

        animator.SetFloat(StrafeHash, Mathf.MoveTowards(currentStrafe, targetStrafe, _strafeBlendSpeed * Time.deltaTime));
    }

    private static bool HasFloatParameter(Animator animator, int hash)
    {
        if (animator == null)
        {
            return false;
        }

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == hash && parameter.type == AnimatorControllerParameterType.Float)
            {
                return true;
            }
        }

        return false;
    }
}
