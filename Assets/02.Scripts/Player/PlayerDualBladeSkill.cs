using System;
using System.Collections.Generic;
using UnityEngine;

// 쌍검 스킬: 분신 자리로 연속 돌진하며 적을 가로질러 베고 제자리로 돌아온 뒤, 벤 적 모두를 한꺼번에 절단한다.
// 쌍검 모드에 들어갈 때마다 한 번만 쓸 수 있다.
// 이동은 클립(Skill_02)의 루트모션 대신, 시작할 때 정한 경로를 클립의 돌진 구간 시간에 맞춰 따라간다
[RequireComponent(typeof(PlayerAnimation))]
[RequireComponent(typeof(PlayerCombat))]
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerTargeting))]
[RequireComponent(typeof(CharacterController))]
public class PlayerDualBladeSkill : MonoBehaviour
{
    [Header("대상 탐색")]
    [SerializeField] private float _searchRadius = 12f;
    [SerializeField] private int _maxNormalTargets = 5;
    [SerializeField] private float _cloneRadius = 4.5f;             // 대상 중심에서 분신 자리까지 거리
    [SerializeField] private float _eliteClonePadding = 2.5f;       // 엘리트·보스 몸 바깥으로 분신을 두는 거리

    // 주변에 적이 없을 때 쓰는 클립 원래 경로 (시작 위치·방향 기준, 미터)
    [SerializeField]
    private Vector3[] _defaultClonePositions =
    {
        new Vector3(-0.2f, 0f, 4.8f),
        new Vector3(4.5f, 0f, 7.8f),
        new Vector3(-5.2f, 0f, 11.9f),
        new Vector3(-0.1f, 0f, 13.4f)
    };

    // 클립 Skill_02(1.83초) 안에서 돌진 4번과 복귀가 일어나는 구간 (정규화 시간 x~y)
    [Header("클립 타이밍")]
    [SerializeField]
    private Vector2[] _dashWindows =
    {
        new Vector2(0f, 0.045f),
        new Vector2(0.091f, 0.136f),
        new Vector2(0.182f, 0.227f),
        new Vector2(0.273f, 0.318f)
    };

    [SerializeField] private Vector2 _returnWindow = new Vector2(0.364f, 0.655f);

    // 클립 속 돌진 방향 (시작 방향 기준, 도). 경로 방향에서 이 값을 빼 몸을 돌리면 자세와 이동 방향이 맞는다
    [SerializeField] private float[] _clipDashYaws = { 0f, 57f, -67f, 73f };
    [SerializeField] private float _clipReturnYaw = 180f;

    [Header("분신 소환")]
    [SerializeField] private float _summonHoldTime = 0.35f; // 첫 자세로 멈춘 채 분신을 보여 주는 시간

    [Header("지형")]
    [SerializeField] private float _maxStepHeight = 0.6f; // 돌진 경로 0.5m마다 허용하는 높이 차이. 넘으면 절벽·턱으로 보고 그 앞에서 멈춘다

    // 분신 자리가 막혀 많이 밀려났을 때 원래 자리 주변에서 빈 곳을 찾아보는 반경 (작은 것부터)
    [SerializeField] private float[] _cloneSearchRadii = { 0.75f, 1.5f };

    [Header("판정")]
    [SerializeField] private AttackHitData _dashHit = new AttackHitData(8f, 1.3f, 360f, 0f, KnockbackType.None);
    [SerializeField] private float _finishDamage = 30f; // 복귀 순간 벤 적 모두에게 주는 일괄 절단 피해
    [SerializeField] private KnockbackType _finishKnockback = KnockbackType.Spin;

    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerCombat _playerCombat;
    private PlayerMovement _playerMovement;
    private PlayerTargeting _playerTargeting;
    private CharacterController _characterController;

