using UnityEngine;

// 타깃 고정 표식. 고정한 엘리트 · 보스 위에 빛무리 색의 작은 빛 점 하나를 띄운다 (화면 UI, HUD_Canvas 안).
// - 화면 UI라 몸 · 이펙트에 가려지지 않고, 거리와 상관없이 크기가 같다
// - 고정하면 대상 위에서 천천히 나타난다. 대상을 바꾸면 새 대상 위에서 다시 천천히 나타난다
// - 붙어 있는 동안 은은하게 숨 쉬듯 밝기 · 크기가 흔들린다 (_motes에 잔빛을 넣으면 둘레를 맴돈다. 기본은 비어 있다)
// - 풀리면(직접 해제 · 대상 사망 · 멀어짐 · 보스 은신) 그 자리에서 흩어지며 사라진다
// - 연출 중이거나 대상이 화면 밖 · 카메라 뒤에 있으면 숨긴다. 일시정지 중에는 멈춘다(UnpausedTime)
// 플레이어 코드는 고치지 않고 PlayerTargeting이 공개한 값(IsLockedOn · LockOnPoint · LockOnTargetChanged)만 읽는다.
// 만들기 · 연결: Tools/HUD/타깃 고정 표식 생성 · 연결 (LockOnMarkerSetup)
[RequireComponent(typeof(CanvasGroup))]
public class UI_LockOnMarker : MonoBehaviour
{
    private enum MarkerState
    {
        Hidden,
        Appearing,
        Attached,
        Scattering
    }

    [Tooltip("빛 알갱이 묶음 (이 자리를 화면 위 대상 위치로 옮긴다)")]
    [SerializeField]
    private RectTransform _marker;

    [Tooltip("숨 쉬듯 크기가 흔들리는 빛 (가운데 점)")]
    [SerializeField]
    private RectTransform _pulse;

    [Tooltip("둘레를 맴도는 작은 잔빛 (비워 두면 점 하나만 보인다)")]
    [SerializeField]
    private RectTransform[] _motes;

    [Header("나타나기 (실제 시간, 초)")]
    [SerializeField, Min(0.01f)]
    private float _appearTime = 0.4f;

    [Header("흩어지기 (실제 시간, 초)")]
    [SerializeField, Min(0.01f)]
    private float _scatterTime = 0.3f;

    [Tooltip("흩어질 때 커지는 배율")]
    [SerializeField, Min(1f)]
    private float _scatterScale = 1.8f;

    [Header("숨 쉬기 · 잔빛")]
    [Tooltip("1초에 몇 번 숨 쉬는지")]
    [SerializeField, Min(0f)]
    private float _pulseSpeed = 0.9f;

    [SerializeField, Range(0f, 0.5f)]
    private float _pulseAmount = 0.1f;

    [Tooltip("잔빛이 도는 반지름 (캔버스 단위)")]
    [SerializeField, Min(0f)]
    private float _moteRadius = 17f;

    [Tooltip("잔빛이 한 바퀴 도는 빠르기 (rad/s)")]
    [SerializeField]
    private float _moteSpeed = 2.2f;

    [Tooltip("연출 중 · 화면 밖으로 숨기고 다시 보일 때 걸리는 시간 (실제 시간, 초)")]
    [SerializeField, Min(0.01f)]
    private float _visibilityFadeTime = 0.12f;

    [Tooltip("화면 가장자리에서 이만큼(화면 비율) 밖으로 나가면 숨긴다")]
    [SerializeField, Min(0f)]
    private float _screenMargin = 0.02f;

    private CanvasGroup _group;
    private RectTransform _root;
    private PlayerTargeting _targeting;
    private Camera _camera;

