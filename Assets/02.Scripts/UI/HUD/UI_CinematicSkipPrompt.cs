using UnityEngine;
using UnityEngine.UI;

// 연출 건너뛰기 화면
public class UI_CinematicSkipPrompt : MonoBehaviour
{
    [SerializeField]
    private CanvasGroup _hint;

    [Tooltip("화면 전체를 덮는 검은 그림. 건너뛸 때만 보인다")]
    [SerializeField]
    private Image _fade;

    [SerializeField, Min(0.01f)]
    private float _fadeInDuration = 0.15f;

    [SerializeField, Min(0.01f)]
    private float _fadeOutDuration = 0.25f;

    private float _targetAlpha;

    private void Awake()
    {
        if (_hint != null)
            _hint.alpha = 0f;

        SetFade(0f);
    }

    public void Show()
    {
        _targetAlpha = 1f;
    }

    public void Hide()
    {
        _targetAlpha = 0f;
    }

    // 검은 막의 투명도 (0이면 끈다)
    public void SetFade(float alpha)
    {
        if (_fade == null)
            return;

        Color color = _fade.color;
        color.a = alpha;
        _fade.color = color;
        _fade.enabled = alpha > 0f;
    }

    private void Update()
    {
        if (_hint == null || Mathf.Approximately(_hint.alpha, _targetAlpha))
            return;

        float duration = _targetAlpha > _hint.alpha ? _fadeInDuration : _fadeOutDuration;
        _hint.alpha = Mathf.MoveTowards(_hint.alpha, _targetAlpha, Time.unscaledDeltaTime / duration);
    }
}
