using System;
using System.Collections;
using UnityEngine;

// 스킬 키 입력의 허브: 지금 무기에 맞는 스킬을 고르고, 쓸 수 있는지 판단하고, 보스 패턴 9의 스킬 봉인(잠금)을 관리한다
// 발동한 뒤의 동작은 한손검은 PlayerOneHandSkill, 쌍검은 PlayerDualBladeSkill이 맡는다
[RequireComponent(typeof(PlayerDualBlade))]
[RequireComponent(typeof(PlayerOneHandSkill))]
[RequireComponent(typeof(PlayerDualBladeSkill))]
public class PlayerSkill : MonoBehaviour, ISkillLockable
{
    [Header("스킬 봉인 (보스 패턴 9)")]
    [SerializeField] private float _lockDuration = 10f;

    // 컴포넌트
    private PlayerDualBlade _playerDualBlade;
    private PlayerOneHandSkill _playerOneHandSkill;
    private PlayerDualBladeSkill _playerDualBladeSkill;

    // 보스 찾기
    private BattleZone[] _battleZones;
    private BossSkillCopyPattern _bossSkillCopy;

    // 상수
    private static readonly int SlotCount = Enum.GetValues(typeof(PlayerSkillSlot)).Length;

    // 필드 값 (PlayerSkillSlot 번호 순서)
    private readonly bool[] _isLocked = new bool[SlotCount];
    private readonly Coroutine[] _unlockRoutines = new Coroutine[SlotCount];
    private float _unlockTime;

    public PlayerSkillSlot CurrentSlot => _playerDualBlade.IsDualBladeMode ? PlayerSkillSlot.DualBlade : PlayerSkillSlot.OneHand;

    // 지금 무기의 스킬이 봉인되지 않았고, 준비(한손검은 쿨타임, 쌍검은 1회 충전)도 끝났는지
    public bool CanUseCurrentSkill
    {
        get
        {
            PlayerSkillSlot slot = CurrentSlot;
            if (IsSkillLocked(slot)) return false;

            return slot == PlayerSkillSlot.DualBlade ? _playerDualBladeSkill.CanUse : _playerOneHandSkill.IsReady;
        }
    }

    // 스킬 슬롯 UI가 읽는 한손검 쿨타임 값을 그대로 전달한다
    public bool IsReady => _playerOneHandSkill.IsReady;
    public float MaxCooldown => _playerOneHandSkill.MaxCooldown;
    public float RemainingCooldown => _playerOneHandSkill.RemainingCooldown;

    // 봉인 전체 시간. UI가 남은 비율을 계산할 때 쓴다
    public float LockDuration => _lockDuration;

    // 봉인이 풀릴 때까지 남은 초. 봉인되지 않았으면 0
    public float LockRemainingTime => Mathf.Max(0f, _unlockTime - Time.time);

    // 봉인되거나 풀릴 때 (슬롯, 봉인 여부)
    public event Action<PlayerSkillSlot, bool> SkillLockChanged;

    private void Awake()
    {
        _playerDualBlade = GetComponent<PlayerDualBlade>();
        _playerOneHandSkill = GetComponent<PlayerOneHandSkill>();
        _playerDualBladeSkill = GetComponent<PlayerDualBladeSkill>();
        _battleZones = FindObjectsByType<BattleZone>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (BattleZone battleZone in _battleZones)
        {
            battleZone.OnBossAppeared += OnBossAppeared;
            battleZone.OnBossDefeated += OnBossDefeated;
            battleZone.OnZoneReset += OnZoneReset;
        }

        // BattleZone 없이 미리 배치해 둔 보스(보스 테스트 씬 등)도 구독한다
        BindBoss(FindAnyObjectByType<BossSkillCopyPattern>());
    }

    private void OnDisable()
    {
        foreach (BattleZone battleZone in _battleZones)
        {
            if (battleZone == null) continue;

            battleZone.OnBossAppeared -= OnBossAppeared;
            battleZone.OnBossDefeated -= OnBossDefeated;
            battleZone.OnZoneReset -= OnZoneReset;
        }

        // 꺼지면 코루틴이 멈추므로, 풀리지 않은 채 남지 않도록 봉인도 함께 푼다
        UnbindBoss();
    }

    // 패링에 성공하면 한손검 쿨타임이 줄어든다
    public void ReduceCooldown()
    {
        _playerOneHandSkill.ReduceCooldown();
    }

    public bool IsSkillLocked(PlayerSkillSlot slot)
    {
        return _isLocked[(int)slot];
    }

    // 보스 패턴 9가 모방한 스킬을 봉인한다. 봉인 중에 다시 잠기면 시간을 처음부터 다시 센다
    public void LockSkill(PlayerSkillSlot slot)
    {
        int index = (int)slot;
        if (_unlockRoutines[index] != null) StopCoroutine(_unlockRoutines[index]);

        _unlockRoutines[index] = StartCoroutine(UnlockAfterDelay(slot));
        _unlockTime = Time.time + _lockDuration;
        SetLocked(slot, true);
    }

    public void UnlockSkill(PlayerSkillSlot slot)
    {
        int index = (int)slot;
        if (_unlockRoutines[index] != null)
        {
            StopCoroutine(_unlockRoutines[index]);
            _unlockRoutines[index] = null;
        }

        _unlockTime = 0f;
        SetLocked(slot, false);
    }

    // 봉인 시간은 게임 시간(timeScale)을 따른다. 일시정지 중에는 줄지 않는다
    private IEnumerator UnlockAfterDelay(PlayerSkillSlot slot)
    {
        yield return new WaitForSeconds(_lockDuration);

        // 자기 자신을 StopCoroutine하지 않도록 핸들을 먼저 비운다
        _unlockRoutines[(int)slot] = null;
        UnlockSkill(slot);
    }

    private void UnlockAllSkills()
    {
        for (int i = 0; i < SlotCount; i++) UnlockSkill((PlayerSkillSlot)i);
    }

    private void SetLocked(PlayerSkillSlot slot, bool isLocked)
    {
        int index = (int)slot;
        if (_isLocked[index] == isLocked) return;

        _isLocked[index] = isLocked;
        SkillLockChanged?.Invoke(slot, isLocked);
    }

    private void OnBossAppeared(GameObject boss)
    {
        BindBoss(boss.GetComponentInChildren<BossSkillCopyPattern>());
    }

    private void OnBossDefeated(GameObject boss)
    {
        UnbindBoss();
    }

    private void OnZoneReset()
    {
        UnbindBoss();
    }

    private void BindBoss(BossSkillCopyPattern bossSkillCopy)
    {
        if (bossSkillCopy == null || bossSkillCopy == _bossSkillCopy) return;

        UnbindBoss();
        _bossSkillCopy = bossSkillCopy;
        _bossSkillCopy.SkillCopyUsed += LockSkill;
    }

    // 보스가 사라지면 남은 봉인도 함께 푼다
    private void UnbindBoss()
    {
        if (_bossSkillCopy != null) _bossSkillCopy.SkillCopyUsed -= LockSkill;

        _bossSkillCopy = null;
        UnlockAllSkills();
    }
}
