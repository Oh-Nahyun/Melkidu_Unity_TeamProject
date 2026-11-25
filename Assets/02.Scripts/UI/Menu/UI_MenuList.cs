using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 메뉴 칸(UI_MenuItem) 묶음. 키는 MenuInput 공통 배치를 따른다: W · A · ↑ = 이전, S · D · ↓ = 다음, Space · Enter = 확인.
// 마우스를 올리면 그 칸이 선택되고, 왼쪽 버튼으로 누르면 정한다. 끝에서 넘어가면 반대쪽 끝으로 돈다.
// 켜질 때마다(OnEnable) 기본 칸(_defaultIndex)을 다시 고른다.
// 켜진 프레임에는 키를 받지 않는다. 다른 화면에서 누른 확인 키가 이 메뉴에서 한 번 더 눌리지 않게 하기 위해서다.
// 무엇을 할지는 Chosen을 받는 쪽이 정한다.
// 칸을 옮기면 이동음, 정하면 확인음을 낸다(MenuSound). 켜질 때 기본 칸을 고르는 것은 소리 없이 한다.
public class UI_MenuList : MonoBehaviour
{
    // 이전 → 다음 순서
    [SerializeField]
    private UI_MenuItem[] _items;

    [Tooltip("켜질 때 처음 고를 칸")]
    [SerializeField]
    private int _defaultIndex;

    private int _selectedIndex;
    private bool _isInputEnabled = true;
    private int _inputStartFrame;

    // 칸을 정했을 때
    public event Action<UI_MenuItem> Chosen;

    private void OnEnable()
    {
        foreach (UI_MenuItem item in _items)
        {
            item.PointerEntered += HandlePointerEntered;
            item.Clicked += HandleClicked;
        }

        _inputStartFrame = Time.frameCount;
        Select(_defaultIndex);
    }

    private void OnDisable()
    {
        foreach (UI_MenuItem item in _items)
        {
            item.PointerEntered -= HandlePointerEntered;
            item.Clicked -= HandleClicked;
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (!CanUseInput() || keyboard == null)
            return;

        if (MenuInput.PreviousPressed(keyboard))
            MoveTo(_selectedIndex - 1);
        else if (MenuInput.NextPressed(keyboard))
            MoveTo(_selectedIndex + 1);
        else if (MenuInput.ConfirmPressed(keyboard))
            Choose();
    }

    // 키보드 · 마우스 입력을 받을지 정한다. 다시 켜면 그 프레임에는 키를 받지 않는다
    public void SetInputEnabled(bool isEnabled)
    {
        _isInputEnabled = isEnabled;
        _inputStartFrame = Time.frameCount;
    }

    private bool CanUseInput()
    {
        return _isInputEnabled && Time.frameCount != _inputStartFrame;
    }

    private void Select(int index)
    {
        if (_items.Length == 0)
            return;

        _selectedIndex = (index % _items.Length + _items.Length) % _items.Length;
        for (int i = 0; i < _items.Length; i++)
            _items[i].SetSelected(i == _selectedIndex);
    }

    // 사용자가 칸을 옮길 때. 실제로 바뀌었을 때만 이동음을 낸다
    private void MoveTo(int index)
    {
        int previous = _selectedIndex;
        Select(index);
        if (_selectedIndex != previous)
            MenuSound.PlayMove();
    }

    private void Choose()
    {
        if (_items.Length == 0)
            return;

        MenuSound.PlayConfirm();
        Chosen?.Invoke(_items[_selectedIndex]);
    }

    private void HandlePointerEntered(UI_MenuItem item)
    {
        if (_isInputEnabled)
            MoveTo(Array.IndexOf(_items, item));
    }

    private void HandleClicked(UI_MenuItem item)
    {
        if (!CanUseInput())
            return;

        Select(Array.IndexOf(_items, item));
        Choose();
    }
}
