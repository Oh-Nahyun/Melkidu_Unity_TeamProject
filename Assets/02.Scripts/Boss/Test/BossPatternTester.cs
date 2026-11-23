using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

public class BossPatternTester : MonoBehaviour
{
    private const string IntervalMethodName = "PatternIntervalCoroutine";
    private const string StateMachineFieldName = "_stateMachine";
    private const string CurrentPhaseFieldName = "_currentPhase";
    private const string LeftHandSwordFieldName = "_leftHandSword";

    private const float GuiMargin = 10f;
    private const float GuiWidth = 360f;
    private const float GuiLineHeight = 20f;

    private const string PatternClassPrefix = "Boss";
    private const string PatternClassSuffix = "Pattern";

    private static readonly Key[] PatternKeys =
    {
        Key.F1,
        Key.F2,
        Key.F3,
        Key.F4,
        Key.F5,
        Key.F6,
        Key.F7,
        Key.F8,
        Key.F9
    };

    private const Key AutoModeKey = Key.F10;
    private const Key GroggyKey = Key.G;
    private const Key PhaseTransitionKey = Key.P;

    [Header("테스트할 보스")]
    [SerializeField] private BossController _bossController;

    [Header("화면에 키 안내 표시 여부")]
    [SerializeField] private bool _showGuide = true;

    [Header("패턴이 끝난 뒤 패턴 사이 간격 행동(회피·걷기)까지 실행할지 여부")]
    [SerializeField] private bool _runIntervalAfterPattern = true;

    // 간격 행동을 끊었을 때 걷기·회피를 멈추기 위한 보스 이동 컴포넌트
    private BossMove _bossMove;

    // 그로기를 일으키기 위한 패링 누적 컴포넌트
    private ParryStack _parryStack;

    // P 키로 1페이즈 체력을 없애 페이즈 전환을 일으키기 위한 보스 체력
    private BossHealth _bossHealth;

    // P 키로 페이즈 전환을 요청했지만 아직 전투 상태가 아니라 기다리는 중인지 확인용 변수
    private bool _isPhaseTransitionRequested;

    // 검 던지기를 2페이즈로 미리 볼 때 켜고, 끝나면 원래 페이즈에 맞게 되돌릴 왼손 검
    private GameObject _leftHandSword;

    // G 키로 그로기를 요청했지만 아직 들어가지 못한 상태인지 확인용 변수
    private bool _isGroggyRequested;

    // BossController의 패턴 사이 간격 행동 코루틴 메서드
    private MethodInfo _intervalMethod;

    // 그로기에 들어갈 수 있는 상태(전투 중)인지 확인하기 위한 BossController의 상태 머신 필드
    private FieldInfo _stateMachineField;

    // 검 던지기 패턴을 1페이즈·2페이즈로 번갈아 보기 위해 바꾸는 BossController의 현재 페이즈 필드
    private FieldInfo _currentPhaseField;

    // 다음 검 던지기를 2페이즈(오른손 → 왼손)로 실행할지 여부. 누를 때마다 번갈아 바뀐다
    private bool _isNextSwordThrowPhase2;

    // 테스트 중 페이즈를 임시로 바꿨는지와 되돌릴 원래 페이즈
    private bool _hasPhaseOverride;
    private BossPhase _originalPhase;

    // 패턴 9(스킬 모방)와, 다음에 모방할 스킬. F9 를 누를 때마다 한손검 → 쌍검 → 한손검 순서로 번갈아 바뀐다
    private BossSkillCopyPattern _skillCopyPattern;
    private PlayerSkillSlot _nextSkillCopySlot = PlayerSkillSlot.OneHand;

    // 패턴 종류별로 실제 실행할 패턴 컴포넌트
    private readonly Dictionary<BossPatternType, BossPatternBase> _patterns =
        new Dictionary<BossPatternType, BossPatternBase>();

    // 테스트로 실행 중인 패턴과 그 코루틴
    private BossPatternBase _runningPattern;
    private Coroutine _patternCoroutine;

    // 화면 안내 문구
    private string _guideText;
    private int _guideLineCount;
    private string _statusText = "자동 전투";

