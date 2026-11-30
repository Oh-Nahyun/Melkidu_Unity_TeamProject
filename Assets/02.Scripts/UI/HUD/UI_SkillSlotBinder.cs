using System;
using UnityEngine;

// 플레이어 스킬 상태를 스킬 칸(UI_SkillSlot)에 연결한다
public class UI_SkillSlotBinder : MonoBehaviour
{
    private static readonly int SkillSlotCount = Enum.GetValues(typeof(PlayerSkillSlot)).Length;

    [SerializeField]
    private UI_SkillSlot _slot;

    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField]
    private PlayerSkill _playerSkill;

    [Tooltip("비워 두면 PlayerSkill과 같은 오브젝트에서 찾는다")]
    [SerializeField]
    private PlayerDualBladeSkill _dualBladeSkill;

    [Tooltip("비워 두면 PlayerSkill과 같은 오브젝트에서 찾는다")]
    [SerializeField]
    private PlayerDualBlade _playerDualBlade;

    [Tooltip("비워 두면 PlayerSkill과 같은 오브젝트에서 찾는다")]
    [SerializeField]
    private PlayerInputReader _inputReader;

    private readonly bool[] _isLocked = new bool[SkillSlotCount];
    // 테스트 메뉴로 직접 건 봉인이 풀릴 시각. PlayerSkill이 건 봉인은 PlayerSkill의 남은 시간을 쓴다
    private readonly float[] _testLockEndTimes = new float[SkillSlotCount];

    private bool _isDual;
    private bool _isBound;

    private void Awake()
    {
        if (_slot == null)
            _slot = GetComponent<UI_SkillSlot>();
    }

    private void OnEnable()
    {
        Bind();
    }

    private void OnDisable()
    {
        Unbind();
    }

    private void Start()
    {
        if (_playerSkill == null)
            _playerSkill = FindAnyObjectByType<PlayerSkill>();

        if (_playerSkill != null)
        {
            if (_dualBladeSkill == null)
                _dualBladeSkill = _playerSkill.GetComponent<PlayerDualBladeSkill>();

            if (_playerDualBlade == null)
                _playerDualBlade = _playerSkill.GetComponent<PlayerDualBlade>();

            if (_inputReader == null)
                _inputReader = _playerSkill.GetComponent<PlayerInputReader>();
        }

        Bind();

        if (_slot == null)
            return;

        _isDual = _playerDualBlade != null && _playerDualBlade.IsDualBladeMode;
        _slot.SetMode(_isDual);
        _slot.SetReady();
        RefreshSeal();
    }

    private void Update()
    {
        if (_slot == null || _playerSkill == null)
            return;

        bool isDual = _playerDualBlade != null && _playerDualBlade.IsDualBladeMode;
        if (isDual != _isDual)
        {
            _isDual = isDual;
            _slot.SetMode(isDual);
            RefreshSeal();
        }

        if (isDual)
            ShowDualBlade();
        else
            ShowOneHand();

        ShowSealTime();
    }

    // 직접 봉인을 걸고 풀 때 (테스트 등)
    public void SetSealed(bool isSealed)
    {
        _isLocked[(int)CurrentSkill] = isSealed;
        if (isSealed && _playerSkill != null)
            _testLockEndTimes[(int)CurrentSkill] = Time.time + _playerSkill.LockDuration;

        RefreshSeal();
    }

    private PlayerSkillSlot CurrentSkill => _isDual ? PlayerSkillSlot.DualBlade : PlayerSkillSlot.OneHand;

    // 봉인은 플레이어 스킬(PlayerSkill)이 관리하므로 그 알림을 받아 표시한다
    private void Bind()
    {
        if (_isBound || _playerSkill == null)
            return;

        _isBound = true;
        _playerSkill.SkillLockChanged += HandleSkillLockChanged;
        if (_inputReader != null)
            _inputReader.SkillDownEvent += HandleSkillDown;

        for (int i = 0; i < SkillSlotCount; i++)
            _isLocked[i] = _playerSkill.IsSkillLocked((PlayerSkillSlot)i);

        RefreshSeal();
    }

    private void Unbind()
    {
        if (!_isBound)
            return;

        _isBound = false;
        if (_playerSkill != null)
            _playerSkill.SkillLockChanged -= HandleSkillLockChanged;

        if (_inputReader != null)
            _inputReader.SkillDownEvent -= HandleSkillDown;
    }

    private void HandleSkillLockChanged(PlayerSkillSlot skill, bool isLocked)
    {
        _isLocked[(int)skill] = isLocked;
        RefreshSeal();
    }

    private void ShowSealTime()
    {
        int index = (int)CurrentSkill;
        float duration = _playerSkill.LockDuration;
        if (!_isLocked[index] || duration <= 0f)
        {
            _slot.ClearSealTime();
            return;
        }

        float remaining = _playerSkill.IsSkillLocked(CurrentSkill)
            ? _playerSkill.LockRemainingTime
            : Mathf.Max(0f, _testLockEndTimes[index] - Time.time);
        _slot.SetSealTime(Mathf.Clamp01(remaining / duration), remaining);
    }

    // 봉인된 스킬을 쓰려고 하면 칸을 흔들고 거부음을 낸다
    private void HandleSkillDown()
    {
        if (_slot == null || !_playerSkill.IsSkillLocked(_playerSkill.CurrentSlot))
            return;

        _slot.PlayDenied();
        MenuSound.PlayCancel();
    }

    private void RefreshSeal()
    {
        if (_slot != null)
            _slot.SetSealed(_isLocked[(int)CurrentSkill]);
    }

    private void ShowOneHand()
    {
        if (_playerSkill.IsReady)
        {
            _slot.SetReady();
            return;
        }

        float remaining = _playerSkill.RemainingCooldown;
        float max = _playerSkill.MaxCooldown;
        float ratio = max > 0f ? Mathf.Clamp01(remaining / max) : 0f;
        _slot.SetCooldown(ratio, remaining);
    }

    private void ShowDualBlade()
    {
        if (_dualBladeSkill == null || _dualBladeSkill.CanUse)
            _slot.SetReady();
        else
            _slot.SetSpent();
    }

    [ContextMenu("테스트/지금 무기 스킬 봉인 켜기")]
    private void TestSealOn()
    {
        SetSealed(true);
    }

    [ContextMenu("테스트/지금 무기 스킬 봉인 끄기")]
    private void TestSealOff()
    {
        SetSealed(false);
    }
}
