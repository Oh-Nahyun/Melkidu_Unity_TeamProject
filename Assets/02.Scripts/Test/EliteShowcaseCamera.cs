using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 엘리트 공격 시연 씬 전용 카메라. 엘리트 한 마리를 가까이에서 크게 보여준다.
// - A / D 또는 ← / → : 이전 / 다음 공격(엘리트)으로 전환
// - 마우스 드래그(왼쪽 또는 오른쪽 버튼) : 엘리트 주위를 돌며 원하는 각도에서 보기
// - 마우스 휠 : 줌 인 / 줌 아웃
// 씬의 EliteAttackShowcase 를 공격 번호 순으로 모아 차례로 보여준다. Main Camera 에 붙인다.
// 바라보는 높이와 거리는 엘리트 크기 1 기준 값이다. 보고 있는 엘리트의 크기 배율을 곱하므로 크기가 바뀌어도 같은 구도로 보인다.
[RequireComponent(typeof(Camera))]
public class EliteShowcaseCamera : MonoBehaviour
{
    // 화면 왼쪽 위 안내 글자 영역(픽셀).
    private const float GuiMargin = 10f;
    private const float GuiWidth = 520f;
    private const float GuiLineHeight = 24f;

    // 카메라가 꺼질 때 되돌릴 기본 재생 속도
    private const float NormalTimeScale = 1f;

    [Header("시작")]
    [Tooltip("처음 보여줄 공격 번호 (0 = Attack01)")]
    [SerializeField] private int _startIndex;

    [Header("궤도")]
    [Tooltip("바라보는 점의 높이 (엘리트 발밑 기준, m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다. 크기 1 엘리트는 약 1.8m 다.")]
    [SerializeField] private float _pivotHeight = 1f;

    [Tooltip("처음 거리 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _distance = 3f;

    [Tooltip("가장 가까이 당길 수 있는 거리 (m). 엘리트 크기 1 기준.")]
    [SerializeField] private float _minDistance = 1.3f;

    [Tooltip("가장 멀리 물러날 수 있는 거리 (m). 엘리트 크기 1 기준.")]
    [SerializeField] private float _maxDistance = 10f;

    [Tooltip("처음 내려다보는 각도 (도)")]
    [SerializeField] private float _pitch = 12f;

    [SerializeField] private float _minPitch = -10f;
    [SerializeField] private float _maxPitch = 80f;

    [Header("조작")]
    [Tooltip("마우스 이동 1픽셀당 회전 각도 (도)")]
    [SerializeField] private float _rotateSensitivity = 0.2f;

    [Tooltip("휠 한 칸당 거리 변화 (m). 엘리트 크기 1 기준.")]
    [SerializeField] private float _zoomStep = 0.5f;

    [Tooltip("다른 엘리트로 넘어갈 때 카메라가 따라가는 빠르기. 클수록 빠르다.")]
    [SerializeField] private float _followSharpness = 8f;

    [Tooltip("켜면 버튼을 누르지 않고 마우스를 움직이기만 해도 회전한다.")]
    [SerializeField] private bool _rotateWithoutButton;

    [Header("공격 반복")]
    [Tooltip("켜면 씬의 모든 시연 엘리트가 아래 공통 간격을 쓴다. 끄면 엘리트마다 정한 간격을 쓴다.")]
    [SerializeField] private bool _useSharedInterval = true;

    [Tooltip("공격이 끝나고 다음 예고까지 기다리는 시간(초). 플레이 중에 바꾸면 다음 반복부터 적용된다.")]
    [SerializeField, Min(0f)] private float _sharedInterval = 3f;

    [Header("재생 속도")]
    [Tooltip("시연 씬 전체 재생 속도 (Time.timeScale). 1 = 정상, 0.25 = 4배 느리게. 플레이 중에 바꾸면 바로 적용된다.")]
    [SerializeField, Range(0.05f, 2f)] private float _playbackSpeed = 1f;

    private readonly List<EliteAttackShowcase> _targets = new List<EliteAttackShowcase>();

    private int _index;
    private float _yaw;
    private Vector3 _pivot;

    // 지금 화면에 적용 중인 엘리트 크기 배율. 다른 엘리트로 넘어갈 때 바라보는 점과 함께 부드럽게 따라간다.
    private float _sizeScale = 1f;
    private GUIStyle _guiStyle;

    private void Start()
    {
        _targets.AddRange(FindObjectsByType<EliteAttackShowcase>(FindObjectsSortMode.None));
        _targets.Sort((a, b) => a.AttackIndex.CompareTo(b.AttackIndex));

        if (_targets.Count == 0)
        {
            Debug.LogWarning("[EliteShowcaseCamera] 씬에 EliteAttackShowcase 가 없습니다.", this);
            enabled = false;
            return;
        }

        ApplySharedInterval();
        ApplyPlaybackSpeed();
        _index = Mathf.Clamp(_startIndex, 0, _targets.Count - 1);

        // 엘리트 정면에서 바라보며 시작한다.
        Transform target = _targets[_index].transform;
        _yaw = Quaternion.LookRotation(-target.forward).eulerAngles.y;
        _pivot = GetPivot(_targets[_index]);
        _sizeScale = _targets[_index].SizeScale;
        ApplyTransform();
    }

    // 플레이 중 인스펙터에서 바꾼 값을 바로 넘겨준다.
    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            ApplySharedInterval();
            ApplyPlaybackSpeed();
        }
    }

