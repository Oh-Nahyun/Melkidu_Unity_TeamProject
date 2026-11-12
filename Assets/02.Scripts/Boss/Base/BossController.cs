using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BossController : MonoBehaviour
{
    [Header("스폰 후 대기 시간")]
    [SerializeField] private float _afterSpawnWaitTime = 5f;

    [Header("1페이즈 패턴 목록")]
    [SerializeField] private BossPatternDataSO[] _phase1Patterns;

    [Header("2페이즈 패턴 목록")]
    [SerializeField] private BossPatternDataSO[] _phase2Patterns;

    /// <summary>
    /// 보스 상태 머신 클래스
    /// </summary>
    private BossStateMachine _stateMachine;

    /// <summary>
    /// 보스 패턴 선택 클래스
    /// </summary>
    private BossPatternSelector _patternSelector;

    /// <summary>
    /// 보스 이동 클래스
    /// </summary>
    private BossMove _bossMove;

    /// <summary>
    /// 보스 현재 페이즈
    /// </summary>
    private BossPhase _currentPhase = BossPhase.Phase1;

    /// <summary>
    /// 보스 스폰 시 실행되는 코루틴
    /// </summary>
    private Coroutine _spawnCoroutine;

    /// <summary>
    /// 실행 중인 패턴 코루틴
    /// </summary>
    private Coroutine _patternCoroutine;

    /// <summary>
    /// 패턴 설정 SO와 그 패턴을 실제로 실행하는 컴포넌트의 짝
    /// </summary>
    private readonly Dictionary<BossPatternDataSO, BossPatternBase> _patterns =
        new Dictionary<BossPatternDataSO, BossPatternBase>();

    /// <summary>
    /// 실행 중인 패턴
    /// </summary>
    private BossPatternBase _currentPattern;

    private void Awake()
    {
        _bossMove = GetComponent<BossMove>();
        _stateMachine = new BossStateMachine(BossState.Spawn);
        _patternSelector = new BossPatternSelector(_phase1Patterns, _phase2Patterns);

        CollectPatterns();
    }

    /// <summary>
    /// 보스에 붙은 패턴 컴포넌트를 모아 설정 SO를 키로 등록한다
    /// </summary>
    private void CollectPatterns()
    {
        foreach (BossPatternBase pattern in GetComponentsInChildren<BossPatternBase>(true))
        {
            if (pattern.PatternData == null)
            {
                Debug.LogWarning($"{pattern.name}의 패턴 설정 데이터가 비어 있습니다.", pattern);
                continue;
            }

            _patterns[pattern.PatternData] = pattern;
        }
    }

    private void OnEnable()
    {
        _stateMachine.StateChanged += HandleStateChanged;

        if (_stateMachine.CurrentState == BossState.Spawn)
        {
            Spawn();
        }
    }

    private void OnDisable()
    {
        _stateMachine.StateChanged -= HandleStateChanged;

        StopSpawn();
        StopPattern();
    }

    private void Update()
    {
        UpdateState();
    }

    private void UpdateState()
    {
        switch (_stateMachine.CurrentState)
        {
            case BossState.Spawn:
            {
                break;
            }
            case BossState.Combat:
            {
                Combat();
                break;
            }
            case BossState.Groggy:
            {
                break;
            }
            case BossState.PhaseTransition:
            {
                break;
            }
            case BossState.Dead:
            {
                break;
            }
        }
    }

    private void HandleStateChanged(BossState previous, BossState next)
    {
        if (previous == BossState.Spawn)
        {
            StopSpawn();
        }

        if (previous == BossState.Combat)
        {
            StopPattern();
        }

        if (next == BossState.PhaseTransition)
        {
            _currentPhase = BossPhase.Phase2;
            _patternSelector.ResetPatternData();
        }
    }

    private void Spawn()
    {
        // TODO : 등장 연출

        StopSpawn();
        _spawnCoroutine = StartCoroutine(WaitSecondsCoroutine());
    }

    private IEnumerator WaitSecondsCoroutine()
    {
        yield return new WaitForSeconds(_afterSpawnWaitTime);

        _spawnCoroutine = null;
        _stateMachine.ChangeState(BossState.Combat);
    }

    private void StopSpawn()
    {
        if (_spawnCoroutine == null) return;

        StopCoroutine(_spawnCoroutine);
        _spawnCoroutine = null;
    }

    private void Combat()
    {
        if (_patternCoroutine != null) return;

        BossPatternDataSO pattern = _patternSelector.SelectPattern(_currentPhase, _bossMove.DistanceToPlayer);

        if (pattern == null)
        {
            return;
        }

        _patternCoroutine = StartCoroutine(ExecutePatternCoroutine(pattern));
    }

    private IEnumerator ExecutePatternCoroutine(BossPatternDataSO patternData)
    {
        _patternSelector.SetPatternUsed(patternData);

        if (_patterns.TryGetValue(patternData, out BossPatternBase pattern))
        {
            _currentPattern = pattern;
            yield return pattern.Execute();
            _currentPattern = null;
        }

        _patternCoroutine = null;
    }

    private void StopPattern()
    {
        if (_patternCoroutine != null)
        {
            StopCoroutine(_patternCoroutine);
            _patternCoroutine = null;
        }

        if (_currentPattern != null)
        {
            _currentPattern.Cancel();
            _currentPattern = null;
        }
    }

    private void Move()
    {
        _bossMove.Walk();
        //_bossMove.Dash();
        //_bossMove.Dodge();
    }
}