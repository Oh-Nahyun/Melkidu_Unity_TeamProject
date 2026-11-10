using UnityEngine;
using UnityEngine.InputSystem;

// 임시 플레이어 컨트롤러 (테스트용).
// CharacterController 기반, 카메라 기준으로 이동한다.
// 실제 플레이어 스크립트가 나오면 이 파일은 삭제한다.
[RequireComponent(typeof(CharacterController))]
public class PlayerControllerTest : MonoBehaviour
{
    [Header("이동")]
    [SerializeField] private float _walkSpeed = 3f;
    [SerializeField] private float _runSpeed = 6f;
    [SerializeField] private float _acceleration = 20f;
    [SerializeField] private float _rotationSpeed = 12f;

    [Header("중력")]
    [SerializeField] private float _gravity = -25f;
    [SerializeField] private float _groundedStick = -2f;

    [Header("카메라")]
    [Tooltip("비워두면 Camera.main 을 사용한다.")]
    [SerializeField] private Transform _cameraTransform;

    private CharacterController _controller;
    private Vector3 _horizontalVelocity;
    private float _verticalVelocity;

    public bool IsMoving => _horizontalVelocity.sqrMagnitude > 0.01f;
    public float CurrentSpeed => _horizontalVelocity.magnitude;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();

        if (_cameraTransform == null && Camera.main != null)
        {
            _cameraTransform = Camera.main.transform;
        }
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        Vector2 input = ReadMoveInput();
        bool running = IsRunPressed();
        Vector3 moveDirection = GetCameraRelativeDirection(input);

        // 목표 속도로 가속/감속
        float targetSpeed = moveDirection.magnitude * (running ? _runSpeed : _walkSpeed);
        Vector3 targetVelocity = moveDirection.sqrMagnitude > 0.0001f ? moveDirection.normalized * targetSpeed : Vector3.zero;

        _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, _acceleration * deltaTime);

        // 이동 방향으로 회전
        if (moveDirection.sqrMagnitude > 0.0001f)
        {
            var targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
            float t = 1f - Mathf.Exp(-_rotationSpeed * deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, t);
        }

        // 중력
        if (_controller.isGrounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = _groundedStick;
        }
        else
        {
            _verticalVelocity += _gravity * deltaTime;
        }

        Vector3 motion = _horizontalVelocity * deltaTime;
        motion.y = _verticalVelocity * deltaTime;
        _controller.Move(motion);
    }

    private static Vector2 ReadMoveInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return Vector2.zero;
        }

        float x = 0f;
        float y = 0f;

        if (keyboard.aKey.isPressed) x -= 1f;
        if (keyboard.dKey.isPressed) x += 1f;
        if (keyboard.sKey.isPressed) y -= 1f;
        if (keyboard.wKey.isPressed) y += 1f;

        return new Vector2(x, y);
    }

    private static bool IsRunPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return false;
        }

        return keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
    }

    // 카메라의 정면/오른쪽을 기준으로 입력을 월드 방향으로 변환한다.
    private Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        if (input.sqrMagnitude < 0.0001f)
        {
            return Vector3.zero;
        }

        Vector3 forward = Vector3.forward;
        Vector3 right = Vector3.right;

        if (_cameraTransform != null)
        {
            forward = Vector3.ProjectOnPlane(_cameraTransform.forward, Vector3.up);
            right = Vector3.ProjectOnPlane(_cameraTransform.right, Vector3.up);

            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }
            else
            {
                forward.Normalize();
            }

            if (right.sqrMagnitude < 0.0001f)
            {
                right = Vector3.right;
            }
            else
            {
                right.Normalize();
            }
        }

        Vector3 direction = forward * input.y + right * input.x;

        // 대각선 입력이 더 빨라지지 않도록 정규화
        if (direction.sqrMagnitude > 1f)
        {
            direction.Normalize();
        }

        return direction;
    }
}
