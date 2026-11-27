using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerTargeting))]
public class PlayerCamera : MonoBehaviour
{
    [Header("컴포넌트")]
    [SerializeField] private Transform _playerCameraTransform; // 컴포넌트

    // 숄더뷰 카메라. 전투 구도에서 CameraDistance만 바꾼다
    [SerializeField] private CinemachineThirdPersonFollow _thirdPersonFollow;

    [Header("설정값")]
    [SerializeField] private float _sensitivity = 0.1f; // 마우스 감도

    [SerializeField] private float _minPitch = -30f; // 상하 회전 제한 각도
    [SerializeField] private float _maxPitch = 60f;

    [Header("전투 구도 설정값")]
    [SerializeField] private float _exploreDistance = 3f;      // 탐색 구도 거리

    [SerializeField] private float _farCombatDistance = 3.5f;  // 감지 최대 거리 안에 적이 있을 때 (보스전 최대값)
    [SerializeField] private float _nearCombatDistance = 4f;   // 가까운 거리 안에 적이 있을 때
    [SerializeField] private float _distanceSmoothTime = 0.6f; // 거리가 목표값에 다가가는 시간 (클수록 느긋하게)

    [Header("보스전 구도 설정값")]
    [SerializeField] private float _bossCloseRange = 6f; // 보스가 이 거리 이내면 3.5 (먼 단계 거리)

    [SerializeField] private float _bossFarRange = 14f;  // 보스가 이 거리 이상이면 4 (가까운 단계 거리). 사이는 거리에 비례

    [Header("타깃 고정 설정값")]
    // 화면 중앙에서 좌우 가장자리까지를 1로 볼 때, 고정 대상이 이 비율보다 바깥으로 나가면 좌우를 보정한다
    [SerializeField, Range(0f, 1f)] private float _lockOnCenterZoneRatio = 0.35f;

    [SerializeField] private float _lockOnRecenterSmoothTime = 0.2f; // 벗어난 대상을 중앙 영역 가장자리로 되돌리는 시간

    [SerializeField, Range(0f, 1f)] private float _lockOnStrength = 1f;
    [SerializeField] private float _hardLockOnRecenterSmoothTime = 0.08f;

    [Header("잠깐 비추기 설정값 (빛무리 길 안내 등)")]
    [SerializeField] private float _focusBlendInTime = 0.4f;  // 대상 쪽으로 도는 시간 (비추는 시간에 포함)
    [SerializeField] private float _focusBlendOutTime = 0.5f; // 원래 시점으로 돌아오는 시간

    [Header("무기 전환 구도 설정값")]
    [SerializeField] private float _weaponSwitchDistanceOffset = -1f;

    [Header("줌 펀치 설정값")]
    [SerializeField] private float _zoomPunchInDuration = 0.08f;
    [SerializeField] private float _zoomPunchOutDuration = 0.25f;

    // 스킬 도약~내려찍기를 한 화면에 담도록 카메라를 잠깐 뒤로 뺐다가, 착지 순간 빠르게 되돌린다
    [Header("스킬 와이드샷 설정값")]
    [SerializeField] private float _skillWideDistanceOffset = 2.5f; // 뒤로 빼는 거리
    [SerializeField] private float _skillWideOutTime = 0.35f;       // 뒤로 빠지는 시간
    [SerializeField] private float _skillWideInTime = 0.8f;         // 착지 후 천천히 되돌아오는 시간

    private PlayerTargeting _playerTargeting;
    private InputAction _lookAction;
    private float _yaw;
    private float _pitch;
    private float _yawVelocity;
    private float _distanceVelocity;
    private float _distanceOffset;
    private float _smoothedDistance;
    private float _zoomPunchAmount;
    private float _zoomPunchStartTime = float.NegativeInfinity;
    private float _skillWideTarget;
    private float _skillWideOffset;
    private float _skillWideVelocity;
    private float _skillWideSmoothTime;
    private bool _isLockOnDisabled;

    private Camera _mainCamera;
    private Transform _cameraTransform;

    // 잠깐 비추기: 비추는 대상, 시작 시각(실제 시간), 비추는 시간, 돌아갈 원래 시점
    private Transform _focusTarget;
    private float _focusElapsed;
    private float _focusDuration;
    private float _focusReturnYaw;
    private float _focusReturnPitch;

    public Vector3 Forward => FlattenDirection(_cameraTransform.forward);
    public Vector3 Right => FlattenDirection(_cameraTransform.right);
    public Quaternion ForwardRotation => Quaternion.LookRotation(Forward);
    public float YawAngle => _cameraTransform.eulerAngles.y;
    public bool IsFocusing => _focusTarget != null;
    public float LockOnStrength => _lockOnStrength;
    private bool IsLockOnActive => _playerTargeting.IsLockedOn && !_isLockOnDisabled;

