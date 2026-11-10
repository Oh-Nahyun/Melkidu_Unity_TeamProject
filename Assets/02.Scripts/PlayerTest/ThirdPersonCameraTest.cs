using UnityEngine;
using UnityEngine.InputSystem;

// 임시 3인칭 카메라 (테스트용).
// 플레이어를 피벗으로 삼아 마우스로 회전하고, 벽이 있으면 거리를 줄인다.
// 실제 카메라 스크립트가 나오면 이 파일은 삭제한다.
public class ThirdPersonCameraTest : MonoBehaviour
{
    [Header("추적 대상")]
    [Tooltip("비워두면 Player 레이어의 CharacterController 를 찾아서 쓴다.")]
    [SerializeField] private Transform _target;
    [Tooltip("카메라가 바라보는 기준점. 플레이어 발밑이 아니라 가슴 높이를 쓴다.")]
    [SerializeField] private Vector3 _pivotOffset = new Vector3(0f, 1.5f, 0f);

    [Header("거리")]
    [SerializeField] private float _distance = 5f;
    [Tooltip("벽에 막혔을 때 줄어들 수 있는 최소 거리.")]
    [SerializeField] private float _minDistance = 0.8f;
    [Tooltip("벽을 밀어낼 때 풀리는 속도(초당 m).")]
    [SerializeField] private float _returnSpeed = 5f;
    [SerializeField] private float _collisionRadius = 0.25f;
    [Tooltip("카메라를 가리는 지형 레이어. 플레이어/적은 제외한다.")]
    [SerializeField] private LayerMask _collisionMask = (1 << 0) | (1 << Layers.Ground) | (1 << Layers.Environment);

    [Header("회전")]
    [Tooltip("마우스 1픽셀당 회전 각도.")]
    [SerializeField] private float _mouseSensitivity = 0.15f;
    [SerializeField] private float _minPitch = -35f;
    [SerializeField] private float _maxPitch = 70f;

    [Header("커서")]
    [SerializeField] private bool _lockCursorOnStart = true;
    [SerializeField] private float _targetSearchInterval = 1f;

    private float _yaw;
    private float _pitch;
    private float _currentDistance;
    private float _searchTimer;

    private void Start()
    {
        if (_lockCursorOnStart)
        {
            SetCursorLocked(true);
        }

        if (_target == null)
        {
            _target = FindPlayer();
        }

        if (_target != null)
        {
            InitializeAngles();
        }
        else
        {
            Debug.LogWarning("[ThirdPersonCameraTest] 추적할 플레이어를 찾지 못했습니다.", this);
        }
    }

    private void OnDisable()
    {
        SetCursorLocked(false);
    }

    private void Update()
    {
        HandleCursor();

        if (_target == null)
        {
            _searchTimer -= Time.deltaTime;
            if (_searchTimer <= 0f)
            {
                _searchTimer = _targetSearchInterval;
                _target = FindPlayer();
                if (_target != null)
                {
                    InitializeAngles();
                }
            }

            return;
        }

        ReadMouseLook();
    }

    private void LateUpdate()
    {
        if (_target == null)
        {
            return;
        }

        Vector3 pivot = _target.position + _pivotOffset;
        var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 back = rotation * Vector3.back;

        // 벽에 막히면 즉시 당기고, 벽에서 벗어나면 천천히 원래 거리로 돌아간다.
        float desiredDistance = _distance;
        if (Physics.SphereCast(pivot, _collisionRadius, back, out RaycastHit hit, _distance, _collisionMask, QueryTriggerInteraction.Ignore))
        {
            desiredDistance = Mathf.Max(_minDistance, hit.distance - 0.05f);
        }

        if (desiredDistance < _currentDistance)
        {
            _currentDistance = desiredDistance;
        }
        else
        {
            _currentDistance = Mathf.MoveTowards(_currentDistance, desiredDistance, _returnSpeed * Time.deltaTime);
        }

        transform.position = pivot + back * _currentDistance;
        transform.rotation = rotation;
    }

    private void ReadMouseLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        Vector2 delta = mouse.delta.ReadValue();
        if (delta.sqrMagnitude < 0.0001f)
        {
            return;
        }

        _yaw += delta.x * _mouseSensitivity;
        _pitch -= delta.y * _mouseSensitivity;
        _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);

        if (_yaw > 360f)
        {
            _yaw -= 360f;
        }
        else if (_yaw < -360f)
        {
            _yaw += 360f;
        }
    }

    // 현재 카메라 위치에서 각도를 역산해서, 시작할 때 화면이 튀지 않게 한다.
    private void InitializeAngles()
    {
        Vector3 pivot = _target.position + _pivotOffset;
        Vector3 toCamera = transform.position - pivot;

        if (toCamera.sqrMagnitude < 0.0001f)
        {
            _yaw = _target.eulerAngles.y;
            _pitch = 15f;
            _currentDistance = _distance;
            return;
        }

        var horizontal = new Vector2(toCamera.x, toCamera.z);
        _yaw = Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg;
        _pitch = Mathf.Atan2(toCamera.y, horizontal.magnitude) * Mathf.Rad2Deg;
        _pitch = Mathf.Clamp(_pitch, _minPitch, _maxPitch);
        _currentDistance = _distance;
    }

    private static Transform FindPlayer()
    {
        CharacterController[] controllers = FindObjectsByType<CharacterController>(FindObjectsSortMode.None);

        foreach (CharacterController controller in controllers)
        {
            if (controller.gameObject.layer == Layers.Player)
            {
                return controller.transform;
            }
        }

        return null;
    }

    private void HandleCursor()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            SetCursorLocked(false);
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            SetCursorLocked(true);
        }
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
