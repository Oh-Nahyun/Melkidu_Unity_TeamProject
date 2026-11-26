using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 정화 보상 화면. 소울류의 "적 처치" 문구처럼 화면 가운데에 크게 떠올랐다가 천천히 사라진다.
// 순서: 어두운 띠가 위아래로 펼쳐짐 → 금빛 선이 가운데에서 양옆으로 뻗음 → 제목("DAWN RETURNS")이 살짝 줄어들며 떠오르고,
//       같은 글자의 금빛 잔상이 커지며 흩어짐 → 스토리 한 줄이 늦게 떠오름 → 머문 뒤 전체가 천천히 사라짐
// 조작을 막지 않는다. 정화 연출이 게임 속도를 늦추므로 실제 시간으로 움직이되, 일시정지 중에는 멈춘다 (UnpausedTime).
// 제목이 떠오르기 시작할 때 정화 소리(_showSound)를 한 번 낸다 (UI 소리라 일시정지 중에도 들린다).
public class UI_PurifyRewardPanel : MonoBehaviour
{
    // 띠가 펼쳐지는 시간 중 이 비율이 지나면 금빛 선이 뻗기 시작한다
    private const float LineStartRatio = 0.5f;

    // 패널 전체의 투명도
    [SerializeField]
    private CanvasGroup _canvasGroup;

    // 글자 뒤 어두운 띠
    [SerializeField]
    private RectTransform _band;

    // 띠 위아래의 금빛 선
    [SerializeField]
    private RectTransform _topLine;

    [SerializeField]
    private RectTransform _bottomLine;

    // "정화 완료"
    [SerializeField]
    private Text _titleLabel;

    // 제목 뒤에서 커지며 흩어지는 금빛 잔상
    [SerializeField]
    private Text _titleGhost;

    // 스토리 한 줄의 투명도
    [SerializeField]
    private CanvasGroup _detailGroup;

    // 제목 아래 스토리 한 줄
    [SerializeField]
    private Text _storyLabel;

    [Header("소리")]
    [Tooltip("제목이 떠오를 때 한 번 내는 소리. 비워 두면 내지 않는다")]
    [SerializeField]
    private SoundCue _showSound;

    [Tooltip("나타나기 시작한 뒤 소리를 내기까지의 시간 (초, 실제 시간). 띠가 펼쳐지고 제목이 떠오르기 시작하는 때에 맞춘다")]
    [SerializeField, Min(0f)]
    private float _showSoundDelay = 0.3f;

    [Header("시간 (초)")]
    // 띠가 펼쳐지는 시간
    [SerializeField]
    private float _bandOpenDuration = 0.35f;

    // 금빛 선이 뻗는 시간
    [SerializeField]
    private float _lineDuration = 0.7f;

    // 제목이 떠오르는 시간
    [SerializeField]
    private float _titleDuration = 1.1f;

    // 잔상이 커지며 사라지는 시간
    [SerializeField]
    private float _ghostDuration = 1.6f;

    // 띠가 펼쳐진 뒤 스토리 한 줄이 떠오르기까지 기다리는 시간
    [SerializeField]
    private float _detailDelay = 0.9f;

    // 스토리 한 줄이 떠오르는 시간
    [SerializeField]
    private float _detailFadeDuration = 0.6f;

    // 다 나타난 뒤 머무는 시간
    [SerializeField]
    private float _holdDuration = 3f;

    // 사라지는 시간
    [SerializeField]
    private float _fadeOutDuration = 1.4f;

    [Header("움직임")]
    // 띠가 펼쳐지기 시작할 때의 높이 비율
    [SerializeField]
    private float _bandStartHeight = 0.2f;

    // 제목이 떠오르기 시작할 때의 크기 (1로 줄어든다)
    [SerializeField]
    private float _titleStartScale = 1.12f;

    // 잔상이 커지는 끝 크기
    [SerializeField]
    private float _ghostEndScale = 1.35f;

    // 잔상의 처음 투명도
    [SerializeField]
    private float _ghostStartAlpha = 0.55f;

    // 사라지는 동안 제목이 커지는 끝 크기
    [SerializeField]
    private float _titleExitScale = 1.04f;

    private Coroutine _showRoutine;

    // 화면이 완전히 사라졌을 때 보낸다 (빛무리 길 안내가 이 뒤에 나타난다)
    public event Action Hidden;

    public bool IsShowing => _showRoutine != null;

    private void Awake()
    {
        ResetVisuals();
    }

    private void OnDisable()
    {
        bool wasShowing = _showRoutine != null;
        if (wasShowing)
        {
            StopCoroutine(_showRoutine);
            _showRoutine = null;
        }

        ResetVisuals();
        if (wasShowing)
            Hidden?.Invoke();
    }

