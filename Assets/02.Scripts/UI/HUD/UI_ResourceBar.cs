using UnityEngine;
using UnityEngine.UI;

// 체력·스테미나·엘리트 체력처럼 비율로 차는 바.
// 채움 양, 깎인 만큼 잠깐 남았다가 빠지는 잔상, 채움 끝에 붙는 빛의 위치를 갱신한다.
// 흔들림 같은 움직임은 애니메이션 클립이 담당하고, 여기서는 트리거만 보낸다.
public class UI_ResourceBar : MonoBehaviour
{
    private static readonly int HitHash = Animator.StringToHash("Hit");

    [SerializeField]
    private Image _fill;

    [Tooltip("깎인 만큼 잠깐 남는 잔상. 없으면 비워 둔다")]
    [SerializeField]
    private Image _chip;

    [Tooltip("채움 끝에 붙는 빛. 바와 같은 부모 아래에서 왼쪽 가운데를 기준으로 둔다")]
    [SerializeField]
    private RectTransform _edgeGlow;

    [Tooltip("맞았을 때 흔들림 클립을 재생하는 Animator")]
    [SerializeField]
    private Animator _shakeAnimator;

    [Tooltip("잔상이 줄어들기 시작하기까지 기다리는 시간(초)")]
    [SerializeField]
    private float _chipDelay = 0.4f;

    [Tooltip("잔상이 다 줄어드는 데 걸리는 시간(초)")]
    [SerializeField]
    private float _chipDuration = 0.5f;

    [Tooltip("이 값 이상이면 가득 찬 것으로 보고 끝 빛을 숨긴다")]
    [SerializeField]
    private float _fullThreshold = 0.995f;

    private float _value = 1f;
    private float _chipValue = 1f;
    private float _chipStartValue = 1f;
    private float _chipElapsed;

    public float Value => _value;

    private void Awake()
    {
        SetImmediate(_value);
    }

    // 잔상 없이 바로 값을 맞춘다. 등장하거나 다시 채울 때 쓴다.
    public void SetImmediate(float normalized)
    {
        _value = Mathf.Clamp01(normalized);
        _chipValue = _value;
        _chipStartValue = _value;
        ApplyFill();
        ApplyChip();
    }

    // 값을 바꾼다. 줄어들면 줄어든 만큼 잔상이 남는다.
    public void SetValue(float normalized)
    {
        float next = Mathf.Clamp01(normalized);
        if (next < _value)
        {
            _chipStartValue = Mathf.Max(_chipValue, _value);
            _chipValue = _chipStartValue;
            _chipElapsed = 0f;
        }
        else if (_chipValue < next)
        {
            _chipValue = next;
        }

        _value = next;
        ApplyFill();
        ApplyChip();
    }

    // 맞았을 때 바를 흔든다.
    public void PlayHitShake()
    {
        if (_shakeAnimator != null)
            _shakeAnimator.SetTrigger(HitHash);
    }

    private void Update()
    {
        if (_chipValue <= _value)
            return;

        _chipElapsed += Time.deltaTime;
        float t = _chipDuration > 0f ? Mathf.Clamp01((_chipElapsed - _chipDelay) / _chipDuration) : 1f;
        _chipValue = Mathf.Lerp(_chipStartValue, _value, Mathf.SmoothStep(0f, 1f, t));
        ApplyChip();
    }

    private void ApplyFill()
    {
        if (_fill != null)
            _fill.fillAmount = _value;

        if (_edgeGlow == null || _fill == null)
            return;

        bool isVisible = _value > 0f && _value < _fullThreshold;
        _edgeGlow.gameObject.SetActive(isVisible);
        float width = _fill.rectTransform.rect.width;
        _edgeGlow.anchoredPosition = new Vector2(width * _value, _edgeGlow.anchoredPosition.y);
    }

    private void ApplyChip()
    {
        if (_chip != null)
            _chip.fillAmount = _chipValue;
    }
}
