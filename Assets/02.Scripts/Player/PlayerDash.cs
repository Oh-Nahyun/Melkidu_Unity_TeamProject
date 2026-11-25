using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
[RequireComponent(typeof(PlayerCamera))]
public class PlayerDash : MonoBehaviour
{
    [Header("대시 설정값")]
    [SerializeField] private float _dashCoolTime = 0.8f;

    [Tooltip("대시 한 번에 이동하는 거리(m). 8방향 모두 같다")]
    [SerializeField] private float _dashDistance = 4f;

    [Tooltip("대시 거리를 이동하는 데 걸리는 시간(초). 대시 상태가 끝나는 시점(대시 애니메이션 Exit Time, 약 0.45초)과 맞춰야 이동이 끊기지 않는다")]
    [SerializeField] private float _dashMoveDuration = 0.45f;

    [Tooltip("시간(0~1)에 따른 이동 진행 비율(0~1). 기본은 처음에 빠르고 끝으로 갈수록 느려지되, 끝 속도를 조금 남겨 대시 직후 이동으로 자연스럽게 이어진다")]
    [SerializeField]
    private AnimationCurve _dashMoveCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 2f, 2f),
        new Keyframe(1f, 1f, 0.4f, 0.4f)
    );

    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerCamera _playerCamera;

    // 필드값
    private Vector3 _dashWorldDirection;
    private bool _hasEnteredDash;
    private float _dashCoolTimeRemaining;
    private float _dashStartTime;
    private float _dashProgress;

    // 상수
    private const float MoveInputThreshold = 0.01f;
    private static readonly int DashTagHash = Animator.StringToHash("Dash");

    // 프로퍼티
    public bool CanDash => _dashCoolTimeRemaining <= 0f;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerCamera = GetComponent<PlayerCamera>();
    }

    private void Update()
    {
        if (CanDash) return;

        _dashCoolTimeRemaining = Mathf.Max(0f, _dashCoolTimeRemaining - Time.deltaTime);
    }

    public void StartDash(Vector2 moveInput)
    {
        Vector2 direction = GetDashDirection(moveInput);

        _dashWorldDirection = _playerCamera.GetRelativeDirection(direction);
        _playerAnimation.PlayDashAnimation(direction);
        _hasEnteredDash = false;
        _dashCoolTimeRemaining = _dashCoolTime;
        _dashStartTime = Time.time;
        _dashProgress = 0f;
    }

    // 이번 프레임에 이동할 양. 지난 프레임까지의 진행 비율과의 차이만큼 움직여, 프레임 속도와 관계없이 총 거리가 같다
    public Vector3 GetDashMotion()
    {
        float normalizedTime = _dashMoveDuration > 0f ? Mathf.Clamp01((Time.time - _dashStartTime) / _dashMoveDuration) : 1f;
        float progress = _dashMoveCurve.Evaluate(normalizedTime);
        Vector3 motion = _dashWorldDirection * (_dashDistance * (progress - _dashProgress));
        _dashProgress = progress;
        return motion;
    }

    public bool CheckDashFinished()
    {
        if (_playerAnimation.IsPlayingTag(DashTagHash))
        {
            _hasEnteredDash = true;
            return false;
        }

        return _hasEnteredDash;
    }

    public void EndDash()
    {
        _playerAnimation.ReturnModelRotation();
    }

    private static Vector2 GetDashDirection(Vector2 moveInput)
    {
        if (moveInput.sqrMagnitude <= MoveInputThreshold) return Vector2.up;

        return moveInput.normalized;
    }
}