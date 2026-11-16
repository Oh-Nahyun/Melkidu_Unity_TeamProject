using UnityEngine;
using UnityEngine.AI;

// 일반 몬스터의 루트를 회전시킨다. 몬스터 회전은 이 컴포넌트만 담당한다.
// 이동 중에는 이동 방향(agent.desiredVelocity)을, 멈춰 있을 때는 목표(보통 플레이어)를 바라본다.
// 그래서 장애물을 돌아갈 때는 가는 쪽을 보고, 공격 거리에서 멈춰 서면 목표를 본다.
// NavMeshAgent는 위치만 담당하도록 자동 회전을 끈다.
// Turn 클립에는 실제 회전이 없으므로, 여기서 돌리고 회전 정도만 NormalMonsterAnimation.SetTurn으로 넘긴다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAnimation))]
[RequireComponent(typeof(NavMeshAgent))]
public class NormalMonsterFacing : MonoBehaviour
{
    // 방향 벡터가 이보다 짧으면(목표가 거의 같은 위치) 방향을 정할 수 없으므로 회전하지 않는다.
    private const float MinDirectionSqrMagnitude = 0.0001f;

    // 에이전트가 가려는 속도가 이 값(m/s)의 제곱 이상이면 이동 중으로 본다.
    private const float MinMoveSqrSpeed = 0.01f;

    [Tooltip("멈춰 있을 때 바라볼 대상. 보통 플레이어. 비어 있으면 이동 중에만 회전한다")]
    [SerializeField]
    private Transform _target;

    [Tooltip("초당 회전 각도(도)")]
    [SerializeField, Min(0f)]
    private float _turnSpeed = 120f;

    [Tooltip("남은 각도가 이 값 이상이면 Turn 애니메이션을 최대(±1)로 섞는다")]
    [SerializeField, Min(1f)]
    private float _fullTurnAngle = 45f;

    [Tooltip("남은 각도가 이 값 이하면 Turn 애니메이션을 섞지 않는다. 정면 근처에서 발이 떨리는 것을 막는다")]
    [SerializeField, Min(0f)]
    private float _deadZoneAngle = 5f;

    private NormalMonster _monster;
    private NormalMonsterAnimation _animation;
    private NavMeshAgent _agent;

    // true면 이동 중에도 목표를 바라본다. SetFaceTargetWhileMoving으로 바꾼다.
    private bool _faceTargetWhileMoving;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _animation = GetComponent<NormalMonsterAnimation>();
        _agent = GetComponent<NavMeshAgent>();

        // 에이전트가 이동 방향으로 몸을 돌리면 이 컴포넌트의 회전과 충돌한다.
        _agent.updateRotation = false;
    }

    // 풀에서 다시 꺼냈을 때 이전 설정이 남지 않게 한다.
    private void OnEnable()
    {
        _faceTargetWhileMoving = false;
    }

    private void Update()
    {
        if (_monster.IsDead || !TryGetLookDirection(out Vector3 lookDirection))
        {
            _animation.SetTurn(0f);
            return;
        }

        // 1. 남은 각도(오른쪽 +, 왼쪽 -)로 Turn 애니메이션을 섞는 정도를 정한다.
        float remainingAngle = Vector3.SignedAngle(transform.forward, lookDirection, Vector3.up);
        float turn = Mathf.Abs(remainingAngle) <= _deadZoneAngle
            ? 0f
            : Mathf.Clamp(remainingAngle / _fullTurnAngle, -1f, 1f);
        _animation.SetTurn(turn);

        // 2. 바라볼 방향으로 초당 _turnSpeed도씩 돈다. 남은 각도가 그보다 작으면 정확히 멈춘다.
        var targetRotation = Quaternion.LookRotation(lookDirection);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, _turnSpeed * Time.deltaTime);
    }

    // 멈춰 있을 때 바라볼 대상을 바꾼다. null이면 이동 중에만 회전한다.
    // Chase 상태가 추적을 시작할 때 타깃을 넣는다.
    public void SetTarget(Transform target)
    {
        _target = target;
    }

    // true면 이동 중에도 이동 방향 대신 목표를 바라본다. 포위 슬롯으로 옆걸음질할 때 Surround 상태가 켠다.
    // 목표가 없으면 평소처럼 이동 방향을 본다.
    public void SetFaceTargetWhileMoving(bool faceTarget)
    {
        _faceTargetWhileMoving = faceTarget;
    }

    // 바라볼 수평 방향을 구한다. 이동 중이면 이동 방향, 멈춰 있으면 목표 방향이다.
    // 바라볼 방향이 없으면(이동하지 않고 목표도 없거나 같은 위치) false를 돌려준다.
    private bool TryGetLookDirection(out Vector3 lookDirection)
    {
        // 1. 이동 중이면 에이전트가 가려는 방향을 본다. 높이 차이는 무시하고 수평 방향만 본다.
        //    목표를 계속 바라보도록 설정했으면 건너뛴다.
        if (_agent.isOnNavMesh && !(_faceTargetWhileMoving && _target != null))
        {
            lookDirection = _agent.desiredVelocity;
            lookDirection.y = 0f;
            if (lookDirection.sqrMagnitude >= MinMoveSqrSpeed)
                return true;
        }

        // 2. 멈춰 있으면 목표를 본다.
        if (_target == null)
        {
            lookDirection = Vector3.zero;
            return false;
        }

        lookDirection = _target.position - transform.position;
        lookDirection.y = 0f;
        return lookDirection.sqrMagnitude >= MinDirectionSqrMagnitude;
    }
}
