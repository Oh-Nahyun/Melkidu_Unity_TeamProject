using System;
using UnityEngine;
using UnityEngine.InputSystem;

// 설정 화면 (지금은 사운드: 마스터 · BGM · 효과음). 연출 없이 한 번에 열리고 닫힌다.
// 키: W · S · ↑ · ↓ = 줄 고르기, A · D · ← · → = 고른 줄의 값 바꾸기, ESC = 돌아가기.
// 마우스: 줄에 올리면 그 줄을 고르고, 마름모 칸 · 화살표를 누르면 값이 바뀐다(UI_VolumeRow). 아래 "돌아가기"를 눌러도 닫힌다.
// 값은 바꿀 때마다 저장된다(SoundSettings). 열려 있는 동안 _hideWhileOpen(타이틀의 제목 · 메뉴 묶음)을 가린다.
// 열린 프레임에는 키를 받지 않는다. 설정을 고른 확인 키가 여기서 한 번 더 눌리지 않게 하기 위해서다.
// 줄을 옮기면 이동음(값을 바꿀 때의 소리는 UI_VolumeRow가 낸다), 닫으면 취소음을 낸다(MenuSound).
public class UI_SettingsPanel : MonoBehaviour
{
    // 위에서부터 차례대로
    [SerializeField]
    private UI_VolumeRow[] _rows;

    [Tooltip("누르면 닫히는 \"돌아가기\" 안내")]
    [SerializeField]
    private UI_PointerTarget _back;

    [Tooltip("열려 있는 동안 가릴 화면 (타이틀의 제목 · 메뉴 묶음). 비어 있으면 가리지 않는다")]
    [SerializeField]
    private CanvasGroup _hideWhileOpen;

    private int _selectedIndex;
    private int _openedFrame;
    private float _hiddenAlpha;
    private bool _hiddenBlocksRaycasts;

    // 닫혔을 때
    public event Action Closed;

    public bool IsOpen => gameObject.activeSelf;

    private void OnEnable()
    {
        foreach (UI_VolumeRow row in _rows)
            row.PointerEntered += HandleRowPointerEntered;

        if (_back != null)
            _back.Clicked += HandleBackClicked;
    }

    private void OnDisable()
    {
        foreach (UI_VolumeRow row in _rows)
            row.PointerEntered -= HandleRowPointerEntered;

        if (_back != null)
            _back.Clicked -= HandleBackClicked;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || Time.frameCount == _openedFrame)
            return;

        if (MenuInput.BackPressed(keyboard))
            CloseWithSound();
        else if (MenuInput.UpPressed(keyboard))
            MoveTo(_selectedIndex - 1);
        else if (MenuInput.DownPressed(keyboard))
            MoveTo(_selectedIndex + 1);
        else if (MenuInput.LeftPressed(keyboard))
            ChangeSelected(-1);
        else if (MenuInput.RightPressed(keyboard))
            ChangeSelected(1);
    }

    public void Open()
    {
        if (IsOpen)
            return;

        _openedFrame = Time.frameCount;
        gameObject.SetActive(true);
        Select(0);

        if (_hideWhileOpen != null)
        {
            _hiddenAlpha = _hideWhileOpen.alpha;
            _hiddenBlocksRaycasts = _hideWhileOpen.blocksRaycasts;
            _hideWhileOpen.alpha = 0f;
            _hideWhileOpen.blocksRaycasts = false;
        }
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        if (_hideWhileOpen != null)
        {
            _hideWhileOpen.alpha = _hiddenAlpha;
            _hideWhileOpen.blocksRaycasts = _hiddenBlocksRaycasts;
        }

        gameObject.SetActive(false);
        Closed?.Invoke();
    }

    // 끝에서 넘어가면 반대쪽 끝으로 돈다
    private void Select(int index)
    {
        if (_rows.Length == 0)
            return;

        _selectedIndex = (index % _rows.Length + _rows.Length) % _rows.Length;
        for (int i = 0; i < _rows.Length; i++)
            _rows[i].SetSelected(i == _selectedIndex);
    }

    // 사용자가 줄을 옮길 때. 실제로 바뀌었을 때만 이동음을 낸다
    private void MoveTo(int index)
    {
        int previous = _selectedIndex;
        Select(index);
        if (_selectedIndex != previous)
            MenuSound.PlayMove();
    }

    private void CloseWithSound()
    {
        MenuSound.PlayCancel();
        Close();
    }

    private void ChangeSelected(int delta)
    {
        if (_rows.Length > 0)
            _rows[_selectedIndex].Change(delta);
    }

    private void HandleRowPointerEntered(UI_VolumeRow row)
    {
        int index = Array.IndexOf(_rows, row);
        if (index >= 0 && index != _selectedIndex)
            MoveTo(index);
    }

    private void HandleBackClicked(UI_PointerTarget target)
    {
        CloseWithSound();
    }
}
