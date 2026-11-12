using System;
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
    private Vector3 _dashWorldDirection;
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
            _playerAnimation.ReturnModelRotation();
        }
    }

    private void OnDashPerformed(InputAction.CallbackContext context)
    {
        Dash();
    }

    private void Dash()
    {
        if (_isDashing || !_playerAnimation.IsPlayingTag(LocomotionTagHash)) return;

        StartDash(GetDashDirection());
    }

    private void StartDash(Vector2 direction)
    {
        _dashWorldDirection = transform.TransformDirection(new Vector3(direction.x, 0f, direction.y));
        _playerAnimation.PlayDashAnimation(direction);
        _isDashing = true;
        _hasEnteredDash = false;
    }

    // 루트모션 이동 거리는 유지하고 방향만 대시 방향으로 바꾼다
    public Vector3 RedirectRootMotion(Vector3 deltaPosition)
    {
        deltaPosition.y = 0f;
        return _dashWorldDirection * deltaPosition.magnitude;
    }

    private Vector2 GetDashDirection()
    {
        Vector2 input = _moveAction.ReadValue<Vector2>();

        if (input.sqrMagnitude <= MoveInputThreshold) return Vector2.up;

        return input.normalized;
    }
}