using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 타이틀 메뉴. 키는 MenuInput 공통 배치를 따른다: W·A·↑ = 위, S·D·↓ = 아래, Space·Enter = 확인. 마우스를 올리면 그 항목이 선택되고, 누르면 정한다.
// 시작 연출 중에는 SetInputEnabled(false)로 입력을 막아 둔다(UI_TitleIntro).
// 무엇을 할지는 ItemChosen을 받는 쪽(TitleFlow)이 정한다. QUIT를 정하면 다시 열기 전까지 입력을 받지 않는다.
// 칸을 옮기면 이동음, 정하면 확인음을 낸다(MenuSound). 켜질 때 첫 칸을 고르는 것은 소리 없이 한다.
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

        // START · SETTINGS는 창(이어서 하기 · 설정)을 닫으면 메뉴로 돌아올 수 있어 잠그지 않는다 (열려 있는 동안 입력은 TitleFlow가 막는다)
        _isLocked = action == TitleMenuAction.Quit;
        ItemChosen?.Invoke(action);
    }

    // 사용자가 칸을 옮길 때. 실제로 바뀌었을 때만 이동음을 낸다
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
