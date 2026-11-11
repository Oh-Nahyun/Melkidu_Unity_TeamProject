using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerDash : MonoBehaviour
{
    // 컴포넌트
    private PlayerAnimation _playerAnimation;

    // Input System
    private InputAction _dashAction;
    private InputAction _moveAction;

    // 상수
    private const float MoveInputThreshold = 0.01f;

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

    private void OnDashPerformed(InputAction.CallbackContext context)
    {
        Dash();
    }

    private void Dash()
    {
        Debug.Log("Dash");
        Vector2 direction = GetDashDirection();
        _playerAnimation.PlayDashAnimation(direction);
    }

    private Vector2 GetDashDirection()
    {
        Vector2 input = _moveAction.ReadValue<Vector2>();

        if (input.sqrMagnitude <= MoveInputThreshold) return Vector2.up;

        return input.normalized;
    }
}
