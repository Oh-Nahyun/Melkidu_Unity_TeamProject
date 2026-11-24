using System;
using UnityEngine;

// 플레이어 스킬 상태를 스킬 칸(UI_SkillSlot)에 연결한다. 플레이어 · 보스 코드는 읽기만 한다.
// - 한손검 스킬(PlayerSkill): 남은 쿨타임을 알려주지 않아, 사용 가능 → 불가로 바뀐 순간부터 _oneHandCooldown 초를 센다.
//   PlayerSkill이 다시 사용 가능해지면 센 값과 상관없이 바로 사용 가능으로 바꾼다
// - 쌍검 스킬(PlayerDualBladeSkill): 쌍검 모드마다 한 번 쓸 수 있어, 쿨타임 대신 이번에 썼는지만 보여 준다
// - 무기 전환은 알리는 이벤트가 없어 PlayerDualBlade 상태를 매 프레임 확인한다 (UI_PlayerHudBinder와 같은 방식)
// - 봉인: 보스 패턴 9(BossSkillCopyPattern)가 스킬을 잠그고 풀 때 내는 이벤트를 받는다. 잠금은 스킬별이라
//   지금 든 무기의 스킬이 잠겨 있을 때만 봉인 문양을 보여 준다. 실제로 스킬을 막는 처리는 플레이어 쪽(ISkillLockable)이 맡는다
// - 보스는 구역(BattleZone)이 만들 때 연결하고, 구역을 다시 시작하면 잠금 표시를 모두 지운다
public class UI_SkillSlotBinder : MonoBehaviour
{
    // 센 쿨타임이 끝났는데 PlayerSkill이 아직 사용 불가일 때 보여 줄 최소 남은 초
    private const float MinShownSeconds = 0.1f;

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

    [Tooltip("한손검 스킬 쿨타임 (초). PlayerSkill의 쿨타임과 맞춘다")]
    [SerializeField]
    private float _oneHandCooldown = 8f;

    private readonly bool[] _isLocked = new bool[SkillSlotCount];

    private BossSkillCopyPattern _skillCopy;
    private bool _isDual;
    private bool _wasOneHandReady = true;
    private float _oneHandReadyTime;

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

        TrackOneHandCooldown();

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

    // 직접 봉인을 걸고 풀 때 (테스트 등). 지금 든 무기의 스킬에 건다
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

    // 쌍검 모드 동안에도 한손검 쿨타임은 흐르므로 모드와 상관없이 센다
    private void TrackOneHandCooldown()
    {
        bool isReady = _playerSkill.IsReady;
        if (_wasOneHandReady && !isReady)
            _oneHandReadyTime = Time.time + _oneHandCooldown;

        _wasOneHandReady = isReady;
    }

    private void ShowOneHand()
    {
        if (_playerSkill.IsReady)
        {
            _slot.SetReady();
            return;
        }

        float remaining = Mathf.Max(MinShownSeconds, _oneHandReadyTime - Time.time);
        float ratio = _oneHandCooldown > 0f ? remaining / _oneHandCooldown : 0f;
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
