using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 타이틀 메뉴. ↑↓(W·S)로 고르고 Enter(Space)로 정한다. 마우스를 올리면 그 항목이 선택되고, 누르면 정한다.
// 무엇을 할지는 ItemChosen을 받는 쪽(TitleFlow)이 정한다. 한 번 정하면 다시 열기 전까지 입력을 받지 않는다.
public class UI_TitleMenu : MonoBehaviour
{
    // 위에서부터 차례대로
    [SerializeField]
    private UI_TitleMenuItem[] _items;

    private int _selectedIndex;
    private bool _isLocked;

    // 항목을 정했을 때
    public event Action<TitleMenuAction> ItemChosen;

    private void OnEnable()
    {
        foreach (UI_TitleMenuItem item in _items)
        {
            item.PointerEntered += HandlePointerEntered;
            item.Clicked += HandleClicked;
        }

        _isLocked = false;
        Select(0);
    }

    private void OnDisable()
    {
        foreach (UI_TitleMenuItem item in _items)
        {
            item.PointerEntered -= HandlePointerEntered;
            item.Clicked -= HandleClicked;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (_isLocked || keyboard == null)
            return;

        if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame)
            Select(_selectedIndex - 1);
        else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
            Select(_selectedIndex + 1);
        else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            Choose();
    }

    // 끝에서 넘어가면 반대쪽 끝으로 돈다
    private void Select(int index)
    {
        if (_items.Length == 0)
            return;

        _selectedIndex = (index % _items.Length + _items.Length) % _items.Length;
        for (int i = 0; i < _items.Length; i++)
            _items[i].SetSelected(i == _selectedIndex);
    }

    private void Choose()
    {
        if (_isLocked || _items.Length == 0)
            return;

        TitleMenuAction action = _items[_selectedIndex].Action;

        // 설정 화면은 아직 없어서, 고른 뒤에도 메뉴를 계속 쓸 수 있게 둔다
        _isLocked = action != TitleMenuAction.Settings;
        ItemChosen?.Invoke(action);
    }

    private void HandlePointerEntered(UI_TitleMenuItem item)
    {
        if (!_isLocked)
            Select(Array.IndexOf(_items, item));
    }

    private void HandleClicked(UI_TitleMenuItem item)
    {
        if (_isLocked)
            return;

        Select(Array.IndexOf(_items, item));
        Choose();
    }
}
