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

    [Tooltip("보스를 만드는 구역들. 비워 두면 씬의 모든 구역을 쓴다")]
    [SerializeField]
    private BattleZone[] _battleZones;

    private readonly bool[] _isLocked = new bool[SkillSlotCount];

    private BossSkillCopyPattern _skillCopy;
    private bool _isDual;

    private void Awake()
    {
        if (_slot == null)
            _slot = GetComponent<UI_SkillSlot>();

        if (_battleZones == null || _battleZones.Length == 0)
            _battleZones = FindObjectsByType<BattleZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnBossAppeared += HandleBossAppeared;
            zone.OnZoneReset += HandleZoneReset;
        }
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnBossAppeared -= HandleBossAppeared;
            zone.OnZoneReset -= HandleZoneReset;
        }

        ReleaseBoss();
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
        }

        // 씬에 미리 놓인 보스가 있으면 바로 연결한다
        if (_skillCopy == null)
            BindBoss(FindAnyObjectByType<BossSkillCopyPattern>());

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
    }

    // 직접 봉인을 걸고 풀 때 (테스트 등)
    public void SetSealed(bool isSealed)
    {
        _isLocked[(int)CurrentSkill] = isSealed;
        RefreshSeal();
    }

    private PlayerSkillSlot CurrentSkill => _isDual ? PlayerSkillSlot.DualBlade : PlayerSkillSlot.OneHand;

    private void HandleBossAppeared(GameObject boss)
    {
        BindBoss(boss.GetComponentInChildren<BossSkillCopyPattern>());
    }

    private void HandleZoneReset()
    {
        ReleaseBoss();
    }

    private void BindBoss(BossSkillCopyPattern skillCopy)
    {
        ReleaseBoss();
        if (skillCopy == null)
            return;

        _skillCopy = skillCopy;
        _skillCopy.SkillLocked += HandleSkillLocked;
        _skillCopy.SkillUnlocked += HandleSkillUnlocked;

        for (int i = 0; i < SkillSlotCount; i++)
        {
            _isLocked[i] = _skillCopy.IsSkillLocked((PlayerSkillSlot)i);
        }

        RefreshSeal();
    }

    // 보스와의 연결을 끊고 잠금 표시를 모두 지운다
    private void ReleaseBoss()
    {
        if (_skillCopy != null)
        {
            _skillCopy.SkillLocked -= HandleSkillLocked;
            _skillCopy.SkillUnlocked -= HandleSkillUnlocked;
            _skillCopy = null;
        }

        for (int i = 0; i < SkillSlotCount; i++)
        {
            _isLocked[i] = false;
        }

        RefreshSeal();
    }

    private void HandleSkillLocked(PlayerSkillSlot skill)
    {
        _isLocked[(int)skill] = true;
        RefreshSeal();
    }

    private void HandleSkillUnlocked(PlayerSkillSlot skill)
    {
        _isLocked[(int)skill] = false;
        RefreshSeal();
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