    // 상수
    private static readonly int SkillTagHash = Animator.StringToHash("DualSkill");
    private const int MaxScanTargets = 32;
    private const int EnemyMask = 1 << Layers.Enemy;
    private const int DefaultLayer = 0;
    private const int ObstacleMask = (1 << DefaultLayer) | (1 << Layers.Environment) | (1 << Layers.Barrier);
    private const float ObstacleCheckHeight = 1f;
    private const float ObstacleCheckRadius = 0.35f;
    private const float FinishHitHeight = 1f;
    private const int GroundMask = 1 << Layers.Ground;
    private const float GroundProbeHeight = 3f;     // 땅을 찾을 때 기준 높이보다 이만큼 위에서 아래로 쏜다
    private const float GroundProbeDistance = 10f;  // 기준 높이 아래로 땅을 찾는 거리
    private const float GroundSampleSpacing = 0.5f; // 돌진 경로의 땅 높이를 재는 간격
    private const float CloneGroundClearance = 0.05f; // 분신 자리 검사 캡슐을 땅에서 살짝 띄운다
    private const float ReachTolerance = 0.05f;
    private const float MinWaypointDistance = 0.5f; // 복귀 중 거쳐 갈 지점이 앞 지점과 이보다 가까우면 뺀다
    private const int CloneSearchDirections = 8;
    private const float FullCircle = 360f;
    private const float StarChordAngle = 18f; // 오각별의 선이 꼭짓점에서 원 중심 방향과 벌어지는 각도 ((180 - 144) / 2)
    // 경로: _nodes[0]은 시작 위치, 1~4는 분신 자리. _returnPath는 마지막 분신에서 시작 위치까지 거쳐 가는 지점들
    private readonly List<Vector3> _nodes = new List<Vector3>();
    private readonly List<Vector3> _returnPath = new List<Vector3>();
    private readonly List<Transform> _normalTargets = new List<Transform>();
    private readonly List<Vector3> _starCenters = new List<Vector3>();

    // 분신 자리와 바라보는 방향. 0~3은 돌진 도착점, 그 뒤는 복귀 중 거쳐 가는 지점
    private readonly List<Pose> _clonePoses = new List<Pose>();
    private readonly Collider[] _scanResults = new Collider[MaxScanTargets];
    private readonly RaycastHit[] _obstacleHits = new RaycastHit[MaxScanTargets];
    private readonly Collider[] _standCheckResults = new Collider[MaxScanTargets];

    // 판정: 이번 돌진에서 맞은 대상, 스킬 동안 벤 대상 전체
    private readonly HashSet<IDamageable> _dashHitTargets = new HashSet<IDamageable>();
    private readonly List<IDamageable> _markedTargets = new List<IDamageable>();
    private readonly List<Vector3> _hitPoints = new List<Vector3>();
    private readonly List<Vector3> _finishPoints = new List<Vector3>();

    // 필드 값
    private bool _isCharged;
    private bool _isSummoning;
    private bool _hasSummonedClones;
    private bool _hasEnteredSkill;
    private bool _isFinished;
    private bool _hasStartedReturn;
    private bool _wasIgnoringEnemyCollision;
    private float _summonEndTime;
    private float _startYaw;
    private int _currentSegment;
    private int _lastStartedSegment; // 시작 이벤트를 보낸 마지막 구간 (건너뛴 구간을 찾는 데 쓴다)
    private Vector3 _plannedPosition;

    public bool CanUse => _isCharged;

    // 돌진 4번을 마치고 제자리로 돌아가는 마지막 돌진에 들어갔는지. DashStartedEvent를 보내기 전에 정해진다
    public bool IsReturning => _hasStartedReturn;

    // 이벤트: 분신 자리가 정해지고 스킬 자세에 들어갔을 때 / 플레이어가 분신 자리에 도착했을 때(분신 번호)
    public event Action<IReadOnlyList<Pose>> ClonesSummonedEvent;
    public event Action<int> CloneReachedEvent;

    // 이벤트: 돌진 하나를 시작할 때(출발점, 도착점, 새 돌진 구간인지) / 돌진이 적을 벨 때(맞은 지점, 돌진 방향).
    // 복귀 길이 꺾이는 지점에서도 시작 이벤트가 오지만, 그때는 새 돌진 구간이 아니다 (돌진 4번 + 복귀 1번 = 5구간)
    public event Action<Vector3, Vector3, bool> DashStartedEvent;
    public event Action<Vector3, Vector3> DashHitEvent;

