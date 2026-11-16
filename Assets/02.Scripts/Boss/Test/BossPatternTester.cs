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

    private const float GuiMargin = 10f;
    private const float GuiWidth = 360f;
    private const float GuiLineHeight = 20f;

    private const string PatternClassPrefix = "Boss";
    private const string PatternClassSuffix = "Pattern";

    private static readonly Key[] PatternKeys =
    {
        Key.Digit1,
        Key.Digit2,
        Key.Digit3,
        Key.Digit4,
        Key.Digit5,
        Key.Digit6,
        Key.Digit7,
        Key.Digit8,
        Key.Digit9
    };

    private const Key AutoModeKey = Key.Digit0;
    private const Key GroggyKey = Key.G;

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

        if (_isGroggyRequested)
        {
            TryTriggerRequestedGroggy();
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

        // 패턴을 실행하면 예약해 둔 그로기는 취소한다
        _isGroggyRequested = false;
        _bossController.enabled = false;

        string phaseLabel = ApplySwordThrowPhase(patternType);

        _patternCoroutine = StartCoroutine(RunPatternCoroutine(patternType, pattern, phaseLabel));
    }

    // 검 던지기는 누를 때마다 1페이즈(오른손만)와 2페이즈(오른손 → 왼손)를 번갈아 실행한다
    private string ApplySwordThrowPhase(BossPatternType patternType)
    {
        if (patternType != BossPatternType.DodgeSwordThrow || _currentPhaseField == null) return string.Empty;

        BossPhase phase = _isNextSwordThrowPhase2 ? BossPhase.Phase2 : BossPhase.Phase1;
        _isNextSwordThrowPhase2 = !_isNextSwordThrowPhase2;

        if (!_hasPhaseOverride)
        {
            _originalPhase = _bossController.CurrentPhase;
            _hasPhaseOverride = true;
        }

        _currentPhaseField.SetValue(_bossController, phase);

        return (phase == BossPhase.Phase2) ? " (2페이즈: 오른손 → 왼손)" : " (1페이즈: 오른손)";
    }

    // 테스트로 바꾼 페이즈를 원래대로 되돌린다
    private void RestorePhase()
    {
        if (!_hasPhaseOverride) return;

        _hasPhaseOverride = false;
        _currentPhaseField.SetValue(_bossController, _originalPhase);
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
        SetStatus($"{patternType} 끝 (0: 자동 전투)");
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
            string note = (patternType == BossPatternType.DodgeSwordThrow) ? " (누를 때마다 1·2페이즈 번갈아)" : string.Empty;
            builder.AppendLine($"{i + 1}: {patternType}{state}{note}");
            _guideLineCount++;
        }

        builder.AppendLine("0: 자동 전투");
        builder.Append("G: 그로기");
        _guideLineCount += 2;

        _guideText = builder.ToString();
    }

    private void OnGUI()
    {
        if (!_showGuide || _guideText == null) return;

        float height = GuiLineHeight * (_guideLineCount + 2);

        GUI.Box(new Rect(GuiMargin, GuiMargin, GuiWidth, height), $"보스 패턴 테스트 - {_statusText}");
        GUI.Label(
            new Rect(GuiMargin * 2f, GuiMargin + GuiLineHeight, GuiWidth - GuiMargin * 2f, height - GuiLineHeight),
            _guideText
        );
    }
}