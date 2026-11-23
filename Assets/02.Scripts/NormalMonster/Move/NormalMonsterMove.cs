using UnityEngine;
using UnityEngine.AI;

// 일반 몬스터의 이동을 담당한다. NavMeshAgent를 감싸고, AI 상태는 이 클래스의 명령(StartChase·SetRunning·Stop)만 호출한다.
// 언제 움직이고 언제 멈출지, 걸을지 달릴지는 AI 상태가 정한다. 이 클래스는 AI 상태를 모른다.
// 추적 중에는 대상과 공격 거리 안으로 들어오면 스스로 멈춰 서고, 대상이 다시 멀어지면 이어서 쫓는다.
// 걷기와 달리기는 최고 속도만 다르다. 달리기로 바꿀 때는 바로 올리고, 걷기로 바꿀 때만 서서히 내려 애니메이션이 자연스럽게 섞이게 한다.
// 회전은 하지 않는다(NormalMonsterFacing 담당). 실제 이동 속도는 매 프레임 NormalMonsterAnimation.SetSpeed로 넘긴다.
[RequireComponent(typeof(NormalMonster))]
[RequireComponent(typeof(NormalMonsterAnimation))]
[RequireComponent(typeof(NavMeshAgent))]
public class NormalMonsterMove : MonoBehaviour
{
    [Tooltip("추적 대상이 마지막 목적지에서 이 거리(m) 넘게 움직였을 때만 경로를 다시 계산한다")]
    [SerializeField, Min(0f)]
    private float _repathDistance = 0.3f;

    [Tooltip("공격 거리에서 멈춘 뒤, 대상이 공격 거리보다 이 거리(m) 넘게 더 멀어져야 다시 쫓는다. 경계에서 멈췄다 움직였다를 반복하지 않게 한다")]
    [SerializeField, Min(0f)]
    private float _resumeMargin = 0.3f;

    [Tooltip("달리기 속도에서 걷기 속도로 줄이는 데 걸리는 시간(초). 0이면 바로 바뀐다. 빨라질 때는 항상 바로 바뀐다")]
    [SerializeField, Min(0f)]
    private float _paceChangeDuration = 1f;

    [Tooltip("넉백 거리만큼 밀려나는 데 걸리는 시간(초). 거리는 NormalMonsterStat의 넉백 거리를 쓴다")]
    [SerializeField, Min(MinKnockbackDuration)]
    private float _knockbackDuration = 0.2f;

    // 넉백 시간의 최소값(초). 0으로 나누지 않게 한다.
    private const float MinKnockbackDuration = 0.01f;

    // 밀어낼 방향 벡터가 이보다 짧으면 방향을 정할 수 없으므로 밀지 않는다.
    private const float MinDirectionSqrMagnitude = 0.0001f;

    // 제자리에 버틸 때(그로기) 쓰는 회피 우선순위. 가장 작은 값이라 다른 잡몹이 모두 이 몬스터를 비켜 가고, 이 몬스터는 비켜 주지 않는다.
    // 공격 차례를 가진 잡몹(AttackManager의 토큰 우선순위)보다도 작아야 한다.
    private const int AnchoredAvoidancePriority = 0;

    private NormalMonster _monster;
    private NormalMonsterAnimation _animation;
    private NavMeshAgent _agent;

    // 추적 중이면 true. 대상이 파괴되면 _chaseTarget만으로는 구분할 수 없어 따로 둔다.
    private bool _isChasing;
    private Transform _chaseTarget;

    // 대상과 이 거리(m) 안으로 들어오면 멈춰 선다. NormalMonsterStat의 공격 거리다.
    private float _stopDistance;

    // 추적 중이지만 정지 거리 안이라 멈춰 서 있으면 true.
    private bool _isHolding;

    // 마지막으로 경로를 계산한 목적지. _hasDestination이 true일 때만 의미가 있다.
    private Vector3 _destination;
    private bool _hasDestination;

    // 걸을 때와 달릴 때의 최고 속도(m/s). NormalMonsterStat에서 가져온다.
    private float _walkSpeed;
    private float _runSpeed;

    // true면 달리기 속도, false면 걷기 속도를 향해 에이전트의 최고 속도를 옮긴다.
    private bool _isRunning;

    // 넉백으로 밀려나는 속도(m/s)와 남은 시간(초).
    private Vector3 _knockbackVelocity;
    private float _knockbackRemaining;

