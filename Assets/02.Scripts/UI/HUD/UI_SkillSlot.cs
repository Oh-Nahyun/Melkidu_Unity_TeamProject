using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 화면 아래 가운데 스킬 칸(마름모 인장).
// - 사용 가능: 아이콘이 밝고 테두리가 무기 색(한손검 금빛 / 쌍검 진홍)으로 빛난다. 다시 쓸 수 있게 되는 순간 한 번 반짝인다
// - 쿨타임: 아이콘이 어두워지고, 남은 비율만큼 시계 방향 그림자가 덮이며 경계에 불씨 선과 남은 초가 붙는다
// - 사용함(쌍검): 쌍검 모드마다 한 번만 쓰는 스킬이라 남은 초 없이 어둡게만 둔다
// - 봉인(보스 기술): 붉게 물들고 사슬과 자물쇠가 걸린다. 남은 초는 보여 주지 않는다. 다른 상태보다 앞선다
// 무기를 바꾸면 아이콘 묶음(한손검 / 쌍검)을 바꾼다. 상태는 UI_SkillSlotBinder가 넣는다.
public class UI_SkillSlot : MonoBehaviour
{
    private const float FullTurnDegrees = 360f;
    private const float TenthsPerSecond = 10f;
    private const int SecondsWithoutDecimal = 10;

    [Header("아이콘")]
    [SerializeField]
    private Image _icon;

    [SerializeField]
    private Sprite _oneHandReady;

    [SerializeField]
    private Sprite _oneHandDim;

    [SerializeField]
    private Sprite _oneHandSealed;

    [SerializeField]
    private Sprite _dualReady;

    [SerializeField]
    private Sprite _dualDim;

    [SerializeField]
    private Sprite _dualSealed;

    [Header("상태 표시")]
    [SerializeField]
    private Image _frame;

    [Tooltip("사용 가능할 때 뒤에서 번지는 빛")]
    [SerializeField]
    private Image _glow;

    [Tooltip("Filled · Radial 360 · 위에서 시계 방향. 남은 비율만큼 덮는다")]
    [SerializeField]
    private Image _cooldownShade;

    [Tooltip("쿨타임 경계의 불씨 선. 피벗이 마름모 가운데(아래 가운데)")]
    [SerializeField]
    private RectTransform _emberLine;

    [SerializeField]
    private Text _secondsText;

    [SerializeField]
    private GameObject _sealGroup;

    [SerializeField]
    private CanvasGroup _key;

    [Header("색")]
    [SerializeField]
    private Color _oneHandColor = new Color(0.85f, 0.70f, 0.42f);

    [SerializeField]
    private Color _dualColor = new Color(0.77f, 0.22f, 0.31f);

    [SerializeField]
    private Color _sealColor = new Color(0.82f, 0.19f, 0.23f);

    [Tooltip("쿨타임 · 사용함일 때 테두리")]
    [SerializeField]
    private Color _idleFrameColor = new Color(0.85f, 0.70f, 0.42f, 0.55f);

    [Range(0f, 1f)]
    [SerializeField]
    private float _idleKeyAlpha = 0.45f;

    [Range(0f, 1f)]
    [SerializeField]
    private float _glowAlpha = 0.7f;

    [Header("다시 쓸 수 있게 될 때 반짝임")]
    [SerializeField]
    private float _readyFlashDuration = 0.45f;

    [SerializeField]
    private float _readyFlashScale = 1.12f;

    private enum SlotState
    {
        Ready,
        Cooldown,
        Spent
    }

    private SlotState _state = SlotState.Ready;
    private bool _isDual;
    private bool _isSealed;
    private float _remaining01;
    private float _seconds;
    private int _shownTenths = -1;
    private Coroutine _flashRoutine;

    public bool IsSealed => _isSealed;

    private void OnEnable()
    {
        Refresh();
    }

    private void OnDisable()
    {
        StopFlash();
    }

    // 무기에 맞는 아이콘 묶음으로 바꾼다
    public void SetMode(bool isDual)
    {
        if (_isDual == isDual)
            return;

        _isDual = isDual;
        Refresh();
    }

    // 이미 사용 가능이면 아무것도 하지 않는다 (매 프레임 불려도 된다)
    public void SetReady()
    {
        if (_state == SlotState.Ready)
            return;

        _state = SlotState.Ready;
        Refresh();

        if (!_isSealed)
            PlayFlash();
    }

    // remaining01: 남은 비율(1 → 0), seconds: 남은 초
    public void SetCooldown(float remaining01, float seconds)
    {
        bool isNew = _state != SlotState.Cooldown;
        _state = SlotState.Cooldown;
        _remaining01 = Mathf.Clamp01(remaining01);
        _seconds = Mathf.Max(0f, seconds);

        if (isNew)
            Refresh();
        else
            ApplyCooldown();
    }

    // 쌍검 스킬처럼 이번에는 다시 쓸 수 없는 상태
    public void SetSpent()
    {
        if (_state == SlotState.Spent)
            return;

        _state = SlotState.Spent;
        Refresh();
    }

    public void SetSealed(bool isSealed)
    {
        if (_isSealed == isSealed)
            return;

        _isSealed = isSealed;
        if (isSealed)
            StopFlash();

        Refresh();
    }

    private void Refresh()
    {
        bool isReady = _state == SlotState.Ready && !_isSealed;
        bool isCooling = _state == SlotState.Cooldown && !_isSealed;
        Color weaponColor = _isDual ? _dualColor : _oneHandColor;

        if (_icon != null)
            _icon.sprite = _isSealed ? SealedSprite : (isReady ? ReadySprite : DimSprite);

        if (_frame != null)
            _frame.color = _isSealed ? _sealColor : (isReady ? weaponColor : _idleFrameColor);

        if (_glow != null)
        {
            _glow.enabled = isReady;
            _glow.color = WithAlpha(weaponColor, _glowAlpha);
        }

        if (_cooldownShade != null)
            _cooldownShade.enabled = isCooling;

        if (_emberLine != null)
            _emberLine.gameObject.SetActive(isCooling);

        if (_secondsText != null)
            _secondsText.enabled = isCooling;

        if (_sealGroup != null)
            _sealGroup.SetActive(_isSealed);

        if (_key != null)
            _key.alpha = isReady ? 1f : _idleKeyAlpha;

        // 글자를 다시 쓰도록 표시 값을 비운다
        _shownTenths = -1;
        if (isCooling)
            ApplyCooldown();
    }

    private void ApplyCooldown()
    {
        if (_isSealed)
            return;

        if (_cooldownShade != null)
            _cooldownShade.fillAmount = _remaining01;

        if (_emberLine != null)
            _emberLine.localRotation = Quaternion.Euler(0f, 0f, -_remaining01 * FullTurnDegrees);

        // 0.1초 단위가 바뀔 때만 글자를 다시 만든다
        int tenths = Mathf.CeilToInt(_seconds * TenthsPerSecond);
        if (tenths == _shownTenths || _secondsText == null)
            return;

        _shownTenths = tenths;
        float shown = tenths / TenthsPerSecond;
        _secondsText.text = shown >= SecondsWithoutDecimal ? Mathf.CeilToInt(shown).ToString() : shown.ToString("0.0");
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private Sprite ReadySprite => _isDual ? _dualReady : _oneHandReady;
    private Sprite DimSprite => _isDual ? _dualDim : _oneHandDim;
    private Sprite SealedSprite => _isDual ? _dualSealed : _oneHandSealed;

    private void PlayFlash()
    {
        StopFlash();
        if (isActiveAndEnabled)
            _flashRoutine = StartCoroutine(FlashRoutine());
    }

    private void StopFlash()
    {
        if (_flashRoutine != null)
        {
            StopCoroutine(_flashRoutine);
            _flashRoutine = null;
        }

        transform.localScale = Vector3.one;
    }

    // 살짝 커졌다가 돌아오며 빛이 한 번 세게 번진다. 시간 정지(히트스톱)와 상관없이 흐른다
    private IEnumerator FlashRoutine()
    {
        float elapsed = 0f;
        while (elapsed < _readyFlashDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _readyFlashDuration);
            float pulse = Mathf.Sin(t * Mathf.PI);
            transform.localScale = Vector3.one * Mathf.Lerp(1f, _readyFlashScale, pulse);

            if (_glow != null)
                _glow.color = WithAlpha(_glow.color, Mathf.Lerp(_glowAlpha, 1f, pulse));

            yield return null;
        }

        _flashRoutine = null;
        transform.localScale = Vector3.one;
        Refresh();
    }
}