    // storyLine: 제목 아래 스토리 한 줄. 비어 있으면 제목만 띄운다
    public void Show(string storyLine)
    {
        if (_storyLabel != null)
        {
            _storyLabel.text = storyLine;
            _storyLabel.enabled = !string.IsNullOrEmpty(storyLine);
        }

        if (_showRoutine != null)
            StopCoroutine(_showRoutine);

        _showRoutine = StartCoroutine(ShowRoutine());
    }

    private IEnumerator ShowRoutine()
    {
        ResetVisuals();
        SetGroupAlpha(_canvasGroup, 1f);

        float elapsed = 0f;
        bool hasPlayedSound = false;
        float revealDuration = Mathf.Max(_bandOpenDuration + _titleDuration, _ghostDuration, _detailDelay + _detailFadeDuration);
        while (elapsed < revealDuration)
        {
            elapsed += UnpausedTime.DeltaTime;
            if (!hasPlayedSound && elapsed >= _showSoundDelay)
            {
                hasPlayedSound = true;
                PlayShowSound();
            }

            UpdateReveal(elapsed);
            yield return null;
        }

        UpdateReveal(revealDuration);
        yield return UnpausedTime.Wait(_holdDuration);

        elapsed = 0f;
        while (elapsed < _fadeOutDuration)
        {
            elapsed += UnpausedTime.DeltaTime;
            float t = Mathf.Clamp01(elapsed / _fadeOutDuration);
            SetGroupAlpha(_canvasGroup, 1f - EaseInOut(t));
            SetScale(_titleLabel, Mathf.Lerp(1f, _titleExitScale, t));
            yield return null;
        }

        ResetVisuals();
        _showRoutine = null;
        Hidden?.Invoke();
    }

    private void PlayShowSound()
    {
        if (_showSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayUI(_showSound);
    }

    // elapsed: 나타나기 시작한 뒤 흐른 시간
    private void UpdateReveal(float elapsed)
    {
        float band = EaseOut(Progress(elapsed, 0f, _bandOpenDuration));
        if (_band != null)
            _band.localScale = new Vector3(1f, Mathf.Lerp(_bandStartHeight, 1f, band), 1f);

        float line = EaseOut(Progress(elapsed, _bandOpenDuration * LineStartRatio, _lineDuration));
        SetLine(_topLine, line);
        SetLine(_bottomLine, line);

        float title = EaseOut(Progress(elapsed, _bandOpenDuration, _titleDuration));
        SetTextAlpha(_titleLabel, title);
        SetScale(_titleLabel, Mathf.Lerp(_titleStartScale, 1f, title));

        float ghost = Progress(elapsed, _bandOpenDuration, _ghostDuration);
        SetTextAlpha(_titleGhost, ghost > 0f ? _ghostStartAlpha * (1f - EaseOut(ghost)) : 0f);
        SetScale(_titleGhost, Mathf.Lerp(1f, _ghostEndScale, EaseOut(ghost)));

        SetGroupAlpha(_detailGroup, EaseOut(Progress(elapsed, _detailDelay, _detailFadeDuration)));
    }

    private void ResetVisuals()
    {
        SetGroupAlpha(_canvasGroup, 0f);
        SetGroupAlpha(_detailGroup, 0f);
        SetTextAlpha(_titleLabel, 0f);
        SetTextAlpha(_titleGhost, 0f);
        SetLine(_topLine, 0f);
        SetLine(_bottomLine, 0f);
        SetScale(_titleLabel, 1f);
        SetScale(_titleGhost, 1f);
    }

    // 선은 가운데에서 양옆으로 뻗으며 함께 밝아진다
    private static void SetLine(RectTransform line, float progress)
    {
        if (line == null)
            return;

        line.localScale = new Vector3(progress, 1f, 1f);
        Graphic graphic = line.GetComponent<Graphic>();
        if (graphic != null)
            SetGraphicAlpha(graphic, progress);
    }

    private static void SetScale(Component target, float scale)
    {
        if (target != null)
            target.transform.localScale = Vector3.one * scale;
    }

    private static void SetTextAlpha(Graphic graphic, float alpha)
    {
        if (graphic != null)
            SetGraphicAlpha(graphic, alpha);
    }

    private static void SetGraphicAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    private static void SetGroupAlpha(CanvasGroup group, float alpha)
    {
        if (group != null)
            group.alpha = alpha;
    }

    // start초부터 duration초 동안 0 → 1
    private static float Progress(float elapsed, float start, float duration)
    {
        return duration > 0f ? Mathf.Clamp01((elapsed - start) / duration) : 1f;
    }

    private static float EaseOut(float t)
    {
        float inverse = 1f - t;
        return 1f - inverse * inverse * inverse;
    }

    private static float EaseInOut(float t)
    {
        return t * t * (3f - 2f * t);
    }
}
