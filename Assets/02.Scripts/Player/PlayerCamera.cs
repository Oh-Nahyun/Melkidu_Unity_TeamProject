using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCamera : MonoBehaviour
{
    [Header("컴포넌트")]
    [SerializeField] private Transform _cameraTarget; // 컴포넌트

    [Header("설정값")]
    [SerializeField] private float _sensitivity = 0.1f; // 마우스 감도
    [SerializeField] private float _minPitch = -30f; // 상하 회전 제한 각도
    [SerializeField] private float _maxPitch = 60f;

    private InputAction _lookAction;
    private float _yaw;
    private float _pitch;

    private void Awake()
    {
        _lookAction = InputSystem.actions.FindAction("Player/Look");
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
        _cameraTarget.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }
}