using UnityEngine;
using UnityEngine.AI;

// 일반 몬스터의 이동을 담당한다. NavMeshAgent를 감싸고, AI 상태는 이 클래스의 명령(StartChase·SetRunning·Stop)만 호출한다.
// 언제 움직이고 언제 멈출지, 걸을지 달릴지는 AI 상태가 정한다. 이 클래스는 AI 상태를 모른다.
// 추적 중에는 대상과 공격 거리 안으로 들어오면 스스로 멈춰 서고, 대상이 다시 멀어지면 이어서 쫓는다.
// 걷기와 달리기는 최고 속도만 다르다. 바꿀 때는 최고 속도를 서서히 옮겨서 걷기·달리기 애니메이션이 자연스럽게 섞이게 한다.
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

    [Tooltip("걷기 속도와 달리기 속도 사이를 오가는 데 걸리는 시간(초). 0이면 바로 바뀐다")]
    [SerializeField, Min(0f)]
    private float _paceChangeDuration = 1f;

    [Tooltip("넉백 거리만큼 밀려나는 데 걸리는 시간(초). 거리는 NormalMonsterStat의 넉백 거리를 쓴다")]
    [SerializeField, Min(MinKnockbackDuration)]
    private float _knockbackDuration = 0.2f;

    [Tooltip("맴돌 때 도는 방향(시계/반시계)을 바꾸는 간격의 최소·최대(초). 그 사이에서 무작위로 정한다")]
    [SerializeField, Min(0f)]
    private float _surroundTurnIntervalMin = 2f;

    [SerializeField, Min(0f)]
    private float _surroundTurnIntervalMax = 4f;

    [Tooltip("맴돌기 반경이 목표 반경에서 이 거리(m)만큼 벗어나면 안쪽·바깥쪽으로 최대 세기로 붙는다")]
    [SerializeField, Min(MinRadiusCorrectionDistance)]
    private float _surroundRadiusCorrectionDistance = 1f;

    // 넉백 시간의 최소값(초). 0으로 나누지 않게 한다.
    private const float MinKnockbackDuration = 0.01f;

    // 반경 보정 거리의 최소값(m). 0으로 나누지 않게 한다.
    private const float MinRadiusCorrectionDistance = 0.01f;

    // 맴돌다가 이번 프레임에 가려던 거리의 이 비율보다 덜 움직였으면 벽이나 NavMesh 끝에 막힌 것으로 본다.
    private const float SurroundBlockedMoveRatio = 0.5f;

    // 막혀서 방향을 바꾼 뒤, 이 시간(초) 동안은 다시 막혀도 방향을 바꾸지 않는다. 구석에서 방향이 매 프레임 뒤집히지 않게 한다.
    private const float SurroundBlockedTurnCooldown = 0.5f;

    // 시계 방향(위에서 볼 때)과 반시계 방향을 나타내는 부호.
    private const float ClockwiseSign = -1f;
    private const float CounterClockwiseSign = 1f;

    // 처음 도는 방향을 반반 확률로 고른다.
    private const float HalfChance = 0.5f;

    // 밀어낼 방향 벡터가 이보다 짧으면 방향을 정할 수 없으므로 밀지 않는다.
    private const float MinDirectionSqrMagnitude = 0.0001f;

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

    // 맴도는 중이면 true. 대상이 파괴되면 _surroundTarget만으로는 구분할 수 없어 따로 둔다.
    private bool _isSurrounding;
    private Transform _surroundTarget;

    // 이번 맴돌기에서 유지하려는 반경(m). 최소·최대 맴돌기 거리 사이에서 시작할 때 정한다.
    private float _surroundRadius;

    // 도는 방향. CounterClockwiseSign 또는 ClockwiseSign.
    private float _surroundDirection;

    // 다음에 도는 방향을 바꿀 시각과, 막혀서 방향을 바꿀 수 있게 되는 시각.
    private float _nextSurroundTurnTime;
    private float _surroundBlockedTurnReadyTime;

    // 넉백으로 밀려나는 중이면 true.
    public bool IsKnockedBack => _knockbackRemaining > 0f;

    // 추적 대상에게 공격 거리만큼 다가가 멈춰 서 있으면 true. AI 상태가 공격을 시작해도 되는지 판단하는 데 쓴다.
    public bool HasReachedTarget => _isChasing && _isHolding;

    private void Awake()
    {
        _monster = GetComponent<NormalMonster>();
        _animation = GetComponent<NormalMonsterAnimation>();
        _agent = GetComponent<NavMeshAgent>();
    }

    // 풀에서 다시 꺼낼 때도 호출된다. 기획 수치(NormalMonsterStat)를 반영한다.
    // 정지 거리는 NavMeshAgent.stoppingDistance에 맡기지 않고 UpdateChase에서 직접 판단한다.
    // stoppingDistance는 그 거리에서 감속을 시작할 뿐이라 더 파고들고, 장애물 회피를 켠 에이전트는 목적지까지 그대로 갔다.
    private void OnEnable()
    {
        NormalMonsterStat stat = _monster.Stat;
        _walkSpeed = stat.WalkSpeed;
        _runSpeed = stat.MoveSpeed;
        _stopDistance = stat.AttackRange;

        // 걷기에서 시작한다. 달려야 하면 AI 상태가 SetRunning으로 알린다.
        _isRunning = false;
        _agent.speed = _walkSpeed;
    }

    // 추적 도중 풀로 돌아가도 다음에 꺼냈을 때 이전 추적이 남지 않게 한다.
    private void OnDisable()
    {
        Stop();
    }

    private void Update()
    {
        UpdateMaxSpeed();
        UpdateKnockback();

        if (_isChasing)
        {
            UpdateChase();
        }
        else if (_isSurrounding)
        {
            UpdateSurround();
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

    // 대상 주위를 둥글게 돈다. 추적 중이었으면 추적을 멈춘다. 대상이 없으면 멈춘다.
    // 반경은 NormalMonsterStat의 최소·최대 맴돌기 거리 사이에서 무작위로 정하고, 그 반경을 유지하며 옆으로 돈다.
    // 경로를 쓰지 않고 에이전트를 직접 옮긴다. 그래서 desiredVelocity가 0이라 NormalMonsterFacing은 계속 대상을 바라본다.
    // 벽이나 NavMesh 끝에 막히면 반대 방향으로 돈다. 다른 몬스터와 겹치지 않게 피하는 처리는 아직 없다.
    public void StartSurround(Transform target)
    {
        Stop();
        if (target == null)
            return;

        NormalMonsterStat stat = _monster.Stat;
        _isSurrounding = true;
        _surroundTarget = target;
        _surroundRadius = Random.Range(stat.SurroundMinDistance, stat.SurroundMaxDistance);
        _surroundDirection = Random.value < HalfChance ? ClockwiseSign : CounterClockwiseSign;
        _surroundBlockedTurnReadyTime = Time.time;
        ScheduleSurroundTurn();
    }

    // 추적·맴돌기·넉백을 끝내고 그 자리에서 멈춘다. 움직이는 중이 아니어도 호출할 수 있다.
    public void Stop()
    {
        _isChasing = false;
        _chaseTarget = null;
        _isHolding = false;
        _isSurrounding = false;
        _surroundTarget = null;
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

    // 에이전트의 최고 속도를 걷기 또는 달리기 속도 쪽으로 조금씩 옮긴다.
    // 실제 속도가 따라 바뀌고, 그 속도를 애니메이션에 넘기므로 걷기와 달리기가 끊기지 않고 섞인다.
    private void UpdateMaxSpeed()
    {
        float targetSpeed = _isRunning ? _runSpeed : _walkSpeed;
        if (_paceChangeDuration <= 0f)
        {
            _agent.speed = targetSpeed;
            return;
        }

        // 걷기 속도와 달리기 속도의 차이를 _paceChangeDuration초에 걸쳐 옮기는 빠르기(m/s²).
        float changeRate = (_runSpeed - _walkSpeed) / _paceChangeDuration;
        _agent.speed = Mathf.MoveTowards(_agent.speed, targetSpeed, changeRate * Time.deltaTime);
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

    // 맴도는 중 매 프레임 호출한다. 대상 둘레의 접선 방향으로 가면서 목표 반경 쪽으로 조금씩 붙는다.
    private void UpdateSurround()
    {
        // 맴도는 도중 대상이 파괴되면 스스로 멈춘다.
        if (_surroundTarget == null)
        {
            Stop();
            return;
        }

        if (!IsAgentReady())
            return;

        // 1. 대상에서 몬스터로 향하는 수평 방향과 현재 반경을 구한다. 대상과 같은 위치면 몬스터 뒤쪽을 바깥으로 본다.
        Vector3 fromTarget = transform.position - _surroundTarget.position;
        fromTarget.y = 0f;
        float radius = fromTarget.magnitude;
        Vector3 outward = radius * radius < MinDirectionSqrMagnitude ? -transform.forward : fromTarget / radius;

        // 2. 정해진 시간마다 도는 방향을 바꾼다. 한 방향으로만 계속 돌면 기계적으로 보이기 때문이다.
        if (Time.time >= _nextSurroundTurnTime)
        {
            ReverseSurroundDirection();
        }

        // 3. 접선 방향과 반경 보정 방향을 합친다. 최소·최대 거리 밖이면 최대 세기로 안쪽·바깥쪽으로 붙는다.
        NormalMonsterStat stat = _monster.Stat;
        float radialWeight;
        if (radius < stat.SurroundMinDistance)
        {
            radialWeight = 1f;
        }
        else if (radius > stat.SurroundMaxDistance)
        {
            radialWeight = -1f;
        }
        else
        {
            radialWeight = Mathf.Clamp((_surroundRadius - radius) / _surroundRadiusCorrectionDistance, -1f, 1f);
        }

        Vector3 tangent = Vector3.Cross(Vector3.up, outward) * _surroundDirection;
        Vector3 moveDirection = (tangent + outward * radialWeight).normalized;
        Vector3 delta = moveDirection * (stat.SurroundMoveSpeed * Time.deltaTime);

        // 4. 에이전트를 옮긴다. NavMesh 밖으로는 나가지 않으므로 벽이나 끝에서는 덜 움직인다.
        Vector3 before = transform.position;
        _agent.Move(delta);

        // 5. 가려던 거리보다 많이 덜 움직였으면 막힌 것으로 보고 반대로 돈다.
        Vector3 moved = transform.position - before;
        moved.y = 0f;
        float blockedSqrDistance = delta.sqrMagnitude * SurroundBlockedMoveRatio * SurroundBlockedMoveRatio;
        if (moved.sqrMagnitude < blockedSqrDistance && Time.time >= _surroundBlockedTurnReadyTime)
        {
            ReverseSurroundDirection();
            _surroundBlockedTurnReadyTime = Time.time + SurroundBlockedTurnCooldown;
        }
    }

    // 도는 방향을 뒤집고, 다음에 방향을 바꿀 시각을 다시 정한다.
    private void ReverseSurroundDirection()
    {
        _surroundDirection = -_surroundDirection;
        ScheduleSurroundTurn();
    }

    private void ScheduleSurroundTurn()
    {
        _nextSurroundTurnTime = Time.time + Random.Range(_surroundTurnIntervalMin, _surroundTurnIntervalMax);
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
