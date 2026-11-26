using UnityEngine;

// 연출 중 ESC를 한 번 누르면 화면 우하단에 나오는 "[ESC] 스킵하기" 안내. CinematicManager가 Show · Hide를 부른다.
// 서서히 나타나고 사라진다. 연출이 느려지거나(슬로모션 · 히트 스톱) 멈춰도 같은 빠르기로 움직이도록 실제 시간을 쓴다.
// 프리팹(03.Prefabs/UI/Cinematic/HUD_CinematicSkip)은 연출 관리자 연결 메뉴(CinematicSetup)가 만든다.
[RequireComponent(typeof(CanvasGroup))]
public class UI_CinematicSkipPrompt : MonoBehaviour
{
    [SerializeField, Min(0.01f)]
    private float _fadeInDuration = 0.15f;

    [SerializeField, Min(0.01f)]
    private float _fadeOutDuration = 0.25f;

    private CanvasGroup _group;
    private float _targetAlpha;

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

    public void Show()
    {
        _targetAlpha = 1f;
    }

    public void Hide()
    {
        _targetAlpha = 0f;
    }

    private void Update()
    {
        float alpha = Group.alpha;
        if (Mathf.Approximately(alpha, _targetAlpha))
            return;

        float duration = _targetAlpha > alpha ? _fadeInDuration : _fadeOutDuration;
        Group.alpha = Mathf.MoveTowards(alpha, _targetAlpha, Time.unscaledDeltaTime / duration);
    }
}
