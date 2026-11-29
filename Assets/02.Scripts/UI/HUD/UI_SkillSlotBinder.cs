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

    // 임시: PlayerSkill이 봉인 시간을 내보내지 않아 같은 값(10초)을 따로 둔다. PlayerSkill에서 읽을 수 있게 되면 그 값으로 바꾼다
    [Tooltip("임시 값. PlayerSkill의 봉인 시간(_lockDuration)과 맞춘다")]
    [SerializeField]
    private float _tempLockDuration = 10f;

    private readonly bool[] _isLocked = new bool[SkillSlotCount];
    private readonly float[] _lockEndTimes = new float[SkillSlotCount];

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
        if (isSealed)
            _lockEndTimes[(int)CurrentSkill] = Time.time + _tempLockDuration;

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
        {
            _isLocked[i] = _playerSkill.IsSkillLocked((PlayerSkillSlot)i);
            if (_isLocked[i])
                _lockEndTimes[i] = Time.time + _tempLockDuration;
        }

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

    // 봉인될 때마다(다시 걸리면 처음부터) 풀릴 시각을 잡는다. PlayerSkill처럼 게임 시간을 따른다
    private void HandleSkillLockChanged(PlayerSkillSlot skill, bool isLocked)
    {
        _isLocked[(int)skill] = isLocked;
        if (isLocked)
            _lockEndTimes[(int)skill] = Time.time + _tempLockDuration;

        RefreshSeal();
    }

    private void ShowSealTime()
    {
        int index = (int)CurrentSkill;
        if (!_isLocked[index] || _tempLockDuration <= 0f)
        {
            _slot.ClearSealTime();
            return;
        }

        float remaining = Mathf.Max(0f, _lockEndTimes[index] - Time.time);
        _slot.SetSealTime(remaining / _tempLockDuration, remaining);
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