    private void Start()
    {
        if (_bossController == null)
        {
            _bossController = FindFirstObjectByType<BossController>();
        }

        if (_bossController == null)
        {
            Debug.LogError($"{nameof(BossPatternTester)}: 씬에서 {nameof(BossController)}를 찾지 못했습니다.", this);
            enabled = false;
            return;
        }

        _bossMove = _bossController.GetComponent<BossMove>();
        _parryStack = _bossController.GetComponent<ParryStack>();
        _bossHealth = _bossController.GetComponent<BossHealth>();

        FieldInfo leftHandSwordField = typeof(BossController).GetField(
            LeftHandSwordFieldName,
            BindingFlags.Instance | BindingFlags.NonPublic
        );

        _leftHandSword = (leftHandSwordField != null) ? leftHandSwordField.GetValue(_bossController) as GameObject : null;

        _intervalMethod = typeof(BossController).GetMethod(
            IntervalMethodName,
            BindingFlags.Instance | BindingFlags.NonPublic
        );

        _stateMachineField = typeof(BossController).GetField(
            StateMachineFieldName,
            BindingFlags.Instance | BindingFlags.NonPublic
        );

        _currentPhaseField = typeof(BossController).GetField(
            CurrentPhaseFieldName,
            BindingFlags.Instance | BindingFlags.NonPublic
        );

        if (_intervalMethod == null)
        {
            Debug.LogWarning($"{nameof(BossPatternTester)}: {IntervalMethodName}를 찾지 못해 패턴 뒤 간격 행동은 건너뜁니다.", this);
        }

        CollectPatterns();
        _skillCopyPattern = _bossController.GetComponentInChildren<BossSkillCopyPattern>(true);
        BuildGuideText();
    }

    private void OnDisable()
    {
        StopTestPattern();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null) return;

        if (keyboard[AutoModeKey].wasPressedThisFrame)
        {
            ReturnToAutoMode();
            return;
        }

        if (keyboard[GroggyKey].wasPressedThisFrame)
        {
            RequestGroggy();
            return;
        }

        if (keyboard[PhaseTransitionKey].wasPressedThisFrame)
        {
            RequestPhaseTransition();
            return;
        }

        if (_isGroggyRequested)
        {
            TryTriggerRequestedGroggy();
        }

        if (_isPhaseTransitionRequested)
        {
            TryTriggerRequestedPhaseTransition();
        }