    private void OnDisable()
    {
        Time.timeScale = NormalTimeScale;
    }

    private void ApplyPlaybackSpeed()
    {
        Time.timeScale = _playbackSpeed;
    }

    private void ApplySharedInterval()
    {
        foreach (EliteAttackShowcase target in _targets)
        {
            if (target != null)
            {
                target.SetIntervalOverride(_useSharedInterval, _sharedInterval);
            }
        }
    }

    private void Update()
    {
        HandleSwitch();
        HandleRotate();
        HandleZoom();
    }

    private void LateUpdate()
    {
        EliteAttackShowcase target = _targets[_index];
        // 느린 재생 중에도 카메라는 정상 속도로 따라간다.
        float t = 1f - Mathf.Exp(-_followSharpness * Time.unscaledDeltaTime);
        _pivot = Vector3.Lerp(_pivot, GetPivot(target), t);
        _sizeScale = Mathf.Lerp(_sizeScale, target.SizeScale, t);
        ApplyTransform();
    }

    private void HandleSwitch()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame)
        {
            _index = (_index - 1 + _targets.Count) % _targets.Count;
        }
        else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
        {
            _index = (_index + 1) % _targets.Count;
        }
    }

    private void HandleRotate()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        bool dragging = mouse.leftButton.isPressed || mouse.rightButton.isPressed;
        if (!_rotateWithoutButton && !dragging)
            return;

        Vector2 delta = mouse.delta.ReadValue();
        _yaw += delta.x * _rotateSensitivity;
        _pitch = Mathf.Clamp(_pitch - delta.y * _rotateSensitivity, _minPitch, _maxPitch);
    }

    private void HandleZoom()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        // Input System 설정(Scroll Delta Behavior = Uniform)이 휠 한 칸을 이미 1 로 맞춰 준다. 여기서 다시 나누지 않는다.
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Approximately(scroll, 0f))
            return;

        _distance = Mathf.Clamp(_distance - scroll * _zoomStep, _minDistance, _maxDistance);
    }

    private Vector3 GetPivot(EliteAttackShowcase target)
    {
        return target.transform.position + Vector3.up * (_pivotHeight * target.SizeScale);
    }

    private void ApplyTransform()
    {
        var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        transform.SetPositionAndRotation(_pivot - rotation * Vector3.forward * (_distance * _sizeScale), rotation);
    }

    private void OnGUI()
    {
        if (_targets.Count == 0)
            return;

        _guiStyle ??= new GUIStyle(GUI.skin.label)
        {
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white },
        };

        EliteAttackShowcase current = _targets[_index];
        string title = string.IsNullOrEmpty(current.Label) ? current.name : current.Label;

        GUI.Label(new Rect(GuiMargin, GuiMargin, GuiWidth, GuiLineHeight), $"[{_index + 1}/{_targets.Count}] {title}", _guiStyle);
        GUI.Label(new Rect(GuiMargin, GuiMargin + GuiLineHeight, GuiWidth, GuiLineHeight), $"A/D, ←/→: 공격 전환   마우스 드래그: 회전   휠: 줌   재생 속도 x{Time.timeScale:0.##}", _guiStyle);
    }
}