    private void Awake()
    {
        _lookAction = InputSystem.actions.FindAction("Player/Look");
        _mainCamera = Camera.main;
        _cameraTransform = _mainCamera.transform;
        _playerTargeting = GetComponent<PlayerTargeting>();
        _smoothedDistance = _thirdPersonFollow.CameraDistance;
    }

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void LateUpdate()
    {
        if (_focusTarget != null)
        {
            UpdateFocus();
        }
        else
        {
            UpdateLookRotation();

            if (IsLockOnActive)
            {
                KeepLockOnTargetInCenterZone();
            }
            else
            {
                _yawVelocity = 0f;
            }
        }

        _playerCameraTransform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        UpdateCameraDistance();
    }

    public Vector3 GetRelativeDirection(Vector2 input)
    {
        return Forward * input.y + Right * input.x;
    }

    public void SetLockOnStrength(float strength)
    {
        _lockOnStrength = Mathf.Clamp01(strength);
    }

    public void DisableLockOn()
    {
        _isLockOnDisabled = true;
    }

    public void EnableLockOn()
    {
        _isLockOnDisabled = false;
    }

    // 시점을 바로 direction 쪽으로 돌린다. 부활 · 이어하기처럼 플레이어를 옮긴 뒤 부른다
    // 위아래 각도는 게임을 시작할 때와 같은 수평 시점으로 되돌린다 (내려다보던 채로 넘어가 방향을 헷갈리지 않게)
    public void LookTowards(Vector3 direction)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude <= Mathf.Epsilon) return;

        _focusTarget = null;
        _yaw = Quaternion.LookRotation(direction).eulerAngles.y;
        _pitch = Mathf.Clamp(0f, _minPitch, _maxPitch);
        _yawVelocity = 0f;
        _playerCameraTransform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    // 시점을 잠깐 target 쪽으로 돌려 duration초(실제 시간, 일시정지 중에는 멈춘다) 동안 비춘 뒤 원래 시점으로 되돌린다.
    // 비추는 동안에는 마우스로 시점을 돌릴 수 없다. 비추는 중에 다시 부르면 원래 시점은 그대로 두고 대상과 시간만 바꾼다
    public void FocusOn(Transform target, float duration)
    {
        if (target == null)
            return;

        if (_focusTarget == null)
        {
            _focusReturnYaw = _yaw;
            _focusReturnPitch = _pitch;
        }

        _focusTarget = target;
        _focusDuration = Mathf.Max(duration, _focusBlendInTime);
        _focusElapsed = 0f;
        _yawVelocity = 0f;
    }

    // 대상 쪽으로 돌고(_focusBlendInTime) → 비추고 → 원래 시점으로 돌아온다(_focusBlendOutTime)
    private void UpdateFocus()
    {
        _focusElapsed += UnpausedTime.DeltaTime;
        float elapsed = _focusElapsed;
        if (elapsed >= _focusDuration + _focusBlendOutTime || !_focusTarget.gameObject.activeInHierarchy)
        {
            _yaw = _focusReturnYaw;
            _pitch = _focusReturnPitch;
            _focusTarget = null;
            return;
        }

        float weight = elapsed < _focusDuration
            ? SmoothStep01(elapsed / Mathf.Max(_focusBlendInTime, Mathf.Epsilon))
            : 1f - SmoothStep01((elapsed - _focusDuration) / Mathf.Max(_focusBlendOutTime, Mathf.Epsilon));

        Vector3 toTarget = _focusTarget.position - _playerCameraTransform.position;
        var flat = new Vector3(toTarget.x, 0f, toTarget.z);
        if (flat.sqrMagnitude <= Mathf.Epsilon) return;

        float targetYaw = Quaternion.LookRotation(flat).eulerAngles.y;
        float targetPitch = Mathf.Clamp(-Mathf.Atan2(toTarget.y, flat.magnitude) * Mathf.Rad2Deg, _minPitch, _maxPitch);

        _yaw = _focusReturnYaw + Mathf.DeltaAngle(_focusReturnYaw, targetYaw) * weight;
        _pitch = Mathf.Lerp(_focusReturnPitch, targetPitch, weight);
    }

    private static float SmoothStep01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    // 마우스 입력으로 시점을 돌린다 (고정 중에도 동일)
    private void UpdateLookRotation()
    {
        // 게임필 멈춤(그로기 진입 등) 동안에는 회전을 늦춘다 (GameTimeController.SlowCameraLook)
        float sensitivity = _sensitivity * (GameTimeController.Instance != null ? GameTimeController.Instance.CameraLookScale : 1f);
        Vector2 look = _lookAction.ReadValue<Vector2>();

        float yawInputScale = IsLockOnActive ? 1f - _lockOnStrength : 1f;
        _yaw += look.x * sensitivity * yawInputScale;
        _pitch = Mathf.Clamp(_pitch - look.y * sensitivity, _minPitch, _maxPitch);
    }

    // 고정 대상이 화면 중앙 영역 안에 있으면 그대로 두고, 벗어나면 벗어난 만큼만 좌우를 부드럽게 보정한다
    private void KeepLockOnTargetInCenterZone()
    {
        Vector3 toTarget = _playerTargeting.LockOnPoint - _playerCameraTransform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude <= Mathf.Epsilon) return;

        float targetYaw = Quaternion.LookRotation(toTarget).eulerAngles.y;
        float offset = Mathf.DeltaAngle(_yaw, targetYaw);
        float centerZoneAngle = GetHalfHorizontalFov() * _lockOnCenterZoneRatio * (1f - _lockOnStrength);

        if (Mathf.Abs(offset) <= centerZoneAngle)
        {
            _yawVelocity = 0f;
            return;
        }

        // 대상을 화면 중앙이 아니라 중앙 영역 가장자리까지만 되돌린다
        float edgeYaw = targetYaw - Mathf.Sign(offset) * centerZoneAngle;
        float recenterSmoothTime = Mathf.Lerp(_lockOnRecenterSmoothTime, _hardLockOnRecenterSmoothTime, _lockOnStrength);
        _yaw = Mathf.SmoothDampAngle(_yaw, edgeYaw, ref _yawVelocity, recenterSmoothTime);
    }

    // 세로 시야각과 화면 비율로 가로 시야각의 절반을 구한다
    private float GetHalfHorizontalFov()
    {
        float halfVerticalRadian = _mainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad;
        return Mathf.Atan(Mathf.Tan(halfVerticalRadian) * _mainCamera.aspect) * Mathf.Rad2Deg;
    }

    // 전투 거리 단계에 맞춰 카메라 거리를 부드럽게 바꾼다
    private void UpdateCameraDistance()
    {
        _smoothedDistance = Mathf.SmoothDamp(
            _smoothedDistance,
            GetTargetDistance(),
            ref _distanceVelocity,
            _distanceSmoothTime
        );

        _skillWideOffset = Mathf.SmoothDamp(
            _skillWideOffset,
            _skillWideTarget,
            ref _skillWideVelocity,
            _skillWideSmoothTime
        );

        _thirdPersonFollow.CameraDistance = _smoothedDistance + _skillWideOffset - GetZoomPunchOffset();
    }

    public void BeginSkillWideShot()
    {
        BeginSkillWideShot(_skillWideDistanceOffset, _skillWideOutTime);
    }

    // 스킬마다 다른 거리·시간으로 카메라를 뒤로 뺀다 (쌍검 스킬처럼 범위가 넓으면 더 멀리)
    public void BeginSkillWideShot(float distanceOffset, float outTime)
    {
        _skillWideTarget = distanceOffset;
        _skillWideSmoothTime = outTime;
    }

    public void EndSkillWideShot()
    {
        EndSkillWideShot(_skillWideInTime);
    }

    public void EndSkillWideShot(float inTime)
    {
        _skillWideTarget = 0f;
        _skillWideSmoothTime = inTime;
    }

    public void PlayZoomPunch(float amount)
    {
        _zoomPunchAmount = amount;
        _zoomPunchStartTime = Time.time;
    }

    private float GetZoomPunchOffset()
    {
        float elapsed = Time.time - _zoomPunchStartTime;

        if (elapsed < _zoomPunchInDuration)
        {
            return _zoomPunchAmount * Mathf.SmoothStep(0f, 1f, elapsed / _zoomPunchInDuration);
        }

        float outElapsed = elapsed - _zoomPunchInDuration;
        if (outElapsed < _zoomPunchOutDuration)
        {
            return _zoomPunchAmount * Mathf.SmoothStep(1f, 0f, outElapsed / _zoomPunchOutDuration);
        }

        return 0f;
    }

    private float GetTargetDistance()
    {
        float distance = GetCombatRangeDistance();

        // 보스전: 보스와 멀어질수록 3.5 → 4로 넓혀 플레이어와 보스가 함께 보이게 한다
        if (_playerTargeting.TryGetBossDistance(out float bossDistance))
        {
            float farRatio = Mathf.InverseLerp(_bossCloseRange, _bossFarRange, bossDistance);
            float bossCameraDistance = Mathf.Lerp(_farCombatDistance, _nearCombatDistance, farRatio);
            distance = Mathf.Max(distance, bossCameraDistance);
        }

        return distance + _distanceOffset;
    }

    public void BeginWeaponSwitchZoom()
    {
        _distanceOffset = _weaponSwitchDistanceOffset;
    }

    public void EndWeaponSwitchZoom()
    {
        _distanceOffset = 0f;
    }

    private float GetCombatRangeDistance()
    {
        CombatRange combatRange = _playerTargeting.CombatRange;

        // 타깃 고정 중에는 대상이 감지 거리 밖이어도 전투 구도를 유지한다
        if (_playerTargeting.IsLockedOn && combatRange == CombatRange.None) combatRange = CombatRange.Far;

        switch (combatRange)
        {
            case CombatRange.Near:
                return _nearCombatDistance;
            case CombatRange.Far:
                return _farCombatDistance;
            default:
                return _exploreDistance;
        }
    }

    private static Vector3 FlattenDirection(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }
}
