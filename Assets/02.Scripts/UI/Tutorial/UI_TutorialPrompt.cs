using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 튜토리얼의 할 일 안내 (화면 왼쪽). 왼쪽 끝에서 오른쪽으로 옅어지는 어두운 띠 위에
// 분류 · 단계 점 · 제목 · 할 일 · 조작 키 · 진행 막대를 보여 준다.
// - 단계가 바뀌면 이전 안내가 옅어지고, 새 안내가 왼쪽에서 밀려 들어온다
// - 진행 막대는 부드럽게 차오르고, 해내면 막대 옆 진행도 글자가 "완료"로 바뀌며 금빛 선이 한 번 빛난다
// 실제 시간으로 움직인다 (팝업으로 게임이 멈춰 있어도 진행된다). 조작을 막지 않는다.
[RequireComponent(typeof(CanvasGroup))]
public class UI_TutorialPrompt : MonoBehaviour
{
    [SerializeField] private RectTransform _content;
    [SerializeField] private Text _category;
    [SerializeField] private Text _title;
    [SerializeField] private Text _task;
    [SerializeField] private UI_TutorialKeyRow _keys;

    [Header("단계 점")]
    [SerializeField] private RectTransform _dotRow;

    [Tooltip("단계 점 원본 (꺼 둔다)")]
    [SerializeField] private Image _dotTemplate;

    [SerializeField] private Color _dotDoneColor = new Color(0.91f, 0.8f, 0.55f, 1f);
    [SerializeField] private Color _dotCurrentColor = new Color(1f, 0.86f, 0.5f, 1f);
    [SerializeField] private Color _dotPendingColor = new Color(0.5f, 0.45f, 0.4f, 0.55f);
    [SerializeField, Min(1f)] private float _dotCurrentScale = 1.5f;

    [Header("진행")]
    [SerializeField] private Image _progressFill;
    [SerializeField] private Text _progress;

    [Tooltip("진행 막대가 차오르는 속도 (1초에 막대 전체의 몇 배)")]
    [SerializeField, Min(0.1f)] private float _fillSpeed = 2.5f;

    [Header("완료")]
    [SerializeField] private CanvasGroup _complete;

    [Tooltip("완료할 때 한 번 빛나는 금빛 선")]
    [SerializeField] private Graphic _accentLine;

    [SerializeField] private Color _titleColor = new Color(0.91f, 0.8f, 0.55f, 1f);
    [SerializeField] private Color _titleCompleteColor = new Color(1f, 0.9f, 0.62f, 1f);

    [Header("시간 (실제 시간, 초)")]
    [SerializeField, Min(0f)] private float _fadeOutTime = 0.18f;
    [SerializeField, Min(0f)] private float _slideInTime = 0.4f;
    [SerializeField] private float _slideDistance = 48f;
    [SerializeField, Min(0f)] private float _completeTime = 0.45f;
    [SerializeField, Min(0f)] private float _hideTime = 0.35f;

    private readonly List<Image> _dots = new List<Image>();

    private CanvasGroup _canvasGroup;
    private Vector2 _contentPosition;
    private float _accentAlpha;
    private Color _progressColor = Color.white;
    private float _targetRatio;
    private float _shownRatio;
    private string _progressText = string.Empty;

    // 이전 안내가 사라지는 중이면 새 진행도를 바로 그리지 않고 들고 있다가, 새 안내가 들어올 때 그린다
    private bool _isSwapping;
    private Coroutine _routine;
    private Coroutine _completeRoutine;

    private void Awake()
    {
        _canvasGroup = GetComponent<CanvasGroup>();
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.alpha = 0f;

        if (_content != null)
            _contentPosition = _content.anchoredPosition;

        if (_accentLine != null)
            _accentAlpha = _accentLine.color.a;

        if (_progress != null)
            _progressColor = _progress.color;

        if (_dotTemplate != null)
            _dotTemplate.gameObject.SetActive(false);

        SetCompleteVisible(0f, 1f);
    }

    private void Update()
    {
        if (_isSwapping || _progressFill == null || Mathf.Approximately(_shownRatio, _targetRatio))
            return;

        _shownRatio = Mathf.MoveTowards(_shownRatio, _targetRatio, _fillSpeed * Time.unscaledDeltaTime);
        _progressFill.fillAmount = _shownRatio;
    }

    // stepIndex: 0부터. stepIndex == stepCount면 모든 단계를 마친 것으로 본다
    public void Show(string category, string title, string task, IReadOnlyList<string> keys, int stepIndex, int stepCount)
    {
        StopRoutine(ref _completeRoutine);
        StopRoutine(ref _routine);
        _progressText = string.Empty;
        _targetRatio = 0f;
        _isSwapping = true;
        _routine = StartCoroutine(ShowRoutine(category, title, task, keys, stepIndex, stepCount));
    }

    // ratio: 0 ~ 1 (진행 막대)
    public void SetProgress(string progress, float ratio)
    {
        _progressText = progress ?? string.Empty;
        _targetRatio = Mathf.Clamp01(ratio);
        if (!_isSwapping)
            SetText(_progress, _progressText);
    }