    private MarkerState _state;
    private Vector2 _position;
    private float _elapsed;
    private float _time;
    private float _visibility;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _group.blocksRaycasts = false;
        _group.interactable = false;
        _root = (RectTransform)transform;
        SetHidden();
    }

    private void OnDisable()
    {
        Unbind();
        SetHidden();
    }

    private void LateUpdate()
    {
        if (_targeting == null && !TryBind())
            return;

        float deltaTime = UnpausedTime.DeltaTime;
        _time += deltaTime;
        _elapsed += deltaTime;

        switch (_state)
        {
            case MarkerState.Appearing:
                UpdateAppearing();
                break;
            case MarkerState.Attached:
                UpdateAttached();
                break;
            case MarkerState.Scattering:
                UpdateScattering();
                break;
        }
    }

    // ---------------- 연결 ----------------

    private bool TryBind()
    {
        _targeting = FindAnyObjectByType<PlayerTargeting>();
        if (_targeting == null)
            return false;

        _targeting.LockOnTargetChanged += HandleTargetChanged;

        // 이미 고정한 채로 HUD가 켜졌으면 바로 붙인다
        if (_targeting.IsLockedOn && TryGetTargetPosition(out Vector2 position, out _))
        {
            _position = position;
            Enter(MarkerState.Attached);
        }

        return true;
    }

    private void Unbind()
    {
        if (_targeting != null)
            _targeting.LockOnTargetChanged -= HandleTargetChanged;

        _targeting = null;
    }

    private void HandleTargetChanged(Transform target)
    {
        if (target == null)
        {
            if (_state == MarkerState.Appearing || _state == MarkerState.Attached)
                Enter(MarkerState.Scattering);

            return;
        }

        // 처음 고정이든 대상을 바꿨든 새 대상 위에서 처음부터 천천히 나타난다
        _visibility = 0f;
        Enter(MarkerState.Appearing);
    }

    // ---------------- 상태 ----------------

    private void Enter(MarkerState state)
    {
        _state = state;
        _elapsed = 0f;
    }

    // 대상 위에서 투명 → 불투명으로 천천히 드러난다
    private void UpdateAppearing()
    {
        if (!TryGetTargetPosition(out Vector2 target, out bool isOnScreen))
        {
            Enter(MarkerState.Scattering);
            return;
        }

        float t = Mathf.Clamp01(_elapsed / _appearTime);
        _position = target;
        UpdateVisibility(isOnScreen);
        Apply(_visibility * EaseOutCubic(t) * 0.85f, 1f, 1f);

        if (t >= 1f)
            Enter(MarkerState.Attached);
    }

    private void UpdateAttached()
    {
        if (!TryGetTargetPosition(out Vector2 target, out bool isOnScreen))
        {
            Enter(MarkerState.Scattering);
            return;
        }

        _position = target;
        UpdateVisibility(isOnScreen);
        float breath = Mathf.Sin(_time * _pulseSpeed * Mathf.PI * 2f);
        Apply(_visibility * (0.85f + 0.15f * breath), 1f + _pulseAmount * breath, 1f);
    }

    // 마지막 자리에서 커지며 사라지고, 잔빛은 밖으로 퍼진다
    private void UpdateScattering()
    {
        float t = Mathf.Clamp01(_elapsed / _scatterTime);
        float eased = EaseOutCubic(t);
        Apply(_visibility * (1f - t), Mathf.Lerp(1f, _scatterScale, eased), Mathf.Lerp(1f, 3f, eased));

        if (t >= 1f)
            SetHidden();
    }

    private void SetHidden()
    {
        _state = MarkerState.Hidden;
        _elapsed = 0f;
        _visibility = 0f;
        if (_group != null)
            _group.alpha = 0f;
    }

    // 연출 중이거나 화면 밖이면 서서히 숨기고, 다시 보이면 서서히 드러낸다
    private void UpdateVisibility(bool isOnScreen)
    {
        bool isVisible = isOnScreen && !CinematicManager.IsAnyPlaying;
        _visibility = Mathf.MoveTowards(_visibility, isVisible ? 1f : 0f, UnpausedTime.DeltaTime / _visibilityFadeTime);
    }

    private void Apply(float alpha, float pulseScale, float moteSpread)
    {
        _group.alpha = alpha;

        if (_marker != null)
            _marker.anchoredPosition = _position;

        if (_pulse != null)
            _pulse.localScale = Vector3.one * pulseScale;

        if (_motes == null)
            return;

        for (int i = 0; i < _motes.Length; i++)
        {
            if (_motes[i] == null)
                continue;

            // 잔빛마다 각도 · 반지름 흔들림을 어긋나게 둔다
            float angle = _time * _moteSpeed + i * Mathf.PI * 2f / _motes.Length;
            float radius = _moteRadius * moteSpread * (1f + 0.2f * Mathf.Sin(_time * 3.1f + i * 1.7f));
            _motes[i].anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.6f) * radius;
        }
    }

    // ---------------- 화면 위치 ----------------

    private bool TryGetTargetPosition(out Vector2 position, out bool isOnScreen)
    {
        position = _position;
        isOnScreen = false;
        if (_targeting == null || !_targeting.IsLockedOn)
            return false;

        if (TryProject(_targeting.LockOnPoint, out Vector2 local, out isOnScreen))
            position = local;

        return true;
    }

    // 월드 위치를 이 캔버스 안 위치로 바꾼다. 카메라 뒤면 false
    private bool TryProject(Vector3 world, out Vector2 local, out bool isOnScreen)
    {
        local = Vector2.zero;
        isOnScreen = false;

        if (_camera == null)
            _camera = Camera.main;

        if (_camera == null)
            return false;

        Vector3 viewport = _camera.WorldToViewportPoint(world);
        if (viewport.z <= 0f)
            return false;

        isOnScreen = viewport.x >= -_screenMargin && viewport.x <= 1f + _screenMargin &&
                     viewport.y >= -_screenMargin && viewport.y <= 1f + _screenMargin;

        Vector3 screen = _camera.ViewportToScreenPoint(viewport);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out local);
    }

    private static float EaseOutCubic(float t)
    {
        float inverse = 1f - t;
        return 1f - inverse * inverse * inverse;
    }
}
