using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 메뉴 한 칸
public class UI_MenuItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField]
    private Text _label;

    // 선택됐을 때만 켜지는 표시
    [SerializeField]
    private GameObject _marker;

    [SerializeField]
    private Color _normalColor = new Color(0.882f, 0.839f, 0.745f, 0.55f);

    [SerializeField]
    private Color _selectedColor = new Color(0.957f, 0.91f, 0.8f, 1f);

    // 마우스가 올라왔을 때
    public event Action<UI_MenuItem> PointerEntered;

    // 왼쪽 버튼으로 눌렀을 때
    public event Action<UI_MenuItem> Clicked;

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
        if (eventData.button == PointerEventData.InputButton.Left)
            Clicked?.Invoke(this);
    }
}
