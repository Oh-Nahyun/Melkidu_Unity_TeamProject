using System;
using UnityEngine;
using UnityEngine.EventSystems;

// 마우스를 올리거나 왼쪽 버튼으로 누른 것을 알려 주는 칸
public class UI_PointerTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    // 올라와 있을 때 커서를 '메뉴 위' 모양으로 바꿀지
    [SerializeField]
    private bool _showsHoverCursor = true;

    // 마우스가 올라왔을 때
    public event Action<UI_PointerTarget> Entered;

    // 왼쪽 버튼으로 눌렀을 때
    public event Action<UI_PointerTarget> Clicked;

    private void OnDisable()
    {
        MenuCursor.Exit(this);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (_showsHoverCursor)
            MenuCursor.Enter(this);

        Entered?.Invoke(this);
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
