using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 튜토리얼 팝업 (소울류 방식)
[RequireComponent(typeof(CanvasGroup))]
public class UI_TutorialPopup : MonoBehaviour
{
    [SerializeField] private RectTransform _column;
    [SerializeField] private Text _category;
    [SerializeField] private Text _title;
    [SerializeField] private Image _picture;
    [SerializeField] private UI_TutorialKeyRow _keys;
    [SerializeField] private Text _body;
    [SerializeField] private Text _hint;

    [Tooltip("띠 위아래의 금빛 선. 열릴 때 가운데에서 양옆으로 뻗는다")]
    [SerializeField] private RectTransform[] _lines;

    [Tooltip("열린 뒤 이 시간(실제 시간)이 지나야 닫을 수 있다. 바로 닫혀 읽지 못하는 일을 막는다")]
    [SerializeField, Min(0f)] private float _closeDelay = 0.8f;

    [Header("연출 (실제 시간, 초)")]
    [SerializeField, Min(0f)] private float _openTime = 0.35f;
    [SerializeField, Min(0f)] private float _lineTime = 0.6f;
    [SerializeField, Min(0f)] private float _closeTime = 0.2f;

    [Tooltip("열릴 때 내용이 이 크기에서 1로 줄어든다")]
    [SerializeField, Min(1f)] private float _openScale = 1.04f;

    [Tooltip("\"아무 키나 눌러 계속\"이 깜박이는 빠르기 (1초에 몇 번)")]
    [SerializeField, Min(0f)] private float _hintPulseSpeed = 0.8f;

    private CanvasGroup _canvasGroup;
    private Action _onClosed;
    private Behaviour _blockedInput;
    private float _openedTime;
    private bool _isOpen;
    private bool _pausedWithTimeScale;
    private Coroutine _routine;

    public bool IsOpen => _isOpen;

    private void Awake()
    {
        _canvasGroup = GetComponent<CanvasGroup>();
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.alpha = 0f;
    }

    private void OnDisable()
    {
        if (_isOpen)
            Close(false);
    }

    // inputToBlock: 열려 있는 동안 끌 입력 컴포넌트
    public void Show(string category, string title, string body, IReadOnlyList<string> keys, Sprite picture,
        Behaviour inputToBlock, Action onClosed)
    {
        SetText(_category, category);
        SetText(_title, title);
        SetText(_body, body);

        if (_picture != null)
        {
            _picture.sprite = picture;
            _picture.gameObject.SetActive(picture != null);
        }

        if (_keys != null)
            _keys.SetKeys(keys);

        SetHintAlpha(0f);

        _onClosed = onClosed;
        _blockedInput = inputToBlock;
        if (_blockedInput != null)
            _blockedInput.enabled = false;

        _openedTime = Time.unscaledTime;
        _isOpen = true;
        PauseGame();

        // 세로 정렬을 바로 맞춰 첫 프레임부터 제자리에 그린다
        if (_column != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(_column);

        PlayRoutine(OpenRoutine());
    }

    // 튜토리얼이 끝나는 등 바로 닫아야 할 때
    public void ForceClose()
    {
        if (_isOpen)
            Close(false);
    }

    private void Update()
    {
        if (!_isOpen)
            return;

        float openFor = Time.unscaledTime - _openedTime;
        if (openFor < _closeDelay)
            return;

        // 처음엔 서서히 나타나고, 그 뒤로는 천천히 깜박인다
        float appear = Mathf.Clamp01((openFor - _closeDelay) / 0.3f);
        float pulse = 0.55f + 0.45f * Mathf.Cos((openFor - _closeDelay) * _hintPulseSpeed * Mathf.PI * 2f);
        SetHintAlpha(appear * pulse);

        if (IsAnyKeyPressed())
            Close(true);
    }

    private static bool IsAnyKeyPressed()
    {
        bool keyboard = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        bool mouse = Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame);
        return keyboard || mouse;
    }

    private void Close(bool invokeCallback)
    {
        _isOpen = false;
        ResumeGame();

        if (_blockedInput != null)
        {
            _blockedInput.enabled = true;
            _blockedInput = null;
        }

        PlayRoutine(CloseRoutine());

        Action callback = _onClosed;
        _onClosed = null;
        if (invokeCallback)
            callback?.Invoke();
    }

    private void PlayRoutine(IEnumerator routine)
    {
        if (_routine != null)
            StopCoroutine(_routine);

        _routine = null;
        if (isActiveAndEnabled)
        {
            _routine = StartCoroutine(routine);
            return;
        }

        // 꺼져 있으면 연출 없이 끝 상태로 둔다
        _canvasGroup.alpha = _isOpen ? 1f : 0f;
        SetColumnScale(1f);
        SetLineSpread(1f);
    }

    private IEnumerator OpenRoutine()
    {
        float duration = Mathf.Max(_openTime, _lineTime);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float open = EaseOutCubic(Ratio(elapsed, _openTime));
            _canvasGroup.alpha = open;
            SetColumnScale(Mathf.Lerp(_openScale, 1f, open));
            SetLineSpread(EaseOutCubic(Ratio(elapsed, _lineTime)));
            yield return null;
        }

        _canvasGroup.alpha = 1f;
        SetColumnScale(1f);
        SetLineSpread(1f);
        _routine = null;
    }

    private IEnumerator CloseRoutine()
    {
        float start = _canvasGroup.alpha;
        float elapsed = 0f;
        while (elapsed < _closeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            _canvasGroup.alpha = Mathf.Lerp(start, 0f, Ratio(elapsed, _closeTime));
            yield return null;
        }

        _canvasGroup.alpha = 0f;
        _routine = null;
    }

    private void SetColumnScale(float scale)
    {
        if (_column != null)
            _column.localScale = Vector3.one * scale;
    }

    private void SetLineSpread(float spread)
    {
        if (_lines == null)
            return;

        foreach (RectTransform line in _lines)
        {
            if (line != null)
                line.localScale = new Vector3(spread, 1f, 1f);
        }
    }

    private void SetHintAlpha(float alpha)
    {
        if (_hint == null)
            return;

        Color color = _hint.color;
        color.a = alpha;
        _hint.color = color;
    }

    private static float Ratio(float elapsed, float duration)
    {
        return duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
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

    private void PauseGame()
    {
        if (GameTimeController.Instance != null)
        {
            GameTimeController.Instance.Pause(this);
            return;
        }

        _pausedWithTimeScale = true;
        Time.timeScale = 0f;
    }

    private void ResumeGame()
    {
        if (GameTimeController.Instance != null)
            GameTimeController.Instance.Resume(this);

        if (_pausedWithTimeScale)
        {
            _pausedWithTimeScale = false;
            Time.timeScale = 1f;
        }
    }
}