        for (int i = 0; i < PatternKeys.Length; i++)
        {
            if (!keyboard[PatternKeys[i]].wasPressedThisFrame) continue;

            RunPattern(ToPatternType(i));
            return;
        }
    }

    private static BossPatternType ToPatternType(int keyIndex)
    {
        return (BossPatternType)(keyIndex + 1);
    }

    private void CollectPatterns()
    {
        foreach (BossPatternBase pattern in _bossController.GetComponentsInChildren<BossPatternBase>(true))
        {
            if (TryGetPatternType(pattern, out BossPatternType patternType))
            {
                _patterns[patternType] = pattern;
            }
        }
    }

    private static bool TryGetPatternType(BossPatternBase pattern, out BossPatternType patternType)
    {
        patternType = BossPatternType.None;

        string className = pattern.GetType().Name;

        if (!className.StartsWith(PatternClassPrefix) || !className.EndsWith(PatternClassSuffix)) return false;

        int nameLength = className.Length - PatternClassPrefix.Length - PatternClassSuffix.Length;
        string typeName = className.Substring(PatternClassPrefix.Length, nameLength);

        return Enum.TryParse(typeName, out patternType) && patternType != BossPatternType.None;
    }

    private void RunPattern(BossPatternType patternType)
    {
        if (!_patterns.TryGetValue(patternType, out BossPatternBase pattern))
        {
            Debug.LogWarning($"{nameof(BossPatternTester)}: {patternType} 패턴 컴포넌트가 보스에 없습니다.", this);
            return;
        }

        StopTestPattern();

        // 패턴을 실행하면 예약해 둔 그로기·페이즈 전환은 취소한다
        _isGroggyRequested = false;
        _isPhaseTransitionRequested = false;
        _bossController.enabled = false;

        string phaseLabel = ApplySwordThrowPhase(patternType) + ApplySkillCopyTest(patternType);

        _patternCoroutine = StartCoroutine(RunPatternCoroutine(patternType, pattern, phaseLabel));
    }

    // 스킬 모방은 2페이즈(쌍검) 패턴이라 2페이즈로 보여 주고, 누를 때마다 한손검 스킬과 쌍검 스킬을 번갈아 모방하게 한다
    private string ApplySkillCopyTest(BossPatternType patternType)
    {
        if (patternType != BossPatternType.SkillCopy || _skillCopyPattern == null) return string.Empty;

        OverridePhase(BossPhase.Phase2);

        PlayerSkillSlot slot = _nextSkillCopySlot;
        _skillCopyPattern.ForceNextSkill(slot);
        _nextSkillCopySlot = (slot == PlayerSkillSlot.OneHand) ? PlayerSkillSlot.DualBlade : PlayerSkillSlot.OneHand;

        return (slot == PlayerSkillSlot.OneHand) ? " (한손검 스킬)" : " (쌍검 스킬)";
    }

    // 잠금·해제 검증용 : 스킬마다 잠겨 있으면 풀리기까지 남은 시간을 보여 준다
    private string GetSkillLockText()
    {
        if (_skillCopyPattern == null) return "스킬 잠금: 패턴 9 없음";

        return $"스킬 잠금: 한손검 {GetLockLabel(PlayerSkillSlot.OneHand)} / 쌍검 {GetLockLabel(PlayerSkillSlot.DualBlade)}";
    }

    private string GetLockLabel(PlayerSkillSlot slot)
    {
        if (!_skillCopyPattern.IsSkillLocked(slot)) return "풀림";

        return $"잠김 {_skillCopyPattern.GetLockRemainingTime(slot):F1}초";
    }

    // 검 던지기는 누를 때마다 1페이즈(오른손만)와 2페이즈(오른손 → 왼손)를 번갈아 실행한다
    private string ApplySwordThrowPhase(BossPatternType patternType)
    {
        if (patternType != BossPatternType.DodgeSwordThrow || _currentPhaseField == null) return string.Empty;

        BossPhase phase = _isNextSwordThrowPhase2 ? BossPhase.Phase2 : BossPhase.Phase1;
        _isNextSwordThrowPhase2 = !_isNextSwordThrowPhase2;

        OverridePhase(phase);

        return (phase == BossPhase.Phase2) ? " (2페이즈: 오른손 → 왼손)" : " (1페이즈: 오른손)";
    }

    // 테스트하는 동안만 페이즈를 바꾸고 그 페이즈에 맞게 왼손 검을 보이거나 숨긴다. 패턴이 끝나면 RestorePhase 가 되돌린다
    private void OverridePhase(BossPhase phase)
    {
        if (_currentPhaseField == null) return;

        if (!_hasPhaseOverride)
        {
            _originalPhase = _bossController.CurrentPhase;
            _hasPhaseOverride = true;
        }

        _currentPhaseField.SetValue(_bossController, phase);
        SetLeftHandSwordVisible(phase == BossPhase.Phase2);
    }

    // 테스트로 바꾼 페이즈를 원래대로 되돌린다
    private void RestorePhase()
    {
        if (!_hasPhaseOverride) return;

        _hasPhaseOverride = false;
        _currentPhaseField.SetValue(_bossController, _originalPhase);

        // 2페이즈로 미리 본 검 던지기가 왼손 검을 켜 두므로, 원래 페이즈에 맞게 되돌린다
        SetLeftHandSwordVisible(_originalPhase == BossPhase.Phase2);
    }

    private void SetLeftHandSwordVisible(bool isVisible)
    {
        if (_leftHandSword == null) return;

        _leftHandSword.SetActive(isVisible);
    }

    // P 키 요청. 1페이즈 체력을 모두 깎아 실제 전환 연출(가짜 사망 → 일어나기 → 각성)을 일으킨다.
    // 스폰 대기·그로기처럼 전투 상태가 아니면 예약해 두고, 전투 상태가 되는 순간 실행한다
    private void RequestPhaseTransition()
    {
        if (_bossHealth == null) return;

        if (_bossController.CurrentPhase == BossPhase.Phase2 || _bossHealth.IsPhase1Defeated)
        {
            SetStatus("이미 2페이즈이거나 전환 중입니다");
            return;
        }

        // 전환은 컨트롤러가 켜져 있어야 진행되므로 자동 전투로 되돌린다
        ReturnToAutoMode();

        _isPhaseTransitionRequested = true;
        TryTriggerRequestedPhaseTransition();
    }

    private void TryTriggerRequestedPhaseTransition()
    {
        if (!IsBossInCombat())
        {
            SetStatus("페이즈 전환 예약됨 (전투 상태가 되면 실행)");
            return;
        }

        _isPhaseTransitionRequested = false;

        Transform bossTransform = _bossController.transform;
        _bossHealth.TakeDamage(new DamageInfo(
            _bossHealth.CurrentHealth,
            bossTransform.position + Vector3.up,
            -bossTransform.forward,
            false
        ));

        SetStatus("페이즈 전환 중 → 끝나면 2페이즈 자동 전투");
    }

    private IEnumerator RunPatternCoroutine(BossPatternType patternType, BossPatternBase pattern, string phaseLabel)
    {
        _runningPattern = pattern;
        SetStatus($"{patternType}{phaseLabel} 실행 중");

        yield return pattern.Execute();

        _runningPattern = null;
        RestorePhase();

        if (_runIntervalAfterPattern && _intervalMethod != null)
        {
            SetStatus($"{patternType} 끝, 간격 행동 중");
            yield return (IEnumerator)_intervalMethod.Invoke(_bossController, null);
        }

        _patternCoroutine = null;
        SetStatus($"{patternType} 끝 (F10: 자동 전투)");
    }

    private void StopTestPattern()
    {
        if (_patternCoroutine != null)
        {
            StopCoroutine(_patternCoroutine);
            _patternCoroutine = null;

            _bossMove.Stop();
        }

        if (_runningPattern != null)
        {
            _runningPattern.Cancel();
            _runningPattern = null;
        }

        RestorePhase();
    }

    // G 키 요청. 스폰 대기·그로기 회복·저항 시간처럼 지금 그로기에 들어갈 수 없으면 예약해 두고, 가능해지는 순간 실행한다
    private void RequestGroggy()
    {
        if (_parryStack == null)
        {
            Debug.LogWarning($"{nameof(BossPatternTester)}: 보스에 {nameof(ParryStack)}가 없습니다.", this);
            return;
        }

        // 그로기는 컨트롤러가 켜져 있고 전투 상태일 때만 들어가므로 자동 전투로 되돌린다
        ReturnToAutoMode();

        _isGroggyRequested = true;
        TryTriggerRequestedGroggy();
    }

    private void TryTriggerRequestedGroggy()
    {
        if (!CanTriggerGroggy())
        {
            SetStatus("그로기 예약됨 (스폰 대기·그로기 회복·저항 시간이 끝나면 실행)");
            return;
        }

        _isGroggyRequested = false;

        for (int i = 0; i < _parryStack.Threshold; i++)
        {
            if (_parryStack.Add() != ParryResult.Staggered) break;
        }

        SetStatus("그로기 → 끝나면 자동 전투");
    }

    private bool CanTriggerGroggy()
    {
        if (_parryStack.IsGroggy || _parryStack.IsResisting) return false;

        return IsBossInCombat();
    }

    private bool IsBossInCombat()
    {
        if (_stateMachineField == null) return true;

        var stateMachine = _stateMachineField.GetValue(_bossController) as BossStateMachine;

        return stateMachine == null || stateMachine.CurrentState == BossState.Combat;
    }

    private void ReturnToAutoMode()
    {
        StopTestPattern();

        _bossController.enabled = true;
        SetStatus("자동 전투");
    }

    private void SetStatus(string statusText)
    {
        _statusText = statusText;
    }

    private void BuildGuideText()
    {
        var builder = new StringBuilder();
        _guideLineCount = 0;

        for (int i = 0; i < PatternKeys.Length; i++)
        {
            BossPatternType patternType = ToPatternType(i);

            if (!Enum.IsDefined(typeof(BossPatternType), patternType)) break;

            string state = _patterns.ContainsKey(patternType) ? string.Empty : " (없음)";
            builder.AppendLine($"F{i + 1}: {patternType}{state}{GetPatternNote(patternType)}");
            _guideLineCount++;
        }

        builder.AppendLine("F10: 자동 전투");
        builder.AppendLine("G: 그로기");
        builder.Append("P: 페이즈 전환 (1페이즈 체력을 없애 2페이즈로)");
        _guideLineCount += 3;

        _guideText = builder.ToString();
    }

    private static string GetPatternNote(BossPatternType patternType)
    {
        if (patternType == BossPatternType.DodgeSwordThrow) return " (누를 때마다 1·2페이즈 번갈아)";
        if (patternType == BossPatternType.SkillCopy) return " (누를 때마다 한손검·쌍검 스킬 번갈아)";

        return string.Empty;
    }

    private void OnGUI()
    {
        if (!_showGuide || _guideText == null) return;

        // 안내 문구 아래에 스킬 잠금 상태 한 줄을 더 보여 준다
        float height = GuiLineHeight * (_guideLineCount + 3);

        GUI.Box(new Rect(GuiMargin, GuiMargin, GuiWidth, height), $"보스 패턴 테스트 - {_statusText}");
        GUI.Label(
            new Rect(GuiMargin * 2f, GuiMargin + GuiLineHeight, GuiWidth - GuiMargin * 2f, height - GuiLineHeight),
            _guideText + "\n" + GetSkillLockText()
        );
    }
}