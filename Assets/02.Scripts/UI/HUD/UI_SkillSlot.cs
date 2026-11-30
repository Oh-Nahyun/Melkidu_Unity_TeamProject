using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 화면 아래 가운데 스킬 칸(마름모 인장).
public class UI_SkillSlot : MonoBehaviour
{
    private const float FullTurnDegrees = 360f;
    private const float TenthsPerSecond = 10f;
    private const int SecondsWithoutDecimal = 10;
    private const float DeniedFrameFlash = 0.6f;
    private const string SealTintName = "SealTint";
    private const float EaseOutBackOvershoot = 1.70158f;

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

    [Tooltip("봉인 중 아이콘을 붉게 덮는 그림. 남은 시간만큼 채워진다. 비워 두면 봉인 묶음 아래 SealTint를 찾는다")]
    [SerializeField]
    private Image _sealTint;

    [Tooltip("봉인 덮개에 쓸 흰 마름모 그림. 넣으면 아래 색으로 칠한다 (비우면 SealTint 원래 그림)")]
    [SerializeField]
    private Sprite _sealFillSprite;

    [SerializeField]
    private Color _sealFillColor = new Color(0.4f, 0.02f, 0.04f, 0.68f);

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

    [Header("봉인 중 쓰려고 할 때 흔들림")]
    [SerializeField]
    private float _deniedDuration = 0.35f;

    [SerializeField]
    private float _deniedShakeDistance = 8f;

    [Tooltip("흔들림 동안 좌우로 오가는 횟수")]
    [SerializeField]
    private int _deniedShakeCount = 3;

    [Header("잠기고 풀릴 때")]
    [SerializeField]
    private float _lockDuration = 0.3f;

    [Tooltip("잠길 때 사슬이 이 크기에서 내려앉는다")]
    [SerializeField]
    private float _lockStartScale = 1.6f;

    [SerializeField]
    private float _unlockDuration = 0.4f;

    [Tooltip("풀릴 때 사슬이 이 크기까지 커지며 사라진다")]
    [SerializeField]
    private float _unlockEndScale = 1.3f;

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
    private Coroutine _deniedRoutine;
    private bool _hasSealTime;
    private Coroutine _sealRoutine;
    private CanvasGroup _sealCanvasGroup;
    private float _sealRemaining01;
    private float _sealSeconds;
    private Vector3 _deniedBasePosition;

    public bool IsSealed => _isSealed;

