using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 타이틀 메뉴 한 줄(START · SETTINGS · QUIT). 선택되면 글자가 밝아지고 왼쪽 금빛 선과 오른쪽 마름모가 켜진다.
// 마우스를 올리거나 누르면 메뉴(UI_TitleMenu)에 알린다. 키보드 이동은 메뉴가 맡는다.
// 마우스가 올라와 있는 동안 커서는 '메뉴 위' 모양이 된다.
public class UI_TitleMenuItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField]
    private TitleMenuAction _action;

    [SerializeField]
    private Text _label;

    // 선택됐을 때만 켜지는 표시(금빛 선 · 마름모)
    [SerializeField]
    private GameObject _marker;

    [SerializeField]
    private Color _normalColor = new Color(0.882f, 0.839f, 0.745f, 0.5f);

    [SerializeField]
    private Color _selectedColor = new Color(0.957f, 0.91f, 0.8f, 1f);

    // 마우스가 올라왔을 때
    public event Action<UI_TitleMenuItem> PointerEntered;

    // 마우스로 눌렀을 때
    public event Action<UI_TitleMenuItem> Clicked;

    public TitleMenuAction Action => _action;

    public void SetSelected(bool isSelected)
    {
        if (_label != null)
            _label.color = isSelected ? _selectedColor : _normalColor;

        if (_marker != null)
            _marker.SetActive(isSelected);
    }

    private void OnDisable()
    {
        MenuCursor.Exit(this);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        MenuCursor.Enter(this);
        PointerEntered?.Invoke(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        MenuCursor.Exit(this);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Clicked?.Invoke(this);
    }
}
