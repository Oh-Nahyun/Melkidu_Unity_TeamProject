using UnityEngine;
using UnityEngine.UI;

// 연출 건너뛰기 화면. CinematicManager가 부른다.
// - 안내(_hint): 연출 중 ESC를 한 번 누르면 화면 우하단에 나오는 "[ESC] 스킵하기". Show · Hide로 서서히 나타나고 사라진다
// - 검은 막(_fade): 건너뛸 때 화면 전체를 덮었다가 걷는다. 투명도는 CinematicManager가 SetFade로 정한다
// 연출이 느려지거나(슬로모션 · 히트 스톱) 멈춰도 같은 빠르기로 움직이도록 실제 시간을 쓴다.
// 프리팹(03.Prefabs/UI/Cinematic/HUD_CinematicSkip)은 연출 관리자 연결 메뉴(CinematicSetup)가 만든다.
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
