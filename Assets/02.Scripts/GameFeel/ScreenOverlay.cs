using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 화면 전체를 덮는 효과 한 장. 짧게 나타났다가 사라진다 (실제 시간으로 움직여 멈춤 중에도 진행된다).
// 같은 스크립트를 두 곳에 쓴다.
// - 주변 어둡게 (3단계 그로기 진입): 가운데가 비고 가장자리가 검은 그림
// - 화면 붉게 (붉은 공격 피격): 붉은 그림
// 그림과 색은 Image에서 정하고, 세기·시간은 Play에 넘긴다. 조작을 막지 않는다 (Raycast Target 끔).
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

    // strength: 가장 진할 때의 불투명도 (0~1). fadeIn → hold → fadeOut (초, 실제 시간)
    public void Play(float strength, float fadeIn, float hold, float fadeOut)
    {
        if (_playRoutine != null)
            StopCoroutine(_playRoutine);

        _playRoutine = StartCoroutine(PlayRoutine(Mathf.Clamp01(strength), fadeIn, hold, fadeOut));
    }

    // 색을 바꿔 쓸 때 (같은 오버레이로 여러 색을 낼 경우)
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