    public void ShowComplete()
    {
        _targetRatio = 1f;
        StopRoutine(ref _completeRoutine);
        if (isActiveAndEnabled)
        {
            _completeRoutine = StartCoroutine(CompleteRoutine());
        }
        else
        {
            SetCompleteVisible(1f, 1f);
            SetProgressAlpha(0f);
        }
    }

    public void Hide()
    {
        StopRoutine(ref _completeRoutine);
        StopRoutine(ref _routine);
        _isSwapping = false;
        if (isActiveAndEnabled)
            _routine = StartCoroutine(FadeRoutine(0f, _hideTime));
        else
            _canvasGroup.alpha = 0f;
    }

    // ---------------- 연출 ----------------

    private IEnumerator ShowRoutine(string category, string title, string task, IReadOnlyList<string> keys, int stepIndex, int stepCount)
    {
        if (_canvasGroup.alpha > 0.01f)
            yield return FadeRoutine(0f, _fadeOutTime);

        SetText(_category, category);
        SetText(_title, title);
        SetText(_task, task);
        SetText(_progress, _progressText);
        if (_title != null)
            _title.color = _titleColor;

        if (_keys != null)
            _keys.SetKeys(keys);

        UpdateDots(stepIndex, stepCount);
        SetCompleteVisible(0f, 1f);
        SetAccentGlow(0f);
        SetProgressAlpha(1f);

        _shownRatio = 0f;
        if (_progressFill != null)
            _progressFill.fillAmount = 0f;

        _isSwapping = false;

        float elapsed = 0f;
        while (elapsed < _slideInTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = EaseOutCubic(Mathf.Clamp01(elapsed / _slideInTime));
            _canvasGroup.alpha = t;
            SetContentOffset((1f - t) * -_slideDistance);
            yield return null;
        }

        _canvasGroup.alpha = 1f;
        SetContentOffset(0f);
        _routine = null;
    }

    private IEnumerator FadeRoutine(float target, float duration)
    {
        float start = _canvasGroup.alpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _canvasGroup.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        _canvasGroup.alpha = target;
    }

    // "완료"가 커진 상태에서 줄어들며 떠오르고, 금빛 선이 한 번 밝아졌다 돌아온다
    private IEnumerator CompleteRoutine()
    {
        float elapsed = 0f;
        while (elapsed < _completeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _completeTime);
            float eased = EaseOutCubic(t);
            SetCompleteVisible(eased, Mathf.Lerp(1.6f, 1f, eased));
            SetProgressAlpha(1f - eased);
            SetAccentGlow(Mathf.Sin(t * Mathf.PI));
            if (_title != null)
                _title.color = Color.Lerp(_titleColor, _titleCompleteColor, eased);

            yield return null;
        }

        SetCompleteVisible(1f, 1f);
        SetProgressAlpha(0f);
        SetAccentGlow(0f);
        _completeRoutine = null;
    }

    private void UpdateDots(int stepIndex, int stepCount)
    {
        if (_dotRow == null || _dotTemplate == null)
            return;

        while (_dots.Count < stepCount)
        {
            Image dot = Instantiate(_dotTemplate, _dotRow);
            dot.name = $"Dot{_dots.Count + 1}";
            _dots.Add(dot);
        }

        for (int i = 0; i < _dots.Count; i++)
        {
            Image dot = _dots[i];
            bool isUsed = i < stepCount;
            dot.gameObject.SetActive(isUsed);
            if (!isUsed)
                continue;

            bool isCurrent = i == stepIndex;
            dot.color = i < stepIndex ? _dotDoneColor : isCurrent ? _dotCurrentColor : _dotPendingColor;
            dot.rectTransform.localScale = Vector3.one * (isCurrent ? _dotCurrentScale : 1f);
        }
    }

    private void SetCompleteVisible(float alpha, float scale)
    {
        if (_complete == null)
            return;

        _complete.alpha = alpha;
        _complete.transform.localScale = Vector3.one * scale;
    }

    // 완료가 뜨면 진행도 글자는 같은 자리에서 사라진다
    private void SetProgressAlpha(float alpha)
    {
        if (_progress == null)
            return;

        Color color = _progressColor;
        color.a *= alpha;
        _progress.color = color;
    }

    // glow 0 = 평소 밝기, 1 = 가장 밝게
    private void SetAccentGlow(float glow)
    {
        if (_accentLine == null)
            return;

        Color color = _accentLine.color;
        color.a = Mathf.Lerp(_accentAlpha, 1f, glow);
        _accentLine.color = color;
        _accentLine.rectTransform.localScale = new Vector3(1f + glow * 0.15f, 1f + glow, 1f);
    }

    private void SetContentOffset(float x)
    {
        if (_content != null)
            _content.anchoredPosition = _contentPosition + new Vector2(x, 0f);
    }

    private void StopRoutine(ref Coroutine routine)
    {
        if (routine == null)
            return;

        StopCoroutine(routine);
        routine = null;
    }

    private static float EaseOutCubic(float t)
    {
        float inverse = 1f - t;
        return 1f - inverse * inverse * inverse;
    }

    private static void SetText(Text label, string text)
    {
        if (label != null)
            label.text = text;
    }
}
