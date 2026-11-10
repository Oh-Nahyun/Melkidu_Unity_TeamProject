using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("기본 이동 설정값")]
    [SerializeField] private float _walkSpeed = 2.5f;

    [SerializeField] private float _runSpeed = 5f;

    [Header("중력 설정값")]
    [SerializeField] private float _gravity = -9.81f; // 중력 가속도

    [SerializeField] private float _groundedVelocity = -2f; // 바닥 위일 때 하강 속도

    [Header("회전 설정값")]
    [SerializeField] private float _rotationSpeed = 720f; // 카메라 방향으로 회전 속도값

    // 컴포넌트
    private CharacterController _characterController;
    private Transform _cameraTransform;
    private PlayerAnimation _playerAnimation;
    private PlayerCombat _playerCombat;

    // New Input System
    private InputAction _moveAction;
    private InputAction _runAction;

    // 움직임 관련 값
    private const float MoveInputThreshold = 0.01f; // 이동 최소 기준 값
    private float _moveSpeed; // 현재 이동 속도
    private float _yVelocity; // 중력 고려한 y축 속도
    private bool _isMoving; // 이동 입력이 있는지 여부

    // 이동 입력이 있는지 여부 (Turn 등 Idle 상태 판단에 사용)
    public bool IsMoving => _isMoving;

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerCombat = GetComponent<PlayerCombat>();
        _moveAction = InputSystem.actions.FindAction("Player/Move");
        _runAction = InputSystem.actions.FindAction("Player/Run");
        _cameraTransform = Camera.main.transform;
    }

    private void Update()
    {
        // 0. 공격 중 이동 방지
        if (_playerCombat.IsAttacking)
        {
            _isMoving = false;
            _playerAnimation.SetLocomotionAnimation(Vector2.zero, false, false);
            return;
        }

        // 1. 플레이어 이동 입력 및 방향 설정
        Vector2 input = _moveAction.ReadValue<Vector2>();
        Vector3 direction = GetCameraRelativeDirection(input);

        // 2. 회전: 이동 중 카메라 방향으로 회전
        _isMoving = input.sqrMagnitude > MoveInputThreshold;
        if (_isMoving)
        {
            RotateToCameraForward();
        }

        // 3. 속도 설정
        bool isRunning = _runAction.IsPressed();
        _moveSpeed = isRunning ? _runSpeed : _walkSpeed;

        // 4. 중력 적용
        ApplyGravity();

        // 5. 이동
        Vector3 velocity = direction * _moveSpeed + Vector3.up * _yVelocity;
        _characterController.Move(velocity * Time.deltaTime);

        // 6. 애니메이션 적용
        _playerAnimation.SetLocomotionAnimation(input, isRunning, _isMoving);
    }

    private Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        Vector3 forward = FlattenDirection(_cameraTransform.forward);
        Vector3 right = FlattenDirection(_cameraTransform.right);

        return forward * input.y + right * input.x;
    }

    private void ApplyGravity()
    {
        if (_characterController.isGrounded && _yVelocity < 0f)
        {
            _yVelocity = _groundedVelocity;
            return;
        }

        _yVelocity += _gravity * Time.deltaTime;
    }

    private void RotateToCameraForward()
    {
        Vector3 forward = FlattenDirection(_cameraTransform.forward);
        var targetRotation = Quaternion.LookRotation(forward); // 해당 방향을 바라보는 회전값

        transform.rotation =
            Quaternion.RotateTowards(transform.rotation, targetRotation, _rotationSpeed * Time.deltaTime);
    }

    private static Vector3 FlattenDirection(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }

    public void ApplyRootMotion(Vector3 deltaPosition)
    {
        deltaPosition.y = 0f;
        _characterController.Move(deltaPosition);
    }
}