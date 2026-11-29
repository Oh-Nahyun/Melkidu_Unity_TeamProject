using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 메뉴 칸(UI_MenuItem) 묶음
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

    // 키보드 · 마우스 입력을 받을지 정한다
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

    // 사용자가 칸을 옮길 때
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
