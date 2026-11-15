using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
[RequireComponent(typeof(PlayerCamera))]
public class PlayerDash : MonoBehaviour
{
    [Header("대시 설정값")]
    [SerializeField] private float _dashCoolTime = 0.8f;

    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerCamera _playerCamera;

    // 필드값
    private Vector3 _dashWorldDirection;
    private bool _hasEnteredDash;
    private float _dashCoolTimeRemaining;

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

    // 루트모션 이동 거리는 유지하고 방향만 대시 방향으로 바꾼다
    public Vector3 RedirectRootMotion(Vector3 deltaPosition)
    {
        deltaPosition.y = 0f;
        return _dashWorldDirection * deltaPosition.magnitude;
    }

    private static Vector2 GetDashDirection(Vector2 moveInput)
    {
        if (moveInput.sqrMagnitude <= MoveInputThreshold) return Vector2.up;

        return moveInput.normalized;
    }
}