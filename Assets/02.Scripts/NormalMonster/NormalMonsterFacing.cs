using UnityEngine;
using UnityEngine.AI;

// 일반 몬스터가 목표(보통 플레이어)를 바라보도록 루트를 회전시킨다. 몬스터 회전은 이 컴포넌트만 담당한다.
// NavMeshAgent는 위치만 담당하도록 자동 회전을 끈다.
// Turn 클립에는 실제 회전이 없으므로, 여기서 돌리고 회전 정도만 NormalMonsterAnimation.SetTurn으로 넘긴다.
// TODO: 추적 AI를 만들면 이동 중에는 agent.desiredVelocity 방향, 공격 거리 안에서는 목표 방향을 바라보게 한다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAnimation))]
[RequireComponent(typeof(NavMeshAgent))]
public class NormalMonsterFacing : MonoBehaviour
{
    // 목표가 거의 같은 위치에 있으면 방향을 정할 수 없으므로 회전하지 않는다.
    private const float MinDirectionSqrMagnitude = 0.0001f;

    [Tooltip("바라볼 대상. 보통 플레이어. 비어 있으면 회전하지 않는다")]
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

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _animation = GetComponent<NormalMonsterAnimation>();

        // 에이전트가 이동 방향으로 몸을 돌리면 이 컴포넌트의 회전과 충돌한다.
        GetComponent<NavMeshAgent>().updateRotation = false;
    }

    private void Update()
    {
        if (_target == null || _monster.IsDead)
        {
            _animation.SetTurn(0f);
            return;
        }

        // 높이 차이는 무시하고 수평 방향만 본다.
        Vector3 toTarget = _target.position - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < MinDirectionSqrMagnitude)
        {
            _animation.SetTurn(0f);
            return;
        }

        // 1. 남은 각도(오른쪽 +, 왼쪽 -)로 Turn 애니메이션을 섞는 정도를 정한다.
        float remainingAngle = Vector3.SignedAngle(transform.forward, toTarget, Vector3.up);
        float turn = Mathf.Abs(remainingAngle) <= _deadZoneAngle
            ? 0f
            : Mathf.Clamp(remainingAngle / _fullTurnAngle, -1f, 1f);
        _animation.SetTurn(turn);

        // 2. 목표 방향으로 초당 _turnSpeed도씩 돈다. 남은 각도가 그보다 작으면 정확히 멈춘다.
        var targetRotation = Quaternion.LookRotation(toTarget);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, _turnSpeed * Time.deltaTime);
    }

    // 바라볼 대상을 바꾼다. null이면 회전을 멈춘다.
    // TODO: 스포너나 추적 AI가 플레이어 Transform을 넣는다.
    public void SetTarget(Transform target)
    {
        _target = target;
    }
}
