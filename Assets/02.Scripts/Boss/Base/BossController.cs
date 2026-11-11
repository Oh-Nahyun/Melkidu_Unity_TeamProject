using System.Collections;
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

    private void Awake()
    {
        _bossMove = GetComponent<BossMove>();
        _stateMachine = new BossStateMachine(BossState.Spawn);
        _patternSelector = new BossPatternSelector(_phase1Patterns, _phase2Patterns);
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
        // 패턴 실행 중에는 이동도 패턴이 맡는다
        if (_patternCoroutine != null) return;

        BossPatternDataSO pattern = _patternSelector.SelectPattern(_currentPhase, _bossMove.DistanceToPlayer);

        if (pattern == null)
        {
            Move(); // TODO : 테스트용이므로 추후 삭제
            return;
        }

        _patternCoroutine = StartCoroutine(ExecutePatternCoroutine(pattern));
    }

    /// <summary>
    /// 고른 패턴을 실행한다. 끝나면 핸들을 비워 다음 패턴을 고를 수 있게 한다
    /// </summary>
    private IEnumerator ExecutePatternCoroutine(BossPatternDataSO pattern)
    {
        // 쿨타임은 패턴을 시작할 때부터 센다
        _patternSelector.SetPatternUsed(pattern);

        // TODO : 패턴별 동작 실행 (돌진·공격·회피 등)
        yield return null;

        _patternCoroutine = null;
    }

    private void StopPattern()
    {
        if (_patternCoroutine == null) return;

        StopCoroutine(_patternCoroutine);
        _patternCoroutine = null;
    }

    private void Move()
    {
        _bossMove.Walk();
        //_bossMove.Dash();
        //_bossMove.Dodge();
    }
}