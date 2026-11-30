using System;
using UnityEngine;
using Random = UnityEngine.Random;

public class BossMove : MonoBehaviour
{
    /// <summary>
    /// 은신으로 사라질 때 사라지기 전 위치를 알린다 (연기 VFX 등)
    /// </summary>
    public event Action<Vector3> StealthEntered;

    /// <summary>
    /// 은신을 풀고 나타날 때 나타난 위치를 알린다
    /// </summary>
    public event Action<Vector3> StealthExited;

    /// <summary>
    /// 회피로 뛰어오르기 시작할 때 알린다 (회피 효과음 등)
    /// </summary>
    public event Action Dodged;

    [Header("추적 대상")]
    [SerializeField] private Transform _player;

    [Header("공격 루트 모션으로 플레이어에게 다가갈 수 있는 최소 거리 (m, 보스 몸통 반지름 + 플레이어 반지름 + 여유). " +
        "더 파고들면 몸통 콜라이더가 플레이어와 겹쳐, 겹침을 푸는 플레이어가 위로 밀려 올라간다")]
    [SerializeField, Min(0f)] private float _minPlayerDistance = 0.7f;

    [Header("이동 속도")]
    [SerializeField] private float _moveSpeed = 1.8f;

    [Header("회전 속도")]
    [SerializeField] private float _rotationSpeed = 10f;

    [Header("회전 방향")]
    [SerializeField] private bool _clockwise = true;

    public bool Clockwise => _clockwise;

    public void SetWalkDirection(bool clockwise)
    {
        _clockwise = clockwise;
    }

    [Header("돌진 속도")]
    [SerializeField] private float _dashSpeed = 10f;

    [Header("회피 거리")]
    [SerializeField] private float _dodgeDistance = 4f;

    public float DodgeDistance => _dodgeDistance;

    /// <summary>
    /// 돌진 속도 (m/s). 돌진 공격이 닿기까지 남은 시간을 셀 때 쓴다
    /// </summary>
    public float DashSpeed => _dashSpeed;

    [Header("회피 시간")]
    [SerializeField] private float _dodgeDuration = 0.5f;

    [Header("회피 점프 높이")]
    [SerializeField] private float _dodgeJumpHeight = 1f;

    [Header("회피 착지 동작이 끝났다고 보는 시점")]
    [SerializeField, Range(0f, 1f)] private float _dodgeLandingEndTiming = 0.7f;

    [Header("회피 착지 동작을 기다리는 최대 시간")]
    [SerializeField, Min(0f)] private float _maxDodgeLandingWaitTime = 2f;

    [Header("회피 뒤 다시 회피하지 않는 시간 (초). 착지가 끝난 때부터 센다. 패턴 사이 회피 · 회피 패턴 · 회피 후 검 던지기가 함께 쓴다")]
    [SerializeField, Min(0f)] private float _dodgeCooldown = 3f;

    /// <summary>
    /// 마지막 회피 뒤 대기 시간이 지나 다시 회피할 수 있는지
    /// </summary>
    public bool IsDodgeReady => Time.time >= _lastDodgeEndTime + _dodgeCooldown;

    [Header("바닥 따라가기: 바닥을 찾기 시작하는 보스 발밑 위 높이와, 발밑 아래로 찾는 거리 (m)")]
    [SerializeField, Min(0f)] private float _groundCheckHeight = 1f;

    [SerializeField, Min(0f)] private float _groundCheckDistance = 3f;

