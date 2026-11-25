using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 설정 화면의 소리 크기 한 줄 (이름 · ‹ · 마름모 10칸 · › · 숫자). 0 ~ 10단계.
// - 마름모 칸을 누르면 그 칸까지 채운다 (왼쪽부터 1 ~ 10)
// - 양옆 화살표를 누르면 한 단계씩 줄이고 늘린다. 키보드(A · D · ← · →)는 설정 화면(UI_SettingsPanel)이 Change로 넘긴다
// - 바꾸면 바로 저장하고 소리에 넣는다 (SoundSettings)
// 마우스를 줄 위에 올리면 설정 화면에 알려 이 줄을 고르게 한다.
public class UI_VolumeRow : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField]
    private SoundSettingKind _kind;

    [SerializeField]
    private Text _label;

    [SerializeField]
    private Text _value;

    // 고른 줄에만 켜지는 빛 띠
    [SerializeField]
    private GameObject _highlight;

    // 왼쪽부터 1 ~ 10단계 칸
    [SerializeField]
    private Image[] _pips;

    [SerializeField]
    private UI_PointerTarget[] _pipTargets;

    [SerializeField]
    private UI_PointerTarget _decrease;

    [SerializeField]
    private UI_PointerTarget _increase;

    [SerializeField]
    private Graphic[] _arrows;

    [Header("그림")]
    [SerializeField]
    private Sprite _filledSprite;

    [SerializeField]
    private Sprite _emptySprite;

    [Header("색")]
    [SerializeField]
    private Color _selectedTextColor = new Color(0.957f, 0.91f, 0.8f, 1f);

    [SerializeField]
    private Color _normalTextColor = new Color(0.882f, 0.839f, 0.745f, 0.6f);

    [SerializeField]
    private Color _selectedFilledColor = new Color(0.91f, 0.78f, 0.494f, 1f);

    [SerializeField]
    private Color _normalFilledColor = new Color(0.612f, 0.51f, 0.314f, 1f);

    [SerializeField]
    private Color _selectedEmptyColor = new Color(0.788f, 0.639f, 0.369f, 0.5f);

    [SerializeField]
    private Color _normalEmptyColor = new Color(0.788f, 0.639f, 0.369f, 0.35f);

    [SerializeField]
    private Color _selectedArrowColor = new Color(0.91f, 0.78f, 0.494f, 1f);

    [SerializeField]
    private Color _normalArrowColor = new Color(0.788f, 0.639f, 0.369f, 0.45f);

    private int _level;
    private bool _isSelected;

    // 마우스가 이 줄에 올라왔을 때
    public event Action<UI_VolumeRow> PointerEntered;

    public int Level => _level;

    private void OnEnable()
    {
        foreach (UI_PointerTarget pip in _pipTargets)
            pip.Clicked += HandlePipClicked;

        if (_decrease != null)
            _decrease.Clicked += HandleDecreaseClicked;

        if (_increase != null)
            _increase.Clicked += HandleIncreaseClicked;

        _level = SoundSettings.GetLevel(_kind);
        Refresh();
    }

    private void OnDisable()
    {
        foreach (UI_PointerTarget pip in _pipTargets)
            pip.Clicked -= HandlePipClicked;

        if (_decrease != null)
            _decrease.Clicked -= HandleDecreaseClicked;

        if (_increase != null)
            _increase.Clicked -= HandleIncreaseClicked;
    }

    public void SetSelected(bool isSelected)
    {
        _isSelected = isSelected;
        Refresh();
    }

    // delta 단계만큼 바꾼다 (0 ~ 10을 넘지 않는다)
    public void Change(int delta)
    {
        SetLevel(_level + delta);
    }

    public void SetLevel(int level)
    {
        int clamped = Mathf.Clamp(level, 0, SoundSettings.MaxLevel);
        if (clamped == _level)
            return;

        _level = clamped;
        SoundSettings.SetLevel(_kind, _level);
        Refresh();
        MenuSound.PlayMove();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        PointerEntered?.Invoke(this);
    }

    private void Refresh()
    {
        Color textColor = _isSelected ? _selectedTextColor : _normalTextColor;
        if (_label != null)
            _label.color = textColor;

        if (_value != null)
        {
            _value.color = textColor;
            _value.text = _level.ToString();
        }

        if (_highlight != null)
            _highlight.SetActive(_isSelected);

        Color filled = _isSelected ? _selectedFilledColor : _normalFilledColor;
        Color empty = _isSelected ? _selectedEmptyColor : _normalEmptyColor;
        for (int i = 0; i < _pips.Length; i++)
        {
            bool isFilled = i < _level;
            _pips[i].sprite = isFilled ? _filledSprite : _emptySprite;
            _pips[i].color = isFilled ? filled : empty;
        }

        Color arrow = _isSelected ? _selectedArrowColor : _normalArrowColor;
        foreach (Graphic graphic in _arrows)
            graphic.color = arrow;
    }

    // 왼쪽부터 n번째 칸을 누르면 n단계
    private void HandlePipClicked(UI_PointerTarget pip)
    {
        int index = Array.IndexOf(_pipTargets, pip);
        if (index >= 0)
            SetLevel(index + 1);
    }

    private void HandleDecreaseClicked(UI_PointerTarget target)
    {
        Change(-1);
    }

    private void HandleIncreaseClicked(UI_PointerTarget target)
    {
        Change(1);
    }
}
