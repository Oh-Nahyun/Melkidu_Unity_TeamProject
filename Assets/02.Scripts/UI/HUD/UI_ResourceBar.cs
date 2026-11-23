using UnityEngine;
using UnityEngine.UI;

// 체력·스테미나·엘리트 체력처럼 비율로 차는 바.
// 채움 양, 깎인 만큼 잠깐 남았다가 빠지는 잔상, 채움 끝에 붙는 빛의 위치를 갱신한다.
// 회색 구간(_guard)이 있으면 채움 뒤에 회색 체력(가드로 깎여 패링으로 되찾을 수 있는 체력)만큼 남겨 보여 준다.
// 회복 미리보기(_healPreview)가 있으면 회복할 때 회복될 만큼 먼저 보여 주고, 채움이 그 안으로 차오른다(잔상의 반대).
// 흔들림·회복 빛 같은 움직임은 애니메이션 클립이 담당하고, 여기서는 트리거만 보낸다.
public class UI_ResourceBar : MonoBehaviour
{
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int HealHash = Animator.StringToHash("Heal");

    // 이보다 작게 오르면 회복 연출 없이 바로 채운다(소수점 오차 무시)
    private const float HealMinAmount = 0.001f;

    [SerializeField]
    private Image _fill;

    [Tooltip("깎인 만큼 잠깐 남는 잔상. 없으면 비워 둔다")]
    [SerializeField]
    private Image _chip;

    [Tooltip("채움 뒤에 남는 회색 구간 (회색 체력). 없으면 비워 둔다")]
    [SerializeField]
    private Image _guard;

    [Tooltip("회복될 만큼 먼저 보여 주는 구간. 비워 두면 회복할 때 바로 채운다(스테미나 등)")]
    [SerializeField]
    private Image _healPreview;

    [Tooltip("채움 끝에 붙는 빛. 바와 같은 부모 아래에서 왼쪽 가운데를 기준으로 둔다")]
    [SerializeField]
    private RectTransform _edgeGlow;

    [Tooltip("맞았을 때 흔들림, 회복할 때 빛 클립을 재생하는 Animator")]
    [SerializeField]
    private Animator _shakeAnimator;

    [Tooltip("잔상이 줄어들기 시작하기까지 기다리는 시간(초)")]
    [SerializeField]
    private float _chipDelay = 0.4f;

    [Tooltip("잔상이 다 줄어드는 데 걸리는 시간(초)")]
    [SerializeField]
    private float _chipDuration = 0.5f;

    [Tooltip("회복 미리보기가 뜬 뒤 채움이 차오르기 시작하기까지 기다리는 시간(초). 회복 클립과 맞춘다")]
    [SerializeField]
    private float _healDelay = 0.18f;

    [Tooltip("채움이 회복 미리보기 끝까지 차오르는 데 걸리는 시간(초). 회복 클립과 맞춘다")]
    [SerializeField]
    private float _healDuration = 0.55f;

    [Tooltip("이 값 이상이면 가득 찬 것으로 보고 끝 빛을 숨긴다")]
    [SerializeField]
    private float _fullThreshold = 0.995f;

    private float _value = 1f;
    private float _fillValue = 1f;
    private float _chipValue = 1f;
    private float _chipStartValue = 1f;
    private float _chipElapsed;
    private bool _isHealing;
    private float _healStartValue;
    private float _healElapsed;

    public float Value => _value;

    // 채움 색. 보스 2페이즈처럼 바 색을 바꿀 때 쓴다
    public Color FillColor
    {
        get => _fill != null ? _fill.color : Color.white;
        set
        {
            if (_fill != null)
                _fill.color = value;
        }
    }

    private void Awake()
    {
        SetImmediate(_value);
    }

    // 잔상·회복 연출 없이 바로 값을 맞춘다. 등장하거나 다시 채울 때 쓴다.
    public void SetImmediate(float normalized)
    {
        _value = Mathf.Clamp01(normalized);
        _fillValue = _value;
        _chipValue = _value;
        _chipStartValue = _value;
        _isHealing = false;
        ApplyFill();
        ApplyChip();
        ApplyHealPreview();
    }

    // 값을 바꾼다. 줄어들면 줄어든 만큼 잔상이 남고, 늘어나면(회복 미리보기가 있을 때) 미리보기 안으로 차오른다.
    public void SetValue(float normalized)
    {
        float next = Mathf.Clamp01(normalized);
        if (next < _value)
            StartDecrease(next);
        else if (next > _value + HealMinAmount && _healPreview != null)
            StartHeal(next);
        else
            SetFillDirect(next);

        ApplyFill();
        ApplyChip();
        ApplyHealPreview();
    }

    // 회색 구간의 끝을 맞춘다 (0~1, 채움 + 회색 체력). 채움보다 작으면 채움에 가려 보이지 않는다
    public void SetGuard(float normalized)
    {
        if (_guard != null)
            _guard.fillAmount = Mathf.Clamp01(normalized);
    }

    // 맞았을 때 바를 흔든다.
    public void PlayHitShake()
    {
        if (_shakeAnimator != null)
            _shakeAnimator.SetTrigger(HitHash);
    }

    private void StartDecrease(float next)
    {
        // 회복 중에 맞으면 회복 연출을 멈추고, 보이던 채움부터 잔상을 남긴다
        _isHealing = false;
        _chipStartValue = Mathf.Max(_chipValue, _fillValue);
        _chipValue = _chipStartValue;
        _chipElapsed = 0f;
        _value = next;
        _fillValue = next;
    }

    private void StartHeal(float next)
    {
        _healStartValue = _fillValue;
        _healElapsed = 0f;
        _isHealing = true;
        _value = next;
        _chipValue = Mathf.Min(_chipValue, _fillValue);
        if (_shakeAnimator != null)
            _shakeAnimator.SetTrigger(HealHash);
    }

    private void SetFillDirect(float next)
    {
        _value = next;
        if (!_isHealing)
            _fillValue = next;

        if (_chipValue < next)
            _chipValue = next;
    }

    private void Update()
    {
        if (_isHealing)
            TickHeal();

        if (_chipValue > _fillValue)
            TickChip();
    }

    private void TickHeal()
    {
        _healElapsed += Time.deltaTime;
        float t = _healDuration > 0f ? Mathf.Clamp01((_healElapsed - _healDelay) / _healDuration) : 1f;
        _fillValue = Mathf.Lerp(_healStartValue, _value, Mathf.SmoothStep(0f, 1f, t));
        if (t >= 1f)
            _isHealing = false;

        ApplyFill();
    }

    private void TickChip()
    {
        _chipElapsed += Time.deltaTime;
        float t = _chipDuration > 0f ? Mathf.Clamp01((_chipElapsed - _chipDelay) / _chipDuration) : 1f;
        _chipValue = Mathf.Lerp(_chipStartValue, _fillValue, Mathf.SmoothStep(0f, 1f, t));
        ApplyChip();
    }

    private void ApplyFill()
    {
        if (_fill != null)
            _fill.fillAmount = _fillValue;

        if (_edgeGlow == null || _fill == null)
            return;

        bool isVisible = _fillValue > 0f && _fillValue < _fullThreshold;
        _edgeGlow.gameObject.SetActive(isVisible);
        float width = _fill.rectTransform.rect.width;
        _edgeGlow.anchoredPosition = new Vector2(width * _fillValue, _edgeGlow.anchoredPosition.y);
    }

    private void ApplyChip()
    {
        if (_chip != null)
            _chip.fillAmount = _chipValue;
    }

    // 미리보기는 목표값까지 채워 두고, 보이고 사라지는 건 회복 클립(알파)이 맡는다
    private void ApplyHealPreview()
    {
        if (_healPreview != null)
            _healPreview.fillAmount = _value;
    }
}
