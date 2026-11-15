using UnityEngine;

public class BossMove : MonoBehaviour
{
    [Header("추적 대상")]
    [SerializeField] private Transform _player;

    [Header("이동 속도")]
    [SerializeField] private float _moveSpeed = 1.8f;

    [Header("회전 속도")]
    [SerializeField] private float _rotationSpeed = 10f;

    [Header("회전 궤도 반지름")]
    [SerializeField] private float _orbitRadius = 5f;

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

    [Header("회피 시간")]
    [SerializeField] private float _dodgeDuration = 0.5f;

    [Header("회피 점프 높이")]
    [SerializeField] private float _dodgeJumpHeight = 1f;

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
    /// 은신 중인지 확인용 변수
    /// </summary>
    private bool _isStealthed;

    public bool IsStealthed => _isStealthed;

    /// <summary>
    /// 은신할 때 숨기는 보스 렌더러
    /// </summary>
    private Renderer[] _renderers;

    /// <summary>
    /// 은신 후 나타날 위치를 고르는 방향의 범위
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
    /// 보스 애니메이터
    /// </summary>
    private Animator _animator;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int CanChaseHash = Animator.StringToHash("CanChase");

    private static readonly int IsMoveClockwiseHash = Animator.StringToHash("IsMoveClockwise");
    private static readonly int UseDodgeHash = Animator.StringToHash("UseDodge");
    private static readonly int IsDodgingHash = Animator.StringToHash("IsDodging");

    private void Awake()
    {
        _player = GameObject.FindWithTag("Player").transform;
        _animator = GetComponent<Animator>();
        _renderers = GetComponentsInChildren<Renderer>(true);
    }

    public void Stop()
    {
        ExitStealth();

        if (_isDodging)
        {
            Vector3 position = transform.position;
            position.y = _dodgeStartPosition.y;
            transform.position = position;
        }

        _isDodging = false;
        _animator.ResetTrigger(UseDodgeHash);
        _animator.SetBool(CanChaseHash, false);
        _animator.SetBool(IsDodgingHash, false);
    }

    public void Walk()
    {
        if (_player == null) return;

        MoveAroundPlayer();
        LookAtPlayer();

        _animator.SetBool(CanChaseHash, true);
        _animator.SetBool(IsMoveClockwiseHash, _clockwise);
    }

    private void MoveAroundPlayer()
    {
        Vector3 direction = transform.position - _player.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f) return;

        var tangent = Vector3.Cross(Vector3.up, direction.normalized);
        tangent = (_clockwise) ? tangent : -tangent;

        float distance = direction.magnitude;
        Vector3 radialDirection = -direction.normalized * (distance - _orbitRadius);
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

    public bool Dash(float stopDistance)
    {
        if (_player == null) return true;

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
        if (!_isDodging)
        {
            StartDodge();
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
        return true;
    }

    private void StartDodge()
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

        _dodgeStartPosition = transform.position;
        _dodgeEndPosition = transform.position + awayDirection.normalized * _dodgeDistance;
        _dodgeElapsedTime = 0f;
        _isDodging = true;

        _animator.SetTrigger(UseDodgeHash);
        _animator.SetBool(IsDodgingHash, true);
    }

    public void EnterStealth(float distanceFromPlayer)
    {
        EnterStealth(distanceFromPlayer, 0, 0f);
    }

    public void EnterStealth(float distanceFromPlayer, int obstacleMask, float extraClearance)
    {
        _isStealthed = true;
        SetVisible(false);

        if (_player == null) return;

        Vector3 direction = FindOpenDirection(distanceFromPlayer + extraClearance, obstacleMask);
        Vector3 position = _player.position + direction * distanceFromPlayer;
        position.y = transform.position.y;
        transform.position = position;

        FacePlayer();
    }

    private Vector3 FindOpenDirection(float checkDistance, int obstacleMask)
    {
        Vector3 direction = Vector3.forward;
        int attemptCount = (obstacleMask == 0) ? 1 : OpenDirectionAttemptCount;

        for (int i = 0; i < attemptCount; i++)
        {
            float angle = Random.Range(0f, FullCircleDegrees);
            direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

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