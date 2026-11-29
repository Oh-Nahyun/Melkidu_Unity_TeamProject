using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 보스 등장 연출의 화면 가림. 화면 위·아래 레터박스와 검은 화면 전환(페이드)을 띄우고,
// 연출 동안 HUD 캔버스(화면 위에 그리는 캔버스)를 잠시 끈다. UI 코드는 건드리지 않고 Canvas 만 껐다 켠다
public class BossIntroScreen
{
    private const string ObjectName = "BossIntroScreen";

    /// <summary>
    /// 다른 UI 보다 위에 그리는 정렬 순서
    /// </summary>
    private const int SortingOrder = 1000;

    private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
    private readonly GameObject _root;
    private readonly RectTransform _topBar;
    private readonly RectTransform _bottomBar;
    private readonly Image _fade;

    public BossIntroScreen()
    {
        _root = new GameObject(ObjectName);

        Canvas canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        _topBar = CreateImage("TopBar").rectTransform;
        _bottomBar = CreateImage("BottomBar").rectTransform;
        _fade = CreateImage("Fade");

        SetLetterbox(0f);
        SetFade(0f);
    }

    // 지금 켜져 있는 HUD 캔버스를 끈다. 끈 것만 기억했다가 RestoreHud 에서 다시 켠다
    public void HideHud()
    {
        foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            bool isHud = canvas.isRootCanvas && canvas.enabled && canvas.renderMode != RenderMode.WorldSpace;

            if (!isHud || canvas.gameObject == _root) continue;

            // 연출 매니저의 건너뛰기 안내 · 검은 막은 연출 중에도 보여야 한다
            if (canvas.TryGetComponent(out UI_CinematicSkipPrompt _)) continue;

            canvas.enabled = false;
            _hiddenCanvases.Add(canvas);
        }
    }

    public void RestoreHud()
    {
        foreach (Canvas canvas in _hiddenCanvases)
        {
            if (canvas != null)
                canvas.enabled = true;
        }

        _hiddenCanvases.Clear();
    }

    // 레터박스 띠 하나의 높이를 화면 높이에 대한 비율로 정한다 (0이면 없음)
    public void SetLetterbox(float heightRatio)
    {
        _topBar.anchorMin = new Vector2(0f, 1f - heightRatio);
        _topBar.anchorMax = Vector2.one;
        _bottomBar.anchorMin = Vector2.zero;
        _bottomBar.anchorMax = new Vector2(1f, heightRatio);
    }

    // 화면 전체를 덮는 검은색의 불투명도 (0 = 안 보임, 1 = 완전히 검음)
    public void SetFade(float alpha)
    {
        _fade.color = new Color(0f, 0f, 0f, alpha);
        _fade.enabled = alpha > 0f;
    }

    public void Destroy()
    {
        RestoreHud();

        if (_root != null)
            Object.Destroy(_root);
    }

    private Image CreateImage(string name)
    {
        var imageObject = new GameObject(name, typeof(RectTransform));
        imageObject.transform.SetParent(_root.transform, false);

        Image image = imageObject.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return image;
    }
}