    [Header("바닥 따라가기: 바닥 높이를 따라 오르내리는 최대 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _groundFollowSpeed = 12f;

    /// <summary>
    /// 보스로부터 플레이어까지의 수평 거리
    /// </summary>
    public float DistanceToPlayer
    {
        get
        {
            if (_player == null) return float.PositiveInfinity;

            Vector3 direction = _player.position - transform.position;
            direction.y = 0f;

            return direction.magnitude;
        }
    }

    /// <summary>
    /// 회피 진행 중인지 확인용 변수
    /// </summary>
    private bool _isDodging;

    /// <summary>
    /// 회피 시작 위치
    /// </summary>
    private Vector3 _dodgeStartPosition;

    /// <summary>
    /// 회피 착지 위치
    /// </summary>
    private Vector3 _dodgeEndPosition;

    /// <summary>
    /// 회피 시작 후 누적 시간
    /// </summary>
    private float _dodgeElapsedTime;

    /// <summary>
    /// 회피 이동이 끝나고 착지 동작이 끝나기를 기다리는 중인지 확인용 변수
    /// </summary>
    private bool _isDodgeLanding;

    /// <summary>
    /// 착지 동작을 기다리는 것을 그만두는 시각
    /// </summary>
    private float _dodgeLandingTimeoutTime;

    /// <summary>
    /// 마지막 회피가 끝난 (착지했거나 도중에 멈춘) 시각
    /// </summary>
    private float _lastDodgeEndTime = float.NegativeInfinity;

    /// <summary>
    /// 애니메이터의 원래 루트 모션 적용 여부
    /// </summary>
    private bool _defaultApplyRootMotion;

    /// <summary>
    /// 돌진 중인지 확인용 변수
    /// </summary>
    private bool _isDashing;

    /// <summary>
    /// 마지막으로 Dash를 호출한 프레임
    /// </summary>
    private int _lastDashFrame;

    /// <summary>
    /// 플레이어 주위를 걷는 중인지 확인용 변수
    /// </summary>
    private bool _isWalking;

    /// <summary>
    /// 이번 걷기에서 유지할 플레이어와의 거리
    /// </summary>
    private float _currentOrbitRadius;

    /// <summary>
    /// 패턴이 높이를 직접 다루는 동안(점프 공격 등) 바닥 따라가기를 멈춰 두는지 확인용 변수
    /// </summary>
    private bool _isGroundFollowSuspended;

    /// <summary>
    /// 바닥으로 보는 레이어. 테스트 씬 바닥처럼 Default 레이어인 바닥도 포함한다
    /// </summary>
    private static readonly int GroundLayerMask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;

    /// <summary>
    /// 은신 중인지 확인용 변수
    /// </summary>
    private bool _isStealthed;

    public bool IsStealthed => _isStealthed;

    /// <summary>
    /// 회피 점프 중이거나 착지 동작 중인지
    /// </summary>
    public bool IsDodging => _isDodging || _isDodgeLanding;

    // 회피로 공중에 떠 있는 중인지 (착지 동작은 빼고)
    public bool IsDodgeAirborne => _isDodging;

    /// <summary>
    /// 은신할 때 숨기는 보스 렌더러
    /// </summary>
    private Renderer[] _renderers;

    /// <summary>
    /// 은신 후 나타날 위치를 고르는 방향의 최대 범위 (플레이어 둘레 전체)
    /// </summary>
    private const float FullCircleDegrees = 360f;

    /// <summary>
    /// 장애물 없는 등장 방향을 찾을 때 시도하는 최대 횟수
    /// </summary>
    private const int OpenDirectionAttemptCount = 8;

    /// <summary>
    /// 바닥에 걸리지 않도록 장애물 검사를 시작하는 높이
    /// </summary>
    private const float ObstacleCheckHeight = 1f;

    /// <summary>
    /// 회피 방향 후보
    /// </summary>
    private static readonly float[] DodgeDirectionAngles = { 0f, 45f, -45f, 90f, -90f };

    /// <summary>
    /// 보스 애니메이터
    /// </summary>
    private Animator _animator;

    /// <summary>
    /// 루트 모션이 플레이어와 최소 거리를 지키게 할지 (사망 연출 처형 동작 동안은 끈다)
    /// </summary>
    private bool _keepsPlayerDistance = true;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int CanChaseHash = Animator.StringToHash("CanChase");

    private static readonly int IsMoveClockwiseHash = Animator.StringToHash("IsMoveClockwise");
    private static readonly int UseDodgeHash = Animator.StringToHash("UseDodge");
    private static readonly int IsDodgingHash = Animator.StringToHash("IsDodging");
    private static readonly int DodgeStartStateHash = Animator.StringToHash("DodgeStart");
    private static readonly int DodgingStateHash = Animator.StringToHash("Dodging");
    private static readonly int DodgeEndStateHash = Animator.StringToHash("DodgeEnd");

    // 돌진 애니메이션 상태 (연속 공격 접근 돌진, 돌진 콤보). 두 상태 모두 다음 패턴 트리거로만 빠져나가고 대기로 돌아가는 전이가 없다
    private static readonly int DashStateHash = Animator.StringToHash("Dash");
    private static readonly int DashBeforeAirAttackStateHash = Animator.StringToHash("DashBeforeAirAttack");
    private static readonly int IdleStateHash = Animator.StringToHash("Idle");

    /// <summary>
    /// 패턴이 끝났는데 돌진 애니메이션이 남아 있을 때 대기로 넘어가는 시간 (초)
    /// </summary>
    private const float DashToIdleCrossFade = 0.15f;

    private void Awake()
    {
        _player = GameObject.FindWithTag("Player").transform;
        _animator = GetComponent<Animator>();
        _renderers = GetComponentsInChildren<Renderer>(true);
        _defaultApplyRootMotion = _animator.applyRootMotion;
    }

    // 연출처럼 진짜 플레이어가 숨어 있는 동안 루트 모션이 플레이어 자리에 막히지 않게 거리 제한을 끄고 켠다
    public void SetPlayerDistanceKept(bool isKept)
    {
        _keepsPlayerDistance = isKept;
    }

    // 애니메이션 루트 모션을 직접 적용한다 (applyRootMotion 이 켜져 있을 때만, 기본 적용과 같게 위치·회전을 더한다).
    // 올려치기처럼 앞으로 파고드는 공격 동작이 보스 몸통을 플레이어 안으로 밀어 넣지 않게, 플레이어 쪽으로는 최소 거리까지만 움직인다.
    // 몸통이 겹치면 플레이어 캐릭터 컨트롤러가 겹침을 풀며 위로 밀려나 보스 위에 올라타기 때문이다
    private void OnAnimatorMove()
    {
        if (!_animator.applyRootMotion) return;

        transform.SetPositionAndRotation(
            transform.position + LimitTowardPlayer(_animator.deltaPosition),
            transform.rotation * _animator.deltaRotation
        );
    }

    // delta 중 플레이어 쪽으로 다가가는 수평 이동을 플레이어와 최소 거리가 남도록 줄인다. 옆·뒤·위아래 이동은 그대로 둔다
    private Vector3 LimitTowardPlayer(Vector3 delta)
    {
        if (_player == null || !_keepsPlayerDistance) return delta;

        Vector3 toPlayer = _player.position - transform.position;
        toPlayer.y = 0f;

        float distance = toPlayer.magnitude;

        if (distance <= Mathf.Epsilon) return delta;

        Vector3 direction = toPlayer / distance;
        float approach = Vector3.Dot(delta, direction);
        float allowed = Mathf.Max(0f, distance - _minPlayerDistance);

        if (approach <= allowed) return delta;

        return delta - direction * (approach - allowed);
    }

    // 걷기·돌진·루트 모션 이동이 모두 끝난 뒤 바닥 높이를 맞춘다
    private void LateUpdate()
    {
        RestoreRootMotionAfterDash();
        FollowGround();
    }

    public bool TryGetPlayerPosition(out Vector3 position)
    {
        position = (_player != null) ? _player.position : Vector3.zero;

        return _player != null;
    }

    // 패턴이 높이를 직접 다루는 동안(점프 공격 등) 바닥 따라가기를 멈추고, 끝나면 다시 켠다
    public void SetGroundFollowSuspended(bool isSuspended)
    {
        _isGroundFollowSuspended = isSuspended;
    }

    // position 바로 아래(발밑 위 _groundCheckHeight 부터 아래로) 바닥 높이를 찾는다. 바닥이 없으면 false
    public bool TryGetGroundHeight(Vector3 position, out float groundY)
    {
        Vector3 origin = position + Vector3.up * _groundCheckHeight;
        float distance = _groundCheckHeight + _groundCheckDistance;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, distance, GroundLayerMask,
                QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
            return true;
        }

        groundY = position.y;
        return false;
    }

    // 걷기·돌진처럼 땅 위에서 움직일 때 바닥 높이를 따라 오르내린다. 회피 점프 중이나 패턴이 멈춰 둔 동안은 빼둔다
    private void FollowGround()
    {
        if (_isDodging || _isGroundFollowSuspended) return;
        if (!TryGetGroundHeight(transform.position, out float groundY)) return;

        Vector3 position = transform.position;
        position.y = Mathf.MoveTowards(position.y, groundY, _groundFollowSpeed * Time.deltaTime);
        transform.position = position;
    }

    // 바닥을 찾으면 그 높이, 못 찾으면 fallbackY
    private float GetGroundHeightOr(Vector3 position, float fallbackY)
    {
        return TryGetGroundHeight(position, out float groundY) ? groundY : fallbackY;
    }

    // 돌진 이동을 멈춘 뒤 루트 모션을 되돌린다. 돌진 애니메이션이 남아 있는 동안은 켜지 않는다
    // (켜면 돌진 클립의 앞으로 가는 움직임이 보스를 플레이어 쪽으로 계속 밀어 플레이어에 붙어 버린다)
    private void RestoreRootMotionAfterDash()
    {
        if (!_isDashing || Time.frameCount == _lastDashFrame) return;
        if (IsInDashState()) return;

        _isDashing = false;

        if (_isDodging || _isDodgeLanding) return;

        _animator.applyRootMotion = _defaultApplyRootMotion;
    }

    public void Stop()
    {
        ExitStealth();

        // 회피 점프 도중에 멈추면 공중에 뜨지 않게 지금 자리의 바닥으로 내린다
        if (_isDodging)
        {
            Vector3 position = transform.position;
            position.y = GetGroundHeightOr(position, _dodgeStartPosition.y);
            transform.position = position;
        }

        // 회피 도중에 멈춰도 회피한 것으로 보고 대기 시간을 센다
        if (_isDodging || _isDodgeLanding)
            _lastDodgeEndTime = Time.time;

        _isDodging = false;
        _isDodgeLanding = false;
        _isWalking = false;

        // 돌진 애니메이션이 남아 있으면 루트 모션은 그 상태를 벗어난 뒤에 되돌린다 (RestoreRootMotionAfterDash)
        _isDashing = IsInDashState();
        _animator.applyRootMotion = _defaultApplyRootMotion && !_isDashing;
        _animator.ResetTrigger(UseDodgeHash);
        _animator.SetBool(CanChaseHash, false);
        _animator.SetBool(IsDodgingHash, false);
    }

    public void Walk()
    {
        if (_player == null) return;

        if (!_isWalking)
        {
            StartWalk();
        }

        MoveAroundPlayer();
        LookAtPlayer();

        _animator.SetBool(CanChaseHash, true);
        _animator.SetBool(IsMoveClockwiseHash, _clockwise);
    }

    private void StartWalk()
    {
        _isWalking = true;
        _currentOrbitRadius = DistanceToPlayer;
    }

    private void MoveAroundPlayer()
    {
        Vector3 direction = transform.position - _player.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f) return;

        var tangent = Vector3.Cross(Vector3.up, direction.normalized);
        tangent = (_clockwise) ? tangent : -tangent;

        float distance = direction.magnitude;
        Vector3 radialDirection = -direction.normalized * (distance - _currentOrbitRadius);
        Vector3 moveDirection = tangent + radialDirection;

        transform.position += moveDirection * _moveSpeed * Time.deltaTime;
    }

    public void LookAtPlayer()
    {
        if (_player == null) return;

        Vector3 direction = _player.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f) return;

        var targetRotation = Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, _rotationSpeed * Time.deltaTime);
    }

    // 애니메이터가 돌진 상태에 머물러 있는지 (다른 상태로 넘어가는 중이면 아니다)
    public bool IsInDashState()
    {
        if (!_animator.isActiveAndEnabled) return false;

        if (_animator.IsInTransition(0))
        {
            int nextState = _animator.GetNextAnimatorStateInfo(0).shortNameHash;

            return nextState == DashStateHash || nextState == DashBeforeAirAttackStateHash;
        }

        int currentState = _animator.GetCurrentAnimatorStateInfo(0).shortNameHash;

        return currentState == DashStateHash || currentState == DashBeforeAirAttackStateHash;
    }

    // 패턴이 끝났는데 돌진 애니메이션이 남아 있으면 대기로 되돌린다. 되돌렸으면 true
    public bool LeaveDashState()
    {
        if (!IsInDashState()) return false;

        _animator.CrossFadeInFixedTime(IdleStateHash, DashToIdleCrossFade);
        return true;
    }

    public bool Dash(float stopDistance)
    {
        if (_player == null) return true;

        _isDashing = true;
        _lastDashFrame = Time.frameCount;
        _animator.applyRootMotion = false;

        Vector3 direction = _player.position - transform.position;
        direction.y = 0f;

        float distance = direction.magnitude;
        float remainingDistance = distance - stopDistance;

        if (remainingDistance <= 0f) return true;

        float step = _dashSpeed * Time.deltaTime;
        bool hasArrived = step >= remainingDistance;

        transform.position += direction / distance * Mathf.Min(step, remainingDistance);

        LookAtPlayer();

        return hasArrived;
    }

    public bool Dodge()
    {
        return Dodge(0);
    }

    // notifiesDodged 가 false 면 뛰어오를 때 Dodged 를 알리지 않는다 (공통 회피음 대신 자기 소리를 내는 패턴용)
    public bool Dodge(int obstacleMask, bool notifiesDodged = true)
    {
        if (_isDodgeLanding) return UpdateDodgeLanding();

        if (!_isDodging)
        {
            StartDodge(obstacleMask, notifiesDodged);
        }

        _dodgeElapsedTime += Time.deltaTime;
        float progress = Mathf.Clamp01(_dodgeElapsedTime / _dodgeDuration);
        var position = Vector3.Lerp(_dodgeStartPosition, _dodgeEndPosition, progress);
        position.y += 4 * _dodgeJumpHeight * progress * (1f - progress); // 포물선 4h·t·(1-t)
        transform.position = position;

        if (_player != null)
        {
            LookAtPlayer();
        }

        if (progress < 1f) return false;

        _isDodging = false;
        _animator.SetBool(IsDodgingHash, false);

        _isDodgeLanding = true;
        _dodgeLandingTimeoutTime = Time.time + _maxDodgeLandingWaitTime;
        return false;
    }

    private bool UpdateDodgeLanding()
    {
        if (_player != null)
        {
            LookAtPlayer();
        }

        if (!IsDodgeLandingFinished() && Time.time < _dodgeLandingTimeoutTime) return false;

        _isDodgeLanding = false;
        _lastDodgeEndTime = Time.time;
        _animator.applyRootMotion = _defaultApplyRootMotion;
        return true;
    }

    private bool IsDodgeLandingFinished()
    {
        if (_animator.IsInTransition(0))
        {
            return !IsDodgeState(_animator.GetNextAnimatorStateInfo(0).shortNameHash);
        }

        AnimatorStateInfo stateInfo = _animator.GetCurrentAnimatorStateInfo(0);

        if (stateInfo.shortNameHash == DodgeEndStateHash) return stateInfo.normalizedTime >= _dodgeLandingEndTiming;

        return !IsDodgeState(stateInfo.shortNameHash);
    }

    private static bool IsDodgeState(int stateHash)
    {
        return stateHash == DodgeStartStateHash
               || stateHash == DodgingStateHash
               || stateHash == DodgeEndStateHash;
    }

    private void StartDodge(int obstacleMask, bool notifiesDodged)
    {
        Vector3 awayDirection = -transform.forward;

        if (_player != null)
        {
            Vector3 fromPlayer = transform.position - _player.position;
            fromPlayer.y = 0f;

            if (fromPlayer.sqrMagnitude >= 0.001f)
            {
                awayDirection = fromPlayer;
            }
        }

        awayDirection.y = 0f;
        awayDirection = FindOpenDodgeDirection(awayDirection.normalized, obstacleMask);

        _dodgeStartPosition = transform.position;
        _dodgeEndPosition = transform.position + awayDirection * _dodgeDistance;

        // 착지 지점의 바닥 높이로 내려앉게 한다 (경사에서도 포물선이 땅에 박히거나 뜨지 않게)
        _dodgeEndPosition.y = GetGroundHeightOr(_dodgeEndPosition, _dodgeStartPosition.y);
        _dodgeElapsedTime = 0f;
        _isDodging = true;
        _isWalking = false;
        _animator.applyRootMotion = false;
        _animator.SetTrigger(UseDodgeHash);
        _animator.SetBool(IsDodgingHash, true);

        if (notifiesDodged)
            Dodged?.Invoke();
    }

    private Vector3 FindOpenDodgeDirection(Vector3 awayDirection, int obstacleMask)
    {
        if (obstacleMask == 0) return awayDirection;

        Vector3 origin = transform.position + Vector3.up * ObstacleCheckHeight;

        foreach (float angle in DodgeDirectionAngles)
        {
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * awayDirection;

            if (!Physics.Raycast(origin, direction, _dodgeDistance, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                return direction;
            }
        }

        return awayDirection;
    }

    public void EnterStealth(float distanceFromPlayer)
    {
        EnterStealth(distanceFromPlayer, 0, 0f);
    }

    public void EnterStealth(float distanceFromPlayer, int obstacleMask, float extraClearance)
    {
        EnterStealth(distanceFromPlayer, FullCircleDegrees, obstacleMask, extraClearance);
    }

    // appearArcAngle : 다시 나타날 방향의 범위(도). 플레이어가 바라보는 방향을 가운데로 둔다
    public void EnterStealth(float distanceFromPlayer, float appearArcAngle)
    {
        EnterStealth(distanceFromPlayer, appearArcAngle, 0, 0f);
    }

    public void EnterStealth(float distanceFromPlayer, float appearArcAngle, int obstacleMask, float extraClearance)
    {
        _isStealthed = true;
        SetVisible(false);
        StealthEntered?.Invoke(transform.position);

        if (_player == null) return;

        Vector3 direction = FindOpenDirection(distanceFromPlayer + extraClearance, appearArcAngle, obstacleMask);
        // 나타날 자리의 바닥 높이에 세운다. 플레이어 높이에서 찾기 시작해, 높이가 다른 곳에서도 땅을 찾게 한다
        Vector3 position = _player.position + direction * distanceFromPlayer;
        position.y = GetGroundHeightOr(position, transform.position.y);
        transform.position = position;

        FacePlayer();
    }

    // 플레이어가 바라보는 방향을 가운데로 arcAngle 범위 안에서 나타날 방향을 고른다
    private Vector3 FindOpenDirection(float checkDistance, float arcAngle, int obstacleMask)
    {
        var centerDirection = Vector3.ProjectOnPlane(_player.forward, Vector3.up);

        if (centerDirection.sqrMagnitude < Mathf.Epsilon)
            centerDirection = Vector3.forward;

        centerDirection.Normalize();

        float halfArc = Mathf.Clamp(arcAngle, 0f, FullCircleDegrees) * 0.5f;
        Vector3 direction = centerDirection;
        int attemptCount = (obstacleMask == 0) ? 1 : OpenDirectionAttemptCount;

        for (int i = 0; i < attemptCount; i++)
        {
            float angle = Random.Range(-halfArc, halfArc);
            direction = Quaternion.Euler(0f, angle, 0f) * centerDirection;

            if (obstacleMask == 0) break;

            Vector3 origin = _player.position + Vector3.up * ObstacleCheckHeight;

            if (!Physics.Raycast(origin, direction, checkDistance, obstacleMask, QueryTriggerInteraction.Ignore)) break;
        }

        return direction;
    }

    public void ExitStealth()
    {
        if (!_isStealthed) return;

        _isStealthed = false;
        SetVisible(true);
        StealthExited?.Invoke(transform.position);
    }

    private void SetVisible(bool isVisible)
    {
        foreach (Renderer bossRenderer in _renderers)
        {
            bossRenderer.enabled = isVisible;
        }
    }

    private void FacePlayer()
    {
        Vector3 direction = _player.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f) return;

        transform.rotation = Quaternion.LookRotation(direction);
    }
}