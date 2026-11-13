using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
[RequireComponent(typeof(PlayerCamera))]
public class PlayerDash : MonoBehaviour
{
    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerCamera _playerCamera;

    private bool _hasEnteredDash;
    private Vector3 _dashWorldDirection;

    // 상수
    private const float MoveInputThreshold = 0.01f;
    private static readonly int DashTagHash = Animator.StringToHash("Dash");
    // private static readonly int LocomotionTagHash = Animator.StringToHash("Locomotion");
    // private static readonly int TurnTagHash = Animator.StringToHash("Turn");
    //
    // public bool CanStartDash => _playerAnimation.IsPlayingTag(LocomotionTagHash)
    //     || _playerAnimation.IsPlayingTag(TurnTagHash);

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerCamera = GetComponent<PlayerCamera>();
    }

    public void StartDash(Vector2 moveInput)
    {
        Vector2 direction = GetDashDirection(moveInput);

        _dashWorldDirection = _playerCamera.GetRelativeDirection(direction);
        _playerAnimation.PlayDashAnimation(direction);
        _hasEnteredDash = false;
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