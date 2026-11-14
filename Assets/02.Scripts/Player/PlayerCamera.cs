using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCamera : MonoBehaviour
{
    [Header("컴포넌트")]
    [SerializeField] private Transform _playerCameraTransform; // 컴포넌트

    [Header("설정값")]
    [SerializeField] private float _sensitivity = 0.1f; // 마우스 감도

    [SerializeField] private float _minPitch = -30f; // 상하 회전 제한 각도
    [SerializeField] private float _maxPitch = 60f;

    private InputAction _lookAction;
    private float _yaw;
    private float _pitch;

    private Transform _cameraTransform;

    public Vector3 Forward => FlattenDirection(_cameraTransform.forward);
    public Vector3 Right => FlattenDirection(_cameraTransform.right);
    public Quaternion ForwardRotation => Quaternion.LookRotation(Forward);
    public float YawAngle => _cameraTransform.eulerAngles.y;

    private void Awake()
    {
        _lookAction = InputSystem.actions.FindAction("Player/Look");
        _cameraTransform = Camera.main.transform;
    }

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void LateUpdate()
    {
        Vector2 look = _lookAction.ReadValue<Vector2>();

        _yaw += look.x * _sensitivity;
        _pitch = Mathf.Clamp(_pitch - look.y * _sensitivity, _minPitch, _maxPitch);
        _playerCameraTransform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    public Vector3 GetRelativeDirection(Vector2 input)
    {
        return Forward * input.y + Right * input.x;
    }

    private static Vector3 FlattenDirection(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }
}