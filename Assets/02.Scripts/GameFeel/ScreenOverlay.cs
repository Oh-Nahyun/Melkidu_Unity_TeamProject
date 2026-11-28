using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 화면 전체를 덮는 효과 한 장
[RequireComponent(typeof(CanvasGroup))]
public class ScreenOverlay : MonoBehaviour
{
    [SerializeField] private Image _image;

    private CanvasGroup _canvasGroup;
    private Coroutine _playRoutine;

    public bool IsPlaying => _playRoutine != null;

    private void Awake()
    {
        _canvasGroup = GetComponent<CanvasGroup>();
        _canvasGroup.interactable = false;
        _canvasGroup.blocksRaycasts = false;

        if (_image != null)
            _image.raycastTarget = false;

        SetAlpha(0f);
    }

    private void OnDisable()
    {
        Stop();
    }

    // strength: 가장 진할 때의 불투명도 (0~1)
    public void Play(float strength, float fadeIn, float hold, float fadeOut)
    {
        if (_playRoutine != null)
            StopCoroutine(_playRoutine);

        _playRoutine = StartCoroutine(PlayRoutine(Mathf.Clamp01(strength), fadeIn, hold, fadeOut));
    }

    // 색을 바꿔 쓸 때
    public void SetColor(Color color)
    {
        if (_image != null)
            _image.color = color;
    }

    public void Stop()
    {
        if (_playRoutine != null)
        {
            StopCoroutine(_playRoutine);
            _playRoutine = null;
        }

        SetAlpha(0f);
    }

    private IEnumerator PlayRoutine(float strength, float fadeIn, float hold, float fadeOut)
    {
        yield return Fade(0f, strength, fadeIn);

        if (hold > 0f)
            yield return new WaitForSecondsRealtime(hold);

        yield return Fade(strength, 0f, fadeOut);
        _playRoutine = null;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            SetAlpha(to);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }

        SetAlpha(to);
    }

    private void SetAlpha(float alpha)
    {
        if (_canvasGroup != null)
            _canvasGroup.alpha = alpha;
    }
}
