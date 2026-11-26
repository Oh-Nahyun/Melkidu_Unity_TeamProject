using UnityEngine;
using UnityEngine.UI;

// 체력바 아래 누적 데미지 숫자 (엘리트 · 보스 바. 잡몹 체력바에도 붙일 수 있다).
// 플레이어가 때릴 때마다(Add) 숫자에 더하고, 마지막 타격 뒤 _holdTime 동안 다음 타격이 없으면 숫자를 지우고 누적을 0으로 되돌린다.
// 공격이 이어지는 동안은 시간이 계속 처음부터 다시 세어지므로 얼마나 오래 때리든 누적은 이어진다.
// 나타날 때는 _fadeInDuration(0.1초) 안에 페이드 인, 사라질 때는 _fadeOutDuration 동안 페이드 아웃한다.
// 사라지기 시작하는 순간 누적은 0이 되고, 페이드 아웃 중에 다시 맞으면 새 누적으로 다시 페이드 인한다.
// 시간은 일시정지 중에는 멈추고, 히트 스톱 · 느린 연출과는 상관없이 실제 시간으로 흐른다(UnpausedTime).
// 숫자는 실제로 깎인 체력이다(광폭화 등으로 더 받는 데미지가 그대로 담긴다). 바인더가 체력 변화로 계산해 넘긴다.
// 비교용 강조: _highlightBoosted를 켜면 광폭화 중에 들어간 데미지가 섞인 누적은 _highlightColor로 보인다(끄면 늘 같은 색).
public class UI_DamageCounter : MonoBehaviour
{
    [SerializeField]
    private Text _text;

    [Tooltip("마지막 타격 뒤 이 시간(초, 실제 시간) 동안 다음 타격이 없으면 숫자를 지우고 누적을 0으로 되돌린다")]
    [SerializeField, Min(0.1f)]
    private float _holdTime = 2f;

    [Tooltip("처음 나타날 때 다 보이기까지 걸리는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0f)]
    private float _fadeInDuration = 0.1f;

    [Tooltip("사라질 때 다 투명해지기까지 걸리는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0f)]
    private float _fadeOutDuration = 0.4f;

    [SerializeField]
    private Color _color = new Color(0.9f, 0.84f, 0.74f, 1f);

    [Header("강조 (비교용)")]
    [Tooltip("켜면 광폭화 중에 들어간 데미지가 섞인 누적을 아래 색으로 보여 준다")]
    [SerializeField]
    private bool _highlightBoosted;

    [SerializeField]
    private Color _highlightColor = new Color(0.95f, 0.55f, 0.3f, 1f);

    private float _total;
    private float _remaining;
    private bool _hasBoosted;

    // 지금 글자 투명도(0~1)와 향하는 값. 누적 중이면 1, 사라지는 중이면 0
    private float _alpha;
    private float _targetAlpha;

    private void Awake()
    {
        Clear();
    }

    private void Update()
    {
        if (_text == null || !_text.enabled)
            return;

        float deltaTime = UnpausedTime.DeltaTime;
        if (_remaining > 0f)
        {
            _remaining -= deltaTime;
            if (_remaining <= 0f)
                BeginFadeOut();
        }

        UpdateAlpha(deltaTime);
    }

    // 깎인 체력만큼 더한다. isBoosted: 광폭화처럼 더 받는 상태에서 들어간 데미지인지
    public void Add(float amount, bool isBoosted)
    {
        if (amount <= 0f || _text == null)
            return;

        // 새 누적의 첫 타격이면 강조 여부도 새로 센다 (사라지는 동안에는 보이던 색을 유지한다)
        if (_total <= 0f)
            _hasBoosted = false;

        _total += amount;
        _hasBoosted |= isBoosted;
        _remaining = _holdTime;
        _targetAlpha = 1f;

        _text.text = Mathf.RoundToInt(_total).ToString();
        _text.enabled = true;
        ApplyColor();
    }

    // 숫자를 바로 지우고 누적을 0으로 되돌린다 (바가 새로 나타날 때 등)
    public void Clear()
    {
        ResetTotal();
        _alpha = 0f;
        _targetAlpha = 0f;
        if (_text == null)
            return;

        _text.text = string.Empty;
        _text.enabled = false;
    }

    // 2초 동안 맞지 않았다: 누적은 지금 0으로 되돌리고, 글자는 보이던 숫자 · 색 그대로 서서히 사라진다
    private void BeginFadeOut()
    {
        _total = 0f;
        _remaining = 0f;
        _targetAlpha = 0f;
    }

    private void ResetTotal()
    {
        _total = 0f;
        _remaining = 0f;
        _hasBoosted = false;
    }

    private void UpdateAlpha(float deltaTime)
    {
        float duration = _targetAlpha > _alpha ? _fadeInDuration : _fadeOutDuration;
        _alpha = duration > 0f ? Mathf.MoveTowards(_alpha, _targetAlpha, deltaTime / duration) : _targetAlpha;

        // 다 사라지면 끈다
        if (_alpha <= 0f && _targetAlpha <= 0f)
        {
            _text.text = string.Empty;
            _text.enabled = false;
            return;
        }

        // 플레이 중에 인스펙터에서 강조를 켜고 꺼 비교할 수 있게 매 프레임 색을 맞춘다
        ApplyColor();
    }

    private void ApplyColor()
    {
        Color color = _highlightBoosted && _hasBoosted ? _highlightColor : _color;
        color.a *= _alpha;
        _text.color = color;
    }
}
