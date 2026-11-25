using System;
using UnityEngine;
using UnityEngine.EventSystems;

// 마우스를 올리거나 왼쪽 버튼으로 누른 것을 알려 주는 칸 (설정의 마름모 칸 · 화살표, 조작법 화면 닫기 등).
// Button 대신 쓴다. Button은 누른 뒤 선택된 채로 남아 Space · Enter가 한 번 더 눌리기 때문이다.
// 받으려면 같은 오브젝트에 raycastTarget이 켜진 그림(Image 등, 투명해도 된다)이 있어야 한다.
// 마우스가 올라와 있는 동안 커서를 '메뉴 위' 모양으로 바꾼다(화면 전체를 덮는 칸은 끈다).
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
