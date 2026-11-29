using UnityEngine;
using UnityEngine.UI;

// 체력바 아래 누적 데미지 숫자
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

    // 지금 글자 투명도(0~1)와 향하는 값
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

    // 깎인 체력만큼 더한다
    public void Add(float amount, bool isBoosted)
    {
        if (amount <= 0f || _text == null)
            return;

        // 새 누적의 첫 타격이면 강조 여부도 새로 센다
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

    // 숫자를 바로 지우고 누적을 0으로 되돌린다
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