    private void Awake()
    {
        if (_sealTint == null && _sealGroup != null)
        {
            Transform tint = _sealGroup.transform.Find(SealTintName);
            if (tint != null)
                _sealTint = tint.GetComponent<Image>();
        }

        // 봉인 묶음 안에 있으면 사슬 · 자물쇠 위에 그려지므로, 쿨타임 덮개 자리(아이콘 위, 테두리 · 사슬 아래)로 꺼낸다
        if (_sealTint != null && _sealGroup != null && _sealTint.transform.IsChildOf(_sealGroup.transform))
        {
            _sealTint.transform.SetParent(transform, true);
            Transform below = _cooldownShade != null ? _cooldownShade.transform : _icon != null ? _icon.transform : null;
            if (below != null)
                _sealTint.transform.SetSiblingIndex(below.GetSiblingIndex() + 1);
        }

        // 쿨타임 덮개처럼 위에서 시계 방향으로 걷히게 한다
        if (_sealTint != null)
        {
            if (_sealFillSprite != null)
            {
                _sealTint.sprite = _sealFillSprite;
                _sealTint.color = _sealFillColor;
            }

            _sealTint.type = Image.Type.Filled;
            _sealTint.fillMethod = Image.FillMethod.Radial360;
            _sealTint.fillOrigin = (int)Image.Origin360.Top;
            _sealTint.fillClockwise = true;
        }

        // 봉인 중에도 남은 초가 사슬 · 자물쇠 위에 보이도록 맨 앞에 그린다
        if (_secondsText != null)
            _secondsText.transform.SetAsLastSibling();
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void OnDisable()
    {
        StopFlash();
        StopDenied();
        StopSealAnimation();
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

    // 봉인이 풀리기까지 남은 비율(1 → 0)과 남은 초. 봉인 중일 때만 보인다
    public void SetSealTime(float remaining01, float seconds)
    {
        bool isNew = !_hasSealTime;
        _hasSealTime = true;
        _sealRemaining01 = Mathf.Clamp01(remaining01);
        _sealSeconds = Mathf.Max(0f, seconds);

        if (isNew)
            Refresh();
        else if (_isSealed)
            ApplyTimer(_sealTint, _sealRemaining01, _sealSeconds);
    }

    public void ClearSealTime()
    {
        if (!_hasSealTime)
            return;

        _hasSealTime = false;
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
        PlaySealAnimation(isSealed);
    }

    private void Refresh()
    {
        bool isReady = _state == SlotState.Ready && !_isSealed;
        bool isCooling = _state == SlotState.Cooldown && !_isSealed;
        bool isSealTiming = _isSealed && _hasSealTime;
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

        if (_sealTint != null)
        {
            _sealTint.enabled = _isSealed;
            _sealTint.fillAmount = isSealTiming ? _sealRemaining01 : 1f;
        }

        if (_emberLine != null)
            _emberLine.gameObject.SetActive(isCooling);

        if (_secondsText != null)
            _secondsText.enabled = isCooling || isSealTiming;

        if (_sealGroup != null)
            _sealGroup.SetActive(_isSealed || _sealRoutine != null);

        if (_key != null)
            _key.alpha = isReady ? 1f : _idleKeyAlpha;

        // 글자를 다시 쓰도록 표시 값을 비운다
        _shownTenths = -1;
        if (isCooling)
            ApplyCooldown();
        else if (isSealTiming)
            ApplyTimer(_sealTint, _sealRemaining01, _sealSeconds);
    }

    private void ApplyCooldown()
    {
        if (_isSealed)
            return;

        if (_emberLine != null)
            _emberLine.localRotation = Quaternion.Euler(0f, 0f, -_remaining01 * FullTurnDegrees);

        ApplyTimer(_cooldownShade, _remaining01, _seconds);
    }

    // 덮개를 남은 비율만큼 채우고 남은 초를 쓴다 (쿨타임: 검은 덮개, 봉인: 붉은 덮개)
    private void ApplyTimer(Image cover, float remaining01, float seconds)
    {
        if (cover != null)
            cover.fillAmount = remaining01;

        // 0.1초 단위가 바뀔 때만 글자를 다시 만든다
        int tenths = Mathf.CeilToInt(seconds * TenthsPerSecond);
        if (tenths == _shownTenths || _secondsText == null)
            return;

        _shownTenths = tenths;
        float shown = tenths / TenthsPerSecond;
        _secondsText.text = shown >= SecondsWithoutDecimal ? Mathf.CeilToInt(shown).ToString() : shown.ToString("0.0");
    }

    // 잠길 때: 사슬이 크게 나타나며 내려앉는다. 풀릴 때: 사슬이 커지며 사라지고, 쓸 수 있으면 칸이 반짝인다
    private void PlaySealAnimation(bool isSealed)
    {
        StopSealAnimation();
        if (_sealGroup == null || !isActiveAndEnabled)
            return;

        if (_sealCanvasGroup == null && !_sealGroup.TryGetComponent(out _sealCanvasGroup))
            _sealCanvasGroup = _sealGroup.AddComponent<CanvasGroup>();

        _sealGroup.SetActive(true);
        _sealRoutine = StartCoroutine(isSealed ? LockRoutine() : UnlockRoutine());
    }

    private void StopSealAnimation()
    {
        if (_sealRoutine == null)
            return;

        StopCoroutine(_sealRoutine);
        _sealRoutine = null;
        ResetSealGroup();
        Refresh();
    }

    private void ResetSealGroup()
    {
        if (_sealGroup != null)
            _sealGroup.transform.localScale = Vector3.one;

        if (_sealCanvasGroup != null)
            _sealCanvasGroup.alpha = 1f;
    }

    private IEnumerator LockRoutine()
    {
        Transform seal = _sealGroup.transform;
        float elapsed = 0f;
        while (elapsed < _lockDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _lockDuration);
            seal.localScale = Vector3.one * Mathf.LerpUnclamped(_lockStartScale, 1f, EaseOutBack(t));
            _sealCanvasGroup.alpha = Mathf.Clamp01(t * 2f);

            if (_frame != null)
                _frame.color = Color.Lerp(Color.white, _sealColor, t);

            yield return null;
        }

        _sealRoutine = null;
        ResetSealGroup();
        Refresh();
    }

    private IEnumerator UnlockRoutine()
    {
        Transform seal = _sealGroup.transform;
        float elapsed = 0f;
        while (elapsed < _unlockDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _unlockDuration);
            seal.localScale = Vector3.one * Mathf.Lerp(1f, _unlockEndScale, t);
            _sealCanvasGroup.alpha = 1f - t * t;
            yield return null;
        }

        _sealRoutine = null;
        ResetSealGroup();
        Refresh();

        if (_state == SlotState.Ready)
            PlayFlash();
    }

    // 끝에서 살짝 넘쳤다가 돌아온다
    private static float EaseOutBack(float t)
    {
        float u = t - 1f;
        return 1f + (EaseOutBackOvershoot + 1f) * u * u * u + EaseOutBackOvershoot * u * u;
    }

    // 봉인된 스킬을 쓰려고 할 때 칸을 좌우로 흔들고 테두리를 번쩍인다
    public void PlayDenied()
    {
        if (!isActiveAndEnabled)
            return;

        StopDenied();
        _deniedRoutine = StartCoroutine(DeniedRoutine());
    }

    private void StopDenied()
    {
        if (_deniedRoutine == null)
            return;

        StopCoroutine(_deniedRoutine);
        _deniedRoutine = null;
        transform.localPosition = _deniedBasePosition;
        Refresh();
    }

    private IEnumerator DeniedRoutine()
    {
        _deniedBasePosition = transform.localPosition;
        float elapsed = 0f;
        while (elapsed < _deniedDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _deniedDuration);
            float fade = 1f - t;
            float offset = Mathf.Sin(t * _deniedShakeCount * 2f * Mathf.PI) * _deniedShakeDistance * fade;
            transform.localPosition = _deniedBasePosition + Vector3.right * offset;

            if (_frame != null)
                _frame.color = Color.Lerp(_sealColor, Color.white, fade * DeniedFrameFlash);

            yield return null;
        }

        _deniedRoutine = null;
        transform.localPosition = _deniedBasePosition;
        Refresh();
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

    // 살짝 커졌다가 돌아오며 빛이 한 번 세게 번진다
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