    // 포위 슬롯으로 걸어가는 중이면 true. 이때는 맴돌기 속도로 걷는다.
    private bool _isSurrounding;

    // 프리팹에 설정된 회피 우선순위. 공격 차례를 얻어 우선순위를 올렸다가 되돌릴 때 쓴다.
    private int _defaultAvoidancePriority;

    // 지금 써야 할 회피 우선순위(기본값 또는 공격 차례 값). 버티는 동안 바뀌어도 기억했다가 버티기가 끝나면 이 값으로 돌아간다.
    private int _avoidancePriority;

    // 제자리에 버티는 중이면 true. 그로기 동안 다른 잡몹이 밀고 지나가도 밀리지 않게 한다.
    private bool _isAnchored;

    // 넉백으로 밀려나는 중이면 true.
    public bool IsKnockedBack => _knockbackRemaining > 0f;

    // 추적 대상에게 공격 거리만큼 다가가 멈춰 서 있으면 true. AI 상태가 공격을 시작해도 되는지 판단하는 데 쓴다.
    public bool HasReachedTarget => _isChasing && _isHolding;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _animation = GetComponent<NormalMonsterAnimation>();
        _agent = GetComponent<NavMeshAgent>();
        _defaultAvoidancePriority = _agent.avoidancePriority;
    }

    // 풀에서 다시 꺼낼 때도 호출된다. 이번에 나온 크기에 맞춘 속도·공격 거리를 반영한다.
    // NormalMonster가 실행 순서상 먼저 OnEnable에서 크기를 정하므로 여기서는 결과만 읽는다.
    // 정지 거리는 NavMeshAgent.stoppingDistance에 맡기지 않고 UpdateChase에서 직접 판단한다.
    // stoppingDistance는 그 거리에서 감속을 시작할 뿐이라 더 파고들고, 장애물 회피를 켠 에이전트는 목적지까지 그대로 갔다.
    private void OnEnable()
    {
        // 이전 생애에 죽어서 꺼 둔 에이전트를 다시 켠다. MonsterPool이 위치를 먼저 정한 뒤 켜므로 그 자리에서 시작한다.
        _agent.enabled = true;

        _walkSpeed = _monster.WalkSpeed;
        _runSpeed = _monster.MoveSpeed;
        _stopDistance = _monster.AttackRange;

        // 걷기에서 시작한다. 달려야 하면 AI 상태가 SetRunning으로 알린다.
        _isRunning = false;
        _agent.speed = _walkSpeed;

        // 이전 생애에 공격 차례를 가지거나 버티던 채 풀로 돌아갔어도 원래 우선순위로 시작한다.
        _isAnchored = false;
        _avoidancePriority = _defaultAvoidancePriority;
        ApplyAvoidancePriority();
    }

    // 추적 도중 풀로 돌아가도 다음에 꺼냈을 때 이전 추적이 남지 않게 한다.
    private void OnDisable()
    {
        Stop();
    }

    private void Update()
    {
        // 죽어서 에이전트를 끈 뒤에는 움직이지 않는다.
        if (!_agent.enabled)
            return;

        UpdateMaxSpeed();
        UpdateKnockback();

        if (_isChasing)
        {
            UpdateChase();
        }

        // 멈춘 뒤에도 계속 넘겨야 Speed가 0까지 부드럽게 내려간다.
        _animation.SetSpeed(GetSpeed01());
    }

    // 대상 추적을 시작한다. 추적 중에 다시 호출하면 대상만 바꾼다. 대상이 없으면 멈춘다.
    // 목적지는 Update에서 대상 위치를 따라가며 갱신하고, 정지 거리(공격 거리) 안에 들어오면 멈춰 선다.
    public void StartChase(Transform target)
    {
        if (target == null)
        {
            Stop();
            return;
        }

        _isChasing = true;
        _chaseTarget = target;
        _isHolding = false;
        _hasDestination = false;

        if (!_agent.isOnNavMesh)
        {
            Debug.LogWarning($"{nameof(NormalMonsterMove)}: NavMesh 위에 있지 않아 추적할 수 없습니다. position={transform.position}", this);
        }
    }

    // 달릴지(true) 걸을지(false) 정한다. 속도는 바로 바뀌지 않고 _paceChangeDuration에 걸쳐 서서히 바뀐다.
    // 같은 값으로 매 프레임 불러도 된다.
    public void SetRunning(bool isRunning)
    {
        _isRunning = isRunning;
    }

    // 포위 슬롯으로 걷기 시작한다. 추적 중이었으면 추적을 멈춘다. 속도는 NormalMonsterStat의 맴돌기 속도다.
    // 갈 곳은 Surround 상태가 SetSurroundDestination으로 계속 넣어 준다.
    // 경로(SetDestination)로 움직이므로 NavMeshAgent의 회피가 동작해 다른 몬스터와 겹치지 않는다.
    public void StartSurround()
    {
        Stop();
        _isSurrounding = true;
    }

    // 포위 슬롯 위치를 넣는다. 매 프레임 불러도 되고, 마지막 목적지에서 _repathDistance 넘게 바뀌었을 때만 경로를 다시 계산한다.
    // 슬롯이 천천히 돌기 때문에 이 위치를 따라가는 것만으로 타깃 주위를 맴돈다.
    public void SetSurroundDestination(Vector3 destination)
    {
        if (!_isSurrounding || !IsAgentReady())
            return;

        if (_hasDestination && (destination - _destination).sqrMagnitude <= _repathDistance * _repathDistance)
            return;

        if (_agent.SetDestination(destination))
        {
            _destination = destination;
            _hasDestination = true;
        }
    }

    // 회피 우선순위를 바꾼다. 값이 작을수록 다른 에이전트가 이 에이전트를 피한다.
    // 공격 차례를 얻은 몬스터가 무리를 뚫고 들어가도록 AttackManager가 낮춘다. 버티는 중이면 버티기가 끝난 뒤에 적용된다.
    public void SetAvoidancePriority(int priority)
    {
        _avoidancePriority = priority;
        ApplyAvoidancePriority();
    }

    // 회피 우선순위를 프리팹 값으로 되돌린다. 공격 차례를 반납할 때 호출된다. 버티는 중이면 버티기가 끝난 뒤에 적용된다.
    public void RestoreAvoidancePriority()
    {
        _avoidancePriority = _defaultAvoidancePriority;
        ApplyAvoidancePriority();
    }

    // 제자리에 버티기 시작하거나(true) 끝낸다(false). Groggy 상태가 들어가고 나갈 때 호출한다.
    // 버티는 동안은 그 자리에 멈춰 서고, 회피 우선순위를 가장 높게 고정해 다른 잡몹이 밀고 가지 못하고 비켜 가게 한다.
    public void SetAnchored(bool isAnchored)
    {
        _isAnchored = isAnchored;
        if (isAnchored)
        {
            Stop();
        }

        ApplyAvoidancePriority();
    }

    private void ApplyAvoidancePriority()
    {
        _agent.avoidancePriority = _isAnchored ? AnchoredAvoidancePriority : _avoidancePriority;
    }

    // 죽었을 때 Dead 상태가 호출한다. 그 자리에 멈춘 뒤 NavMeshAgent를 꺼서, 다른 잡몹이 시체를 피하지 않고 지나가게 한다.
    // 꺼진 에이전트는 다른 에이전트의 회피 대상이 아니다. 풀에서 다시 꺼내면 OnEnable에서 다시 켠다.
    public void DisableForDeath()
    {
        Stop();
        _agent.enabled = false;
    }

    // 추적·맴돌기·넉백을 끝내고 그 자리에서 멈춘다. 움직이는 중이 아니어도 호출할 수 있다.
    public void Stop()
    {
        _isChasing = false;
        _chaseTarget = null;
        _isHolding = false;
        _isSurrounding = false;
        _knockbackRemaining = 0f;

        HaltAgent();
    }

    // direction 쪽(수평)으로 distance(m)만큼 _knockbackDuration에 걸쳐 밀려난다. 추적 중이었으면 추적을 멈춘다.
    // NavMesh 위에서만 움직이므로 벽이나 NavMesh 끝에서는 더 밀리지 않는다.
    public void StartKnockback(Vector3 direction, float distance)
    {
        Stop();

        direction.y = 0f;
        if (distance <= 0f || direction.sqrMagnitude < MinDirectionSqrMagnitude)
            return;

        _knockbackVelocity = direction.normalized * (distance / _knockbackDuration);
        _knockbackRemaining = _knockbackDuration;
    }

    // 에이전트의 최고 속도를 목표 속도로 맞춘다.
    // 빨라질 때는 바로 올린다. 탐지 거리 안이면 스폰 직후나 맴돌기에서 추적으로 바뀐 직후에도 바로 달리기 모션이 나오게 하기 위해서다.
    // 느려질 때만 _paceChangeDuration에 걸쳐 조금씩 내려서 달리기에서 걷기로 끊기지 않고 섞이게 한다.
    private void UpdateMaxSpeed()
    {
        float targetSpeed = GetTargetMaxSpeed();
        if (_paceChangeDuration <= 0f || targetSpeed >= _agent.speed)
        {
            _agent.speed = targetSpeed;
            return;
        }

        // 걷기 속도와 달리기 속도의 차이를 _paceChangeDuration초에 걸쳐 옮기는 빠르기(m/s²).
        float changeRate = (_runSpeed - _walkSpeed) / _paceChangeDuration;
        _agent.speed = Mathf.MoveTowards(_agent.speed, targetSpeed, changeRate * Time.deltaTime);
    }

    // 지금 향해야 할 최고 속도(m/s). 포위 슬롯으로 갈 때는 Walk2 보폭에 맞춘 맴돌기 속도다.
    private float GetTargetMaxSpeed()
    {
        if (_isSurrounding)
            return _monster.Stat.SurroundMoveSpeed;

        return _isRunning ? _runSpeed : _walkSpeed;
    }

    // 넉백 중이면 이번 프레임에 밀려날 만큼 에이전트를 옮긴다. 경로를 쓰지 않고 위치만 옮긴다.
    private void UpdateKnockback()
    {
        if (_knockbackRemaining <= 0f)
            return;

        float deltaTime = Mathf.Min(Time.deltaTime, _knockbackRemaining);
        _knockbackRemaining -= deltaTime;

        if (IsAgentReady())
        {
            _agent.Move(_knockbackVelocity * deltaTime);
        }
    }

    // 추적 중 매 프레임 호출한다. 정지 거리 안이면 멈춰 서고, 밖이면 대상을 향해 경로를 갱신한다.
    private void UpdateChase()
    {
        // 추적 도중 대상이 파괴되면 스스로 멈춘다.
        if (_chaseTarget == null)
        {
            Stop();
            return;
        }

        if (!IsAgentReady())
            return;

        Vector3 targetPosition = _chaseTarget.position;

        // 1. 정지 거리 안이면 멈춰 선다. 이미 멈춰 있으면 _resumeMargin만큼 더 멀어질 때까지 그대로 서 있는다.
        float holdDistance = _isHolding ? _stopDistance + _resumeMargin : _stopDistance;
        if (GetHorizontalSqrDistance(targetPosition) <= holdDistance * holdDistance)
        {
            if (!_isHolding)
            {
                _isHolding = true;
                HaltAgent();
            }

            return;
        }

        _isHolding = false;

        // 2. 대상이 _repathDistance 넘게 움직였을 때만 경로를 다시 계산한다.
        if (_hasDestination && (targetPosition - _destination).sqrMagnitude <= _repathDistance * _repathDistance)
            return;

        if (_agent.SetDestination(targetPosition))
        {
            _destination = targetPosition;
            _hasDestination = true;
        }
    }

    // 경로를 지우고 그 자리에 세운다. 추적 여부(_isChasing)는 바꾸지 않는다.
    private void HaltAgent()
    {
        _hasDestination = false;

        // 비활성화되는 중이거나 NavMesh 밖이면 에이전트에 명령할 수 없다.
        if (!IsAgentReady())
            return;

        // 경로만 지우면 감속하는 동안 미끄러지므로 속도도 바로 0으로 만든다.
        _agent.ResetPath();
        _agent.velocity = Vector3.zero;
    }

    // 에이전트가 켜져 있고 NavMesh 위에 있어야 경로 명령을 받을 수 있다.
    private bool IsAgentReady()
    {
        return _agent.isActiveAndEnabled && _agent.isOnNavMesh;
    }

    // 높이 차이를 뺀 대상까지의 거리 제곱. 공격 거리 판정과 같은 기준(수평 거리)으로 잰다.
    private float GetHorizontalSqrDistance(Vector3 targetPosition)
    {
        Vector3 toTarget = targetPosition - transform.position;
        toTarget.y = 0f;
        return toTarget.sqrMagnitude;
    }

    // 실제 이동 속도를 0~1로 바꾼다. 달리기 속도일 때 1(Run)이다.
    // 걷기 속도가 달리기 속도의 절반이면 걸을 때 0.5(Walk)가 된다.
    private float GetSpeed01()
    {
        if (_runSpeed <= 0f)
            return 0f;

        return _agent.velocity.magnitude / _runSpeed;
    }
}
