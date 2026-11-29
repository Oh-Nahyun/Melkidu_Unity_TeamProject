using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 타이틀 메뉴
public class UI_TitleMenu : MonoBehaviour
{
    // 위에서부터 차례대로
    [SerializeField]
    private UI_TitleMenuItem[] _items;

    private int _selectedIndex;
    private bool _isLocked;
    private bool _isInputEnabled = true;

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
        if (_isLocked || !_isInputEnabled || keyboard == null)
            return;

        if (MenuInput.PreviousPressed(keyboard))
            MoveTo(_selectedIndex - 1);
        else if (MenuInput.NextPressed(keyboard))
            MoveTo(_selectedIndex + 1);
        else if (MenuInput.ConfirmPressed(keyboard))
            Choose();
    }

    // 키보드·마우스 입력을 받을지 정한다
    public void SetInputEnabled(bool isEnabled)
    {
        _isInputEnabled = isEnabled;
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
        if (_isLocked || !_isInputEnabled || _items.Length == 0)
            return;

        TitleMenuAction action = _items[_selectedIndex].Action;

        MenuSound.PlayConfirm();

        // START · SETTINGS는 창(이어서 하기 · 설정)을 닫으면 메뉴로 돌아올 수 있어 잠그지 않는다
        _isLocked = action == TitleMenuAction.Quit;
        ItemChosen?.Invoke(action);
    }

    // 사용자가 칸을 옮길 때
    private void MoveTo(int index)
    {
        int previous = _selectedIndex;
        Select(index);
        if (_selectedIndex != previous)
            MenuSound.PlayMove();
    }

    private void HandlePointerEntered(UI_TitleMenuItem item)
    {
        if (!_isLocked && _isInputEnabled)
            MoveTo(Array.IndexOf(_items, item));
    }

    private void HandleClicked(UI_TitleMenuItem item)
    {
        if (_isLocked || !_isInputEnabled)
            return;

        Select(Array.IndexOf(_items, item));
        Choose();
    }
}
