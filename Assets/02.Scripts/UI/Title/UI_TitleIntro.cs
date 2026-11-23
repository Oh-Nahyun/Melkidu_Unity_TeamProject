using System.Collections;
using UnityEngine;

// 타이틀 씬의 시작 연출 순서를 맞춘다. 게임을 처음 켰을 때도, 엔딩에서 돌아왔을 때도 같다.
// 배경(UI_TitleBackground)이 그을린 화면에서 식어 푸른 밤이 드러나는 동안 제목·메뉴는 숨기고 메뉴 입력을 막아 둔다.
// 배경 연출이 끝나면(IntroFinished) 제목·메뉴를 천천히 보이고, 다 보이면 메뉴 입력을 받는다.
public class UI_TitleIntro : MonoBehaviour
{
    // 시작 연출을 하는 배경
    [SerializeField]
    private UI_TitleBackground _background;

    // 제목·선·메뉴 묶음
    [SerializeField]
    private CanvasGroup _content;

    // 입력을 막아 둘 메뉴
    [SerializeField]
    private UI_TitleMenu _menu;

    // 제목·메뉴가 다 나타나는 시간 (초)
    [SerializeField]
    private float _contentFadeDuration = 1.5f;

    private Coroutine _fadeRoutine;

    private void OnEnable()
    {
        SetContentVisible(0f);
        if (_menu != null)
            _menu.SetInputEnabled(false);

        if (_background != null)
            _background.IntroFinished += HandleIntroFinished;
        else
            HandleIntroFinished();
    }

    private void OnDisable()
    {
        if (_background != null)
            _background.IntroFinished -= HandleIntroFinished;

        if (_fadeRoutine != null)
        {
            StopCoroutine(_fadeRoutine);
            _fadeRoutine = null;
        }
    }

    private void HandleIntroFinished()
    {
        if (_fadeRoutine != null)
            StopCoroutine(_fadeRoutine);

        _fadeRoutine = StartCoroutine(FadeInRoutine());
    }

    private IEnumerator FadeInRoutine()
    {
        float elapsed = 0f;
        while (elapsed < _contentFadeDuration)
        {
            elapsed += Time.deltaTime;
            SetContentVisible(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _contentFadeDuration)));
            yield return null;
        }

        SetContentVisible(1f);
        if (_menu != null)
            _menu.SetInputEnabled(true);

        _fadeRoutine = null;
    }

    private void SetContentVisible(float alpha)
    {
        if (_content != null)
            _content.alpha = alpha;
    }
}