    // 이벤트: 복귀 순간 일괄 절단할 때 (절단한 적들의 위치)
    public event Action<IReadOnlyList<Vector3>> FinishedEvent;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerCombat = GetComponent<PlayerCombat>();
        _playerMovement = GetComponent<PlayerMovement>();
        _playerTargeting = GetComponent<PlayerTargeting>();
        _characterController = GetComponent<CharacterController>();
    }

    private void OnDisable()
    {
        RestoreEnemyCollision();
    }

    // 쌍검 모드에 들어갈 때 사용권을 채운다
    public void Recharge()
    {
        _isCharged = true;
    }

    // 쌍검 모드가 끝나거나 부활할 때 사용권을 없앤다
    public void ResetCharge()
    {
        _isCharged = false;
    }

    public void StartSkill(Vector3 forward)
    {
        _isCharged = false;
        _hasEnteredSkill = false;
        _isFinished = false;
        _hasStartedReturn = false;
        _currentSegment = -1;
        _lastStartedSegment = -1;
        _markedTargets.Clear();
        _dashHitTargets.Clear();

        forward.y = 0f;
        forward = forward.sqrMagnitude > Mathf.Epsilon ? forward.normalized : transform.forward;
        _startYaw = Quaternion.LookRotation(forward).eulerAngles.y;
        transform.rotation = Quaternion.Euler(0f, _startYaw, 0f);

        BuildPath(transform.position, forward);
        BuildClonePoses();
        _plannedPosition = _nodes[0];

        // 적을 가로질러 지나가야 하므로 스킬 동안만 플레이어와 적의 충돌을 끈다. 벽·지형 충돌은 그대로다
        _wasIgnoringEnemyCollision = Physics.GetIgnoreLayerCollision(Layers.Player, Layers.Enemy);
        Physics.IgnoreLayerCollision(Layers.Player, Layers.Enemy, true);

        // 첫 자세로 멈춘 채 분신을 보여 준 뒤 돌진을 시작한다
        _isSummoning = true;
        _hasSummonedClones = false;
        _playerAnimation.SetDualBladeSkillSpeed(0f);
        _playerAnimation.PlayDualBladeSkillAnimation();
    }

    public void UpdateSkill()
    {
        if (!_playerAnimation.TryGetTagNormalizedTime(SkillTagHash, out float normalizedTime)) return;

        _hasEnteredSkill = true;

        // 스킬 자세에 들어간 순간 분신을 부르고, 그때부터 소환 시간을 잰다 (분신이 첫 자세를 본뜨게 한다)
        if (_isSummoning)
        {
            if (!_hasSummonedClones)
            {
                _hasSummonedClones = true;
                _summonEndTime = Time.time + _summonHoldTime;
                ClonesSummonedEvent?.Invoke(_clonePoses);
            }

            if (Time.time < _summonEndTime) return;

            _isSummoning = false;
            _playerAnimation.SetDualBladeSkillSpeed(1f);
            return;
        }

        MoveAlongPath(normalizedTime);

        if (!_isFinished && normalizedTime >= _returnWindow.y)
        {
            _isFinished = true;
            ApplyFinish();
        }
    }

    // 스킬 클립에 들어갔다가 빠져나오면 끝난 것으로 본다
    public bool CheckSkillFinished()
    {
        if (_playerAnimation.IsPlayingTag(SkillTagHash)) return false;

        return _hasEnteredSkill && !_isSummoning;
    }

    // 끝나거나 끊기면 충돌·재생 속도를 되돌린다
    public void EndSkill()
    {
        _isSummoning = false;
        _playerAnimation.SetDualBladeSkillSpeed(1f);
        RestoreEnemyCollision();
    }

    private void RestoreEnemyCollision()
    {
        Physics.IgnoreLayerCollision(Layers.Player, Layers.Enemy, _wasIgnoringEnemyCollision);
    }

    // ==========================
    // 1. 경로 정하기
    // ==========================
    private void BuildPath(Vector3 start, Vector3 forward)
    {
        _nodes.Clear();
        _returnPath.Clear();
        _nodes.Add(start);

        _starCenters.Clear();

        if (TryFindEliteOrBoss(start, forward, out Vector3 bossCenter, out float bossRadius))
        {
            _starCenters.Add(bossCenter);
            BuildStarPath(start, Mathf.Max(_cloneRadius, bossRadius + _eliteClonePadding));
        }
        else if (FindNormalTargets(start) > 0)
        {
            foreach (Transform target in _normalTargets)
            {
                _starCenters.Add(target.position);
            }

            BuildStarPath(start, _cloneRadius);
        }
        else
        {
            var facing = Quaternion.LookRotation(forward);
            foreach (Vector3 offset in _defaultClonePositions)
            {
                _nodes.Add(start + facing * offset);
            }
        }

        _returnPath.Add(start);
        ClampPathToObstacles();
    }

    // 분신은 각 자리에서 다음으로 돌진할 방향을 바라본다
    private void BuildClonePoses()
    {
        _clonePoses.Clear();

        int cloneCount = _nodes.Count - 1 + _returnPath.Count - 1;
        for (int i = 0; i < cloneCount; i++)
        {
            Vector3 position = GetPathPoint(i + 1);
            Vector3 toNext = GetPathPoint(i + 2) - position;
            toNext.y = 0f;
            Quaternion facing = toNext.sqrMagnitude > Mathf.Epsilon ? Quaternion.LookRotation(toNext) : transform.rotation;
            _clonePoses.Add(new Pose(position, facing));
        }
    }

    // 시작 위치부터 분신 자리, 복귀 지점까지 이어 붙인 경로의 index번째 지점
    private Vector3 GetPathPoint(int index)
    {
        return index < _nodes.Count ? _nodes[index] : _returnPath[Mathf.Min(index - _nodes.Count, _returnPath.Count - 1)];
    }

    // 분신 자리가 벽 너머·절벽 아래·바위 속에 생기지 않게, 앞 지점에서 갈 수 있는 땅 위 자리로 옮긴다
    private void ClampPathToObstacles()
    {
        for (int i = 1; i < _nodes.Count; i++)
        {
            _nodes[i] = ResolveNode(_nodes[i - 1], _nodes[i]);
        }

        // 마지막 지점(시작 위치)은 원래 서 있던 곳이라 항상 돌아갈 수 있으므로 옮기지 않는다.
        // 복귀 중 거쳐 갈 지점이 막혀 거의 움직이지 못하면 빼서, 같은 자리에 분신이 겹치지 않게 한다
        Vector3 previous = _nodes[_nodes.Count - 1];
        for (int i = 0; i < _returnPath.Count - 1; i++)
        {
            Vector3 waypoint = ResolveNode(previous, _returnPath[i]);
            if (GetFlatDistance(waypoint, previous) < MinWaypointDistance)
            {
                _returnPath.RemoveAt(i);
                i--;
                continue;
            }

            _returnPath[i] = waypoint;
            previous = waypoint;
        }
    }

    // 분신 자리(= 돌진 도착점)를 정한다.
    // 벽 앞에서 자르고 → 땅을 따라가다 절벽·턱 앞에서 멈추고 → 그 자리에 설 수 없으면 출발점 쪽으로 당긴다.
    // 그래도 원래 자리에서 많이 밀려났으면, 원래 자리 주변에서 갈 수 있는 빈 곳을 찾는다
    private Vector3 ResolveNode(Vector3 from, Vector3 intended)
    {
        Vector3 reached = PullBackUntilStandable(from, FollowGround(from, ClampToObstacle(from, intended)));
        float reachedGap = GetFlatDistance(reached, intended);
        if (reachedGap <= ReachTolerance) return reached;

        // 가까운 반경부터 찾고, 같은 반경이면 출발점에서 더 먼 곳(적 너머 쪽)을 고른다
        foreach (float radius in _cloneSearchRadii)
        {
            if (radius >= reachedGap) break;

            bool hasFound = false;
            float farthest = 0f;
            Vector3 best = reached;

            for (int i = 0; i < CloneSearchDirections; i++)
            {
                Vector3 candidate = intended + (Quaternion.Euler(0f, FullCircle * i / CloneSearchDirections, 0f) * Vector3.forward * radius);
                Vector3 ground = FollowGround(from, ClampToObstacle(from, candidate));
                if (GetFlatDistance(ground, candidate) > ReachTolerance || !IsStandable(ground)) continue;

                float distanceFromStart = GetFlatDistance(ground, from);
                if (hasFound && distanceFromStart <= farthest) continue;

                hasFound = true;
                farthest = distanceFromStart;
                best = ground;
            }

            if (hasFound) return best;
        }

        return reached;
    }

    // from에서 to까지 땅을 따라 걸어가 보고, 절벽·턱·땅이 없는 곳을 만나기 직전 지점을 돌려준다 (y는 땅 높이)
    private Vector3 FollowGround(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        offset.y = 0f;
        int steps = Mathf.CeilToInt(offset.magnitude / GroundSampleSpacing);
        Vector3 last = from;

        for (int i = 1; i <= steps; i++)
        {
            Vector3 sample = from + (offset * ((float)i / steps));
            if (!TryGetGround(sample, last.y, out Vector3 ground)) return last;
            if (Mathf.Abs(ground.y - last.y) > _maxStepHeight) return last;

            last = ground;
        }

        return last;
    }

    // 설 수 있는 곳이 나올 때까지 출발점 쪽으로 조금씩 당긴다. 끝까지 없으면 출발점에 머문다
    private Vector3 PullBackUntilStandable(Vector3 from, Vector3 point)
    {
        if (IsStandable(point)) return point;

        Vector3 offset = point - from;
        offset.y = 0f;
        float distance = offset.magnitude;
        float referenceY = Mathf.Max(from.y, point.y);

        for (float back = GroundSampleSpacing; back < distance; back += GroundSampleSpacing)
        {
            Vector3 candidate = from + (offset * ((distance - back) / distance));
            if (TryGetGround(candidate, referenceY, out Vector3 ground) && IsStandable(ground)) return ground;
        }

        return from;
    }

    // 발밑 땅(Ground 레이어)의 높이를 찾는다. 기준 높이 위에서 아래로 쏴 지붕·나무가 아닌 지형을 찾는다
    private static bool TryGetGround(Vector3 point, float referenceY, out Vector3 ground)
    {
        var origin = new Vector3(point.x, referenceY + GroundProbeHeight, point.z);
        bool hasGround = Physics.Raycast(
            origin,
            Vector3.down,
            out RaycastHit hit,
            GroundProbeHeight + GroundProbeDistance,
            GroundMask,
            QueryTriggerInteraction.Ignore
        );

        ground = hasGround ? hit.point : point;
        return hasGround;
    }

    // 플레이어 크기 캡슐이 이 자리에 설 수 있는지 본다 (벽·바위 같은 장애물과 겹치지 않아야 한다)
    private bool IsStandable(Vector3 ground)
    {
        float radius = _characterController.radius;
        Vector3 bottom = ground + (Vector3.up * (radius + CloneGroundClearance));
        Vector3 top = ground + (Vector3.up * (_characterController.height - radius));
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, _standCheckResults, ObstacleMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (!IsIgnoredObstacle(_standCheckResults[i])) return false;
        }

        return true;
    }

    // 적·파괴 가능한 물체, 플레이어와 충돌이 꺼진 콜라이더(구역 벽 등)는 장애물로 보지 않는다
    private bool IsIgnoredObstacle(Collider obstacle)
    {
        return Physics.GetIgnoreCollision(_characterController, obstacle) || obstacle.GetComponentInParent<IDamageable>() != null;
    }

    private static float GetFlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // 적·파괴 가능한 물체(IDamageable)에 붙은 콜라이더는 벽으로 보지 않는다. 몬스터에 Default 레이어 부속 콜라이더가 있을 수 있다
    private Vector3 ClampToObstacle(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        offset.y = 0f;
        float distance = offset.magnitude;
        if (distance <= Mathf.Epsilon) return to;

        Vector3 direction = offset / distance;
        Vector3 origin = from + Vector3.up * ObstacleCheckHeight;
        int count = Physics.SphereCastNonAlloc(origin, ObstacleCheckRadius, direction, _obstacleHits, distance, ObstacleMask, QueryTriggerInteraction.Ignore);
        float nearest = distance;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _obstacleHits[i];

            // 시작부터 겹친 것, 벽에서 멀어지는 방향, 적·파괴 가능한 물체,
            // 플레이어와 충돌이 꺼진 콜라이더(구역 벽 등)는 막힌 것으로 보지 않는다
            if (hit.distance <= 0f || Vector3.Dot(hit.normal, direction) >= 0f) continue;
            if (IsIgnoredObstacle(hit.collider)) continue;

            nearest = Mathf.Min(nearest, hit.distance);
        }

        // 벽에 딱 붙지 않게 살짝 떨어뜨려, 다음 지점 검사가 벽 안에서 시작하지 않게 한다
        if (nearest < distance) nearest = Mathf.Max(0f, nearest - ObstacleCheckRadius);

        return from + direction * nearest;
    }

    // 고정 중인 엘리트·보스를 먼저 쓰고, 없으면 반경 안에서 정면에 가장 가까운 엘리트·보스를 찾는다
    private bool TryFindEliteOrBoss(Vector3 start, Vector3 forward, out Vector3 center, out float radius)
    {
        center = Vector3.zero;
        radius = 0f;
        float bestAngle = float.MaxValue;
        Transform lockOnTarget = _playerTargeting.IsLockedOn ? _playerTargeting.LockOnTarget : null;

        int count = Physics.OverlapSphereNonAlloc(start, _searchRadius, _scanResults, EnemyMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            if (!PlayerTargeting.TryGetLivingEnemy(_scanResults[i], out Transform enemy, out PlayerTargeting.EnemyRank rank)) continue;
            if (rank == PlayerTargeting.EnemyRank.Normal) continue;

            Vector3 toEnemy = enemy.position - start;
            toEnemy.y = 0f;
            float angle = enemy == lockOnTarget ? -1f : Vector3.Angle(forward, toEnemy);
            if (angle >= bestAngle) continue;

            bestAngle = angle;
            Bounds bounds = _scanResults[i].bounds;
            center = new Vector3(enemy.position.x, start.y, enemy.position.z);
            radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
        }

        return bestAngle < float.MaxValue;
    }

    // 가까운 일반 몬스터부터 차례로 이어 최대 _maxNormalTargets마리를 고른다
    private int FindNormalTargets(Vector3 start)
    {
        _normalTargets.Clear();
        int count = Physics.OverlapSphereNonAlloc(start, _searchRadius, _scanResults, EnemyMask, QueryTriggerInteraction.Ignore);

        // 살아 있는 일반 몬스터만 모은다 (콜라이더가 여러 개여도 한 번만)
        for (int i = 0; i < count; i++)
        {
            if (!PlayerTargeting.TryGetLivingEnemy(_scanResults[i], out Transform enemy, out PlayerTargeting.EnemyRank rank)) continue;
            if (rank != PlayerTargeting.EnemyRank.Normal || _normalTargets.Contains(enemy)) continue;

            _normalTargets.Add(enemy);
        }

        // 현재 위치에서 가장 가까운 적을 앞으로 당겨 오는 방식으로 이어지는 순서를 만든다
        Vector3 current = start;
        int chainCount = Mathf.Min(_normalTargets.Count, _maxNormalTargets);

        for (int i = 0; i < chainCount; i++)
        {
            int nearest = i;
            float nearestDistance = float.MaxValue;

            for (int j = i; j < _normalTargets.Count; j++)
            {
                float distance = (_normalTargets[j].position - current).sqrMagnitude;
                if (distance >= nearestDistance) continue;

                nearestDistance = distance;
                nearest = j;
            }

            (_normalTargets[i], _normalTargets[nearest]) = (_normalTargets[nearest], _normalTargets[i]);
            current = _normalTargets[i].position;
        }

        if (_normalTargets.Count > chainCount) _normalTargets.RemoveRange(chainCount, _normalTargets.Count - chainCount);

        return chainCount;
    }

    // 돌진마다 대상 하나를 정해 그 옆을 지나 대상 둘레 원의 반대편에 분신을 둔다. 매번 같은 쪽으로 비켜 지나가므로
    // 대상 기준 144도씩 돌아가며 분신이 오각별 꼭짓점처럼 사방에 퍼지고, 복귀 돌진까지 모두 대상을 지나간다.
    // 대상이 4마리보다 적으면 돌아가며 다시 지나가고, 5번째 대상은 복귀하는 길에 지나간다
    private void BuildStarPath(Vector3 start, float cloneRadius)
    {
        if (_starCenters.Count == 1)
        {
            BuildSingleTargetStar(start, _starCenters[0], cloneRadius);
            return;
        }

        Vector3 current = start;

        for (int i = 0; i < _dashWindows.Length; i++)
        {
            current = GetStarPoint(current, _starCenters[i % _starCenters.Count], cloneRadius);
            _nodes.Add(current);
        }

        if (_starCenters.Count > _dashWindows.Length)
        {
            _returnPath.Add(GetStarPoint(current, _starCenters[_dashWindows.Length], cloneRadius));
        }
    }

    // 대상이 하나면 시작 위치가 원 밖·안 어디에 있어도 복귀 돌진까지 대상을 지나도록,
    // 첫 돌진과 복귀가 비켜 가는 각도를 먼저 정하고 남은 회전을 가운데 돌진 3번에 고르게 나눈다 (시작 위치가 원 위면 144도씩)
    private void BuildSingleTargetStar(Vector3 start, Vector3 center, float cloneRadius)
    {
        center.y = start.y;
        Vector3 fromCenter = start - center;
        float distance = fromCenter.magnitude;
        Vector3 startDirection = distance > Mathf.Epsilon ? fromCenter / distance : -transform.forward;

        float passOffset = Mathf.Min(cloneRadius * Mathf.Sin(StarChordAngle * Mathf.Deg2Rad), distance);
        float startTurn = distance > Mathf.Epsilon ? Mathf.Asin(passOffset / distance) * Mathf.Rad2Deg : 0f;
        float edgeTurn = startTurn + (Mathf.Asin(passOffset / cloneRadius) * Mathf.Rad2Deg);

        float firstAngle = (FullCircle * 0.5f) - edgeTurn;
        float middleStep = (FullCircle + (2f * edgeTurn)) / (_dashWindows.Length - 1);

        for (int i = 0; i < _dashWindows.Length; i++)
        {
            _nodes.Add(center + (Quaternion.Euler(0f, firstAngle + (middleStep * i), 0f) * startDirection * cloneRadius));
        }
    }

    // from에서 출발해 center 옆을 비켜 지나, center 둘레 반지름 cloneRadius 원의 반대편에 닿는 지점.
    // from이 같은 원 위에 있으면 center 기준 144도 돌아간 자리(오각별의 다음 꼭짓점)가 된다
    private Vector3 GetStarPoint(Vector3 from, Vector3 center, float cloneRadius)
    {
        center.y = from.y;
        Vector3 toCenter = center - from;
        float distance = toCenter.magnitude;
        Vector3 baseDirection = distance > Mathf.Epsilon ? toCenter / distance : transform.forward;

        float passOffset = Mathf.Min(cloneRadius * Mathf.Sin(StarChordAngle * Mathf.Deg2Rad), distance);
        float turnAngle = distance > Mathf.Epsilon ? Mathf.Asin(passOffset / distance) * Mathf.Rad2Deg : 0f;
        Vector3 direction = Quaternion.Euler(0f, turnAngle, 0f) * baseDirection;

        float dashLength = (distance * Mathf.Cos(turnAngle * Mathf.Deg2Rad)) + Mathf.Sqrt((cloneRadius * cloneRadius) - (passOffset * passOffset));
        return from + direction * dashLength;
    }

    // ==========================
    // 2. 경로 따라 이동·판정
    // ==========================
    // 클립 시간에 맞는 경로 위 위치를 구하고, 현재 위치에서 그곳까지 움직인다. 높이는 그 위치의 땅 높이를 따라간다.
    // 실제 위치 기준이라 잠깐 막혀 밀려도 다음 지점에서 경로로 돌아오고, 마지막에 시작 위치로 정확히 돌아온다
    private void MoveAlongPath(float normalizedTime)
    {
        Vector3 target = EvaluatePath(normalizedTime, out int segment, out Vector3 segmentDirection, out float clipYaw);
        if (TryGetGround(target, Mathf.Max(target.y, transform.position.y), out Vector3 ground)) target.y = ground.y;

        if (segment != _currentSegment)
        {
            // 돌진 하나가 끝나면 그 도착점의 분신에 닿은 것이다
            if (_currentSegment >= 0 && _currentSegment < _clonePoses.Count) CloneReachedEvent?.Invoke(_currentSegment);

            _currentSegment = segment;
            _dashHitTargets.Clear();

            if (segment >= 0)
            {
                // 프레임이 느려 짧은 돌진 구간(약 0.08초)을 통째로 건너뛰었어도,
                // 건너뛴 구간의 시작·도착 이벤트를 차례로 보내 분신·절단선 수가 돌진 수와 맞게 한다
                for (int skipped = _lastStartedSegment + 1; skipped < segment; skipped++)
                {
                    InvokeDashStarted(skipped, GetPathPoint(skipped), true);
                    if (skipped < _clonePoses.Count) CloneReachedEvent?.Invoke(skipped);
                }

                _lastStartedSegment = segment;

                // 클립 속 돌진 방향만큼 빼서 몸을 돌려, 자세가 실제 이동 방향을 향하게 한다
                bool hasDirection = segmentDirection.sqrMagnitude > Mathf.Epsilon;
                if (hasDirection)
                {
                    float yaw = Quaternion.LookRotation(segmentDirection).eulerAngles.y - clipYaw;
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                }

                InvokeDashStarted(segment, transform.position, hasDirection);
            }
        }

        if (segment >= 0 && (target - _plannedPosition).sqrMagnitude > Mathf.Epsilon)
        {
            _hitPoints.Clear();
            _playerCombat.PerformHitAlong(_plannedPosition, target, _dashHit, true, _dashHitTargets, _hitPoints);
            MarkTargets();

            Vector3 dashDirection = (target - _plannedPosition).normalized;
            foreach (Vector3 hitPoint in _hitPoints)
            {
                DashHitEvent?.Invoke(hitPoint, dashDirection);
            }
        }

        _plannedPosition = target;

        Vector3 delta = target - transform.position;
        if (delta.sqrMagnitude <= Mathf.Epsilon) return;

        _playerMovement.ApplyGroundFollowMotion(delta);
    }

    // 돌진 4번과 복귀의 첫 갈래만 새 돌진 구간이다 (막혀 제자리여도 구간은 센다).
    // 새 구간이 아니면서 움직이지도 않는 갈래는 알리지 않는다
    private void InvokeDashStarted(int segment, Vector3 from, bool hasDirection)
    {
        bool isReturn = segment >= _dashWindows.Length;
        bool isNewDash = !isReturn || !_hasStartedReturn;
        if (isReturn) _hasStartedReturn = true;

        if (hasDirection || isNewDash) DashStartedEvent?.Invoke(from, GetPathPoint(segment + 1), isNewDash);
    }

    // segment: 0~3 돌진, 4 이상 복귀 구간의 갈래, -1 멈춤
    private Vector3 EvaluatePath(float normalizedTime, out int segment, out Vector3 direction, out float clipYaw)
    {
        segment = -1;
        direction = Vector3.zero;
        clipYaw = 0f;

        for (int i = 0; i < _dashWindows.Length; i++)
        {
            Vector2 window = _dashWindows[i];
            if (normalizedTime < window.x) return _nodes[i];

            if (normalizedTime <= window.y)
            {
                segment = i;
                direction = _nodes[i + 1] - _nodes[i];
                clipYaw = _clipDashYaws[i];
                float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(window.x, window.y, normalizedTime));
                return Vector3.Lerp(_nodes[i], _nodes[i + 1], progress);
            }
        }

        Vector3 lastNode = _nodes[_nodes.Count - 1];
        if (normalizedTime < _returnWindow.x) return lastNode;
        if (normalizedTime > _returnWindow.y) return _returnPath[_returnPath.Count - 1];

        // 복귀: 거쳐 가는 지점들을 길이 비율로 나눠 따라간다
        float returnProgress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_returnWindow.x, _returnWindow.y, normalizedTime));
        float totalLength = 0f;
        Vector3 previous = lastNode;
        foreach (Vector3 point in _returnPath)
        {
            totalLength += Vector3.Distance(previous, point);
            previous = point;
        }

        float travelled = returnProgress * totalLength;
        previous = lastNode;

        for (int i = 0; i < _returnPath.Count; i++)
        {
            float length = Vector3.Distance(previous, _returnPath[i]);
            if (travelled <= length || i == _returnPath.Count - 1)
            {
                segment = _dashWindows.Length + i;
                direction = _returnPath[i] - previous;
                clipYaw = _clipReturnYaw;
                return Vector3.Lerp(previous, _returnPath[i], length > Mathf.Epsilon ? travelled / length : 1f);
            }

            travelled -= length;
            previous = _returnPath[i];
        }

        return _returnPath[_returnPath.Count - 1];
    }

    // 이번 돌진에서 맞은 대상을 일괄 절단 목록에 더한다
    private void MarkTargets()
    {
        foreach (IDamageable target in _dashHitTargets)
        {
            if (!_markedTargets.Contains(target)) _markedTargets.Add(target);
        }
    }

    // 복귀 순간 벤 적 모두에게 큰 피해를 한꺼번에 준다
    private void ApplyFinish()
    {
        _finishPoints.Clear();

        foreach (IDamageable target in _markedTargets)
        {
            if (target is not Component component || component == null) continue;

            Vector3 toTarget = component.transform.position - _nodes[0];
            toTarget.y = 0f;
            Vector3 direction = toTarget.sqrMagnitude > Mathf.Epsilon ? toTarget.normalized : transform.forward;
            Vector3 hitPoint = component.transform.position + Vector3.up * FinishHitHeight;

            target.TakeDamage(new DamageInfo(_finishDamage, hitPoint, direction, true, false, _finishKnockback));
            _finishPoints.Add(hitPoint);
        }

        Debug.Log($"[PlayerDualBladeSkill] - 일괄 절단 {_markedTargets.Count}명, 피해 {_finishDamage}");
        FinishedEvent?.Invoke(_finishPoints);
    }

    // 선택했을 때 마지막 경로를 씬 뷰에 그린다 (분신 자리 확인용)
    private void OnDrawGizmosSelected()
    {
        if (_nodes.Count == 0) return;

        Gizmos.color = Color.red;
        for (int i = 0; i < _nodes.Count - 1; i++)
        {
            Gizmos.DrawLine(_nodes[i], _nodes[i + 1]);
            Gizmos.DrawWireSphere(_nodes[i + 1], 0.4f);
        }

        Vector3 previous = _nodes[_nodes.Count - 1];
        Gizmos.color = Color.yellow;
        foreach (Vector3 point in _returnPath)
        {
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
    }
}
