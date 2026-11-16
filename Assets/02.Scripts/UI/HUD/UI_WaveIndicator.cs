using UnityEngine;
using UnityEngine.UI;

// 화면 위 웨이브 표시(점) + 웨이브 시작 때 잠깐 뜨는 숫자.
// 웨이브가 하나뿐이면 아무것도 보이지 않는다.
// 스테이지가 클리어되면 BurnOut()으로 점이 불타서 사라지고, 다음 SetWave()에서 다시 나타난다.
// 웨이브가 시작되기 전에는 Hide()로 숨겨 두고, 첫 SetWave()에서 가운데부터 나타난다.
public class UI_WaveIndicator : MonoBehaviour
{
    private static readonly int AdvanceHash = Animator.StringToHash("Advance");
    private static readonly int ShowMarkHash = Animator.StringToHash("ShowMark");
    private static readonly int BurnOutHash = Animator.StringToHash("BurnOut");
    private static readonly int RestoreHash = Animator.StringToHash("Restore");
    private static readonly int DotsGoneStateHash = Animator.StringToHash("Gone");

    // 점의 등장·소멸 상태를 가진 애니메이터 레이어 (HudPrefabBuilder가 만든다)
    private const string DotsLayerName = "Dots";

    // HUD 스프라이트는 화면 크기의 2배로 제작했다
    private const float SpriteScale = 2f;

    [Tooltip("웨이브 점들의 부모. 웨이브가 하나면 숨긴다")]
    [SerializeField]
    private GameObject _dotsRoot;

    [Tooltip("왼쪽부터 순서대로")]
    [SerializeField]
    private Image[] _dots;

    [Tooltip("진행 중인 점 뒤의 빛. 점과 같은 부모 아래에 둔다")]
    [SerializeField]
    private RectTransform _currentGlow;

    [SerializeField]
    private Sprite _doneSprite;

    [SerializeField]
    private Sprite _currentSprite;

    [SerializeField]
    private Sprite _nextSprite;

    [Tooltip("웨이브 시작 숫자 이미지")]
    [SerializeField]
    private Image _markNumeral;

    [Tooltip("웨이브 번호(0부터) 순서의 숫자 스프라이트. 0번이 첫 웨이브(Ⅰ)")]
    [SerializeField]
    private Sprite[] _markSprites;

    [SerializeField]
    private Animator _animator;

    private bool _isBurnedOut;

    // 스테이지 클리어·보스 등장 때 웨이브 점을 불태워 없앤다. 이미 없앴으면 아무것도 하지 않는다
    public void BurnOut()
    {
        if (_isBurnedOut || _animator == null)
            return;

        _isBurnedOut = true;
        _animator.ResetTrigger(RestoreHash);
        _animator.SetTrigger(BurnOutHash);
    }

    // 웨이브가 시작되기 전. 연출 없이 점을 바로 없어진 상태로 둔다
    public void Hide()
    {
        _isBurnedOut = true;
        if (_animator == null)
            return;

        int dotsLayer = _animator.GetLayerIndex(DotsLayerName);
        if (dotsLayer < 0)
            return;

        _animator.ResetTrigger(BurnOutHash);
        _animator.ResetTrigger(RestoreHash);
        _animator.Play(DotsGoneStateHash, dotsLayer, 1f);
    }

    // 불타서 없어진 점을 다시 보이게 한다(다음 스테이지 시작)
    public void Restore()
    {
        if (!_isBurnedOut || _animator == null)
            return;

        _isBurnedOut = false;
        _animator.ResetTrigger(BurnOutHash);
        _animator.SetTrigger(RestoreHash);
    }

    // index: 지금 웨이브(0부터), total: 전체 웨이브 수
    public void SetWave(int index, int total)
    {
        Restore();

        bool isShown = total > 1;
        if (_dotsRoot != null)
            _dotsRoot.SetActive(isShown);

        if (!isShown || _dots == null)
            return;

        int current = Mathf.Clamp(index, 0, total - 1);
        for (int i = 0; i < _dots.Length; i++)
        {
            Image dot = _dots[i];
            if (dot == null)
                continue;

            dot.gameObject.SetActive(i < total);
            dot.sprite = i < current ? _doneSprite : i == current ? _currentSprite : _nextSprite;
        }

        if (_currentGlow != null && current < _dots.Length && _dots[current] != null)
            _currentGlow.anchoredPosition = _dots[current].rectTransform.anchoredPosition;

        if (_animator == null)
            return;

        // 첫 웨이브는 이전 점에서 넘어오는 것이 없으므로 점 빛 펄스는 건너뛰고 숫자만 띄운다
        if (current > 0)
            _animator.SetTrigger(AdvanceHash);

        if (_markNumeral == null || _markSprites == null || current >= _markSprites.Length)
            return;

        Sprite numeral = _markSprites[current];
        if (numeral == null)
            return;

        _markNumeral.sprite = numeral;
        _markNumeral.rectTransform.sizeDelta = numeral.rect.size / SpriteScale;
        _animator.SetTrigger(ShowMarkHash);
    }
}
