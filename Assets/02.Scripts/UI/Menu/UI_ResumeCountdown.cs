using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 일시정지에서 "계속하기"를 고르면 나오는 카운트다운 (3 → 2 → 1).
// 서서히 나타나며(Fade In) 세기 시작하고, 숫자가 바뀔 때마다 숫자가 살짝 커졌다 돌아온다. 금빛 원은 남은 시간만큼 줄어든다.
// 다 세면 onFinished를 부르고(여기서 게임이 다시 움직인다) 흐려지며 사라진다(Fade Out).
// 게임이 멈춘 동안 흐르므로 실제 시간을 쓴다.
[RequireComponent(typeof(CanvasGroup))]
public class UI_ResumeCountdown : MonoBehaviour
{
    [SerializeField]
    private Text _number;

    [Tooltip("남은 시간만큼 남는 원. Filled · Radial 360 · 위에서 시계 방향")]
    [SerializeField]
    private Image _ring;

    [Tooltip("아래의 작은 숫자 줄 (3 · 2 · 1 순서). 지금 숫자만 밝힌다")]
    [SerializeField]
    private Text[] _steps;

    [Tooltip("세는 시간 (초)")]
    [SerializeField, Min(1)]
    private int _seconds = 3;

    [SerializeField, Min(0f)]
    private float _fadeInDuration = 0.3f;

    [SerializeField, Min(0f)]
    private float _fadeOutDuration = 0.5f;

    [Tooltip("숫자가 바뀔 때 이 크기에서 1로 줄어든다")]
    [SerializeField, Min(1f)]
    private float _numberPunchScale = 1.18f;

    [SerializeField, Min(0f)]
    private float _numberPunchDuration = 0.25f;

    [SerializeField]
    private Color _activeStepColor = new Color(0.91f, 0.78f, 0.494f, 1f);

    [SerializeField]
    private Color _idleStepColor = new Color(0.882f, 0.839f, 0.745f, 0.35f);

    private CanvasGroup _group;
    private Coroutine _routine;

    public bool IsPlaying => _routine != null;

    // 꺼진 채로 Cancel이 먼저 불려도 쓸 수 있게 처음 쓸 때 찾는다
    private CanvasGroup Group
    {
        get
        {
            if (_group == null)
                _group = GetComponent<CanvasGroup>();

            return _group;
        }
    }

    private void Awake()
    {
        Group.alpha = 0f;
    }

    private void OnDisable()
    {
        StopRoutine();
    }

    // 처음부터 센다. 다 세면 onFinished를 부르고 사라진다
    public void Play(Action onFinished)
    {
        StopRoutine();
        gameObject.SetActive(true);
        _routine = StartCoroutine(PlayRoutine(onFinished));
    }

    // 세던 것을 멈추고 바로 숨긴다. onFinished는 부르지 않는다
    public void Cancel()
    {
        StopRoutine();
        HideImmediately();
    }

    private IEnumerator PlayRoutine(Action onFinished)
    {
        Group.alpha = 0f;
        int shown = -1;
        float elapsed = 0f;
        while (elapsed < _seconds)
        {
            float remaining = _seconds - elapsed;
            int current = Mathf.CeilToInt(remaining);
            if (current != shown)
            {
                shown = current;
                ShowNumber(current);
            }

            Group.alpha = Ratio(elapsed, _fadeInDuration);
            if (_ring != null)
                _ring.fillAmount = remaining / _seconds;

            // 숫자는 남은 시간이 그 숫자 아래로 내려갈 때 바뀌므로, 바뀐 뒤 흐른 시간은 shown - remaining
            float punch = 1f - Ratio(shown - remaining, _numberPunchDuration);
            if (_number != null)
                _number.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, _numberPunchScale, punch * punch);

            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        if (_ring != null)
            _ring.fillAmount = 0f;

        onFinished?.Invoke();

        float start = Group.alpha;
        float fade = 0f;
        while (fade < _fadeOutDuration)
        {
            fade += Time.unscaledDeltaTime;
            Group.alpha = Mathf.Lerp(start, 0f, Ratio(fade, _fadeOutDuration));
            yield return null;
        }

        _routine = null;
        HideImmediately();
    }

    private void ShowNumber(int value)
    {
        if (_number != null)
            _number.text = value.ToString();

        if (_steps == null)
            return;

        // 줄은 큰 숫자부터 놓여 있어 (3 · 2 · 1) 지금 숫자의 자리는 _seconds - value
        int activeIndex = _seconds - value;
        for (int i = 0; i < _steps.Length; i++)
        {
            if (_steps[i] != null)
                _steps[i].color = i == activeIndex ? _activeStepColor : _idleStepColor;
        }
    }

    private void StopRoutine()
    {
        if (_routine == null)
            return;

        StopCoroutine(_routine);
        _routine = null;
    }

    private void HideImmediately()
    {
        Group.alpha = 0f;
        if (_number != null)
            _number.rectTransform.localScale = Vector3.one;

        gameObject.SetActive(false);
    }

    private static float Ratio(float elapsed, float duration)
    {
        return duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
    }
}
