using UnityEngine;
using UnityEngine.UI;

// 엘리트 격노 표효 중 화면 위아래에 레터박스를 띄운다. EliteKillCinematic 처럼 런타임에 만들어
// 표효가 끝난 뒤에도 페이드 아웃을 마친 뒤 스스로 사라진다.
public class EliteRageLetterbox : MonoBehaviour
{
    // HUD(10)와 처치 연출(110) 사이에 그린다.
    private const int SortingOrder = 105;

    // 띠 하나가 화면에서 차지하는 높이 비율. 등장 연출의 레터박스와 같은 값이다.
    private const float HeightRatio = 0.055f;

    private const float FadeInDuration = 0.2f;
    private const float FadeOutDuration = 0.35f;

    private RectTransform _top;
    private RectTransform _bottom;
    private float _amount;
    private float _target;

    public static EliteRageLetterbox Create()
    {
        EliteRageLetterbox letterbox = new GameObject(nameof(EliteRageLetterbox)).AddComponent<EliteRageLetterbox>();
        letterbox.BuildCanvas();
        return letterbox;
    }

    // 표효가 시작되면 레터박스를 내린다.
    public void Show()
    {
        _target = 1f;
    }

    // 표효가 끝나면 레터박스를 걷는다.
    public void Hide()
    {
        _target = 0f;
    }

    private void BuildCanvas()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        _top = CreateBar("LetterboxTop");
        _bottom = CreateBar("LetterboxBottom");
        Apply(0f);
    }

    private RectTransform CreateBar(string name)
    {
        var child = new GameObject(name, typeof(RectTransform), typeof(Image));
        child.transform.SetParent(transform, false);

        Image image = child.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    // 히트 스톱 중에도 자연스럽게 움직이도록 실제 시간을 쓴다.
    private void Update()
    {
        float duration = _target > _amount ? FadeInDuration : FadeOutDuration;
        float step = duration > 0f ? Time.unscaledDeltaTime / duration : 1f;
        _amount = Mathf.MoveTowards(_amount, _target, step);
        Apply(_amount);

        if (_target <= 0f && _amount <= 0f)
        {
            Destroy(gameObject);
        }
    }

    private void Apply(float amount)
    {
        float height = HeightRatio * amount;
        Stretch(_top, 1f - height, 1f);
        Stretch(_bottom, 0f, height);
    }

    private static void Stretch(RectTransform rect, float minY, float maxY)
    {
        rect.anchorMin = new Vector2(0f, minY);
        rect.anchorMax = new Vector2(1f, maxY);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
