using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerDash : MonoBehaviour
{
    // 컴포넌트
    private PlayerAnimation _playerAnimation;

    private bool _hasEnteredDash;
    private Vector3 _dashWorldDirection;

    // 상수
    private const float MoveInputThreshold = 0.01f;
    private static readonly int DashTagHash = Animator.StringToHash("Dash");
    private static readonly int LocomotionTagHash = Animator.StringToHash("Locomotion");

    public bool CanStartDash => _playerAnimation.IsPlayingTag(LocomotionTagHash);

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    public void StartDash(Vector2 moveInput)
    {
        Vector2 direction = GetDashDirection(moveInput);

        _dashWorldDirection = transform.TransformDirection(new Vector3(direction.x, 0f, direction.y));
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