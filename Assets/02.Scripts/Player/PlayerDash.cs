using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerDash : MonoBehaviour
{
    // 컴포넌트
    private PlayerAnimation _playerAnimation;

    // Input System
    private InputAction _dashAction;
    private InputAction _moveAction;

    private bool _isDashing;
    private bool _hasEnteredDash;
    public bool IsDashing => _isDashing;

    // 상수
    private const float MoveInputThreshold = 0.01f;
    private static readonly int DashTagHash = Animator.StringToHash("Dash");
    private static readonly int LocomotionTagHash = Animator.StringToHash("Locomotion");

    private void Awake()
    {
        _dashAction = InputSystem.actions.FindAction("Player/Dash");
        _moveAction = InputSystem.actions.FindAction("Player/Move");
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    private void OnEnable()
    {
        _dashAction.performed += OnDashPerformed;
    }

    private void OnDisable()
    {
        _dashAction.performed -= OnDashPerformed;
    }

    private void Update()
    {
        if (!_isDashing) return;

        if (_playerAnimation.IsPlayingTag(DashTagHash))
        {
            _hasEnteredDash = true;
            return;
        }

        if (_hasEnteredDash)
        {
            _isDashing = false;
        }
    }


    private void OnDashPerformed(InputAction.CallbackContext context)
    {
        Dash();
    }

    private void Dash()
    {
        if (_isDashing || !_playerAnimation.IsPlayingTag(LocomotionTagHash)) return;

        Vector2 direction = GetDashDirection();
        _playerAnimation.PlayDashAnimation(direction);
        _isDashing = true;
        _hasEnteredDash = false;
    }

    private Vector2 GetDashDirection()
    {
        Vector2 input = _moveAction.ReadValue<Vector2>();

        if (input.sqrMagnitude <= MoveInputThreshold) return Vector2.up;

        return input.normalized;
    }
}