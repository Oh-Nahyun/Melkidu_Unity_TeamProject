using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BossHealth))]
public class BossController : MonoBehaviour
{
    [Header("스폰 후 대기 시간")]
    [SerializeField] private float _afterSpawnWaitTime = 5f;

    [Header("페이즈 전환 연출 시간")]
    [SerializeField] private float _phaseTransitionDuration = 3f;

    [Header("1페이즈 패턴 목록")]
    [SerializeField] private BossPatternDataSO[] _phase1Patterns;

    [Header("2페이즈 패턴 목록")]
    [SerializeField] private BossPatternDataSO[] _phase2Patterns;

    [Header("몸통 피격 판정 콜라이더")]
    [SerializeField] private Collider _bodyCollider;

    [Header("피격 효과음")]
    [SerializeField] private SoundCue _hitSound;

    [Header("사망 효과음")]
    [SerializeField] private SoundCue _deathSound;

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
    /// 보스 체력 클래스
    /// </summary>
    private BossHealth _bossHealth;

    /// <summary>
    /// 보스 현재 페이즈
    /// </summary>
    private BossPhase _currentPhase = BossPhase.Phase1;

    /// <summary>
    /// 보스 스폰 시 실행되는 코루틴
    /// </summary>
    private Coroutine _spawnCoroutine;

    /// <summary>
    /// 페이즈 전환 연출 중 실행되는 코루틴
    /// </summary>
    private Coroutine _phaseTransitionCoroutine;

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

    /// <summary>
    /// 보스 애니메이터
    /// </summary>
    private Animator _animator;

    /// <summary>
    /// 보스 애니메이터 파라미터
    /// </summary>
    private static readonly int DieHash = Animator.StringToHash("Die");

    private void Awake()
    {
        _bossMove = GetComponent<BossMove>();
        _bossHealth = GetComponent<BossHealth>();
        _animator = GetComponent<Animator>();
        _stateMachine = new BossStateMachine(BossState.Spawn);
        _patternSelector = new BossPatternSelector(_phase1Patterns, _phase2Patterns);

        CollectPatterns();
    }

    private void CollectPatterns()
    {
        foreach (BossPatternBase pattern in GetComponentsInChildren<BossPatternBase>(true))
        {
            if (pattern.PatternData == null) continue;

            _patterns[pattern.PatternData] = pattern;
        }
    }

    private void OnEnable()
    {
        _stateMachine.StateChanged += HandleStateChanged;
        _bossHealth.PhaseThresholdReached += HandlePhaseThresholdReached;
        _bossHealth.Died += HandleDied;
        _bossHealth.Damaged += HandleDamaged;

        if (_stateMachine.CurrentState == BossState.Spawn)
        {
            Spawn();
        }
    }

    private void OnDisable()
    {
        _stateMachine.StateChanged -= HandleStateChanged;
        _bossHealth.PhaseThresholdReached -= HandlePhaseThresholdReached;
        _bossHealth.Died -= HandleDied;
        _bossHealth.Damaged -= HandleDamaged;

        StopSpawn();
        StopPhaseTransition();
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

        if (previous == BossState.PhaseTransition)
        {
            StopPhaseTransition();
        }

        _bossHealth.SetInvulnerable(next == BossState.Spawn || next == BossState.PhaseTransition);

        if (next == BossState.PhaseTransition)
        {
            _currentPhase = BossPhase.Phase2;
            _patternSelector.ResetPatternData();
            StartPhaseTransition();
        }

        if (next == BossState.Dead)
        {
            PlayDeath();
        }
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        PlaySound(_hitSound, damageInfo.HitPoint);
    }


    private void PlayDeath()
    {
        _bossMove.Stop();
        _animator.SetTrigger(DieHash);

        if (_bodyCollider != null)
        {
            _bodyCollider.enabled = false;
        }

        gameObject.layer = Layers.Corpse;

        PlaySound(_deathSound, transform.position);
    }

    private void PlaySound(SoundCue cue, Vector3 position)
    {
        if (cue == null || SoundManager.Instance == null) return;

        SoundManager.Instance.Play(cue, position);
    }

    private void HandlePhaseThresholdReached()
    {
        if (_currentPhase != BossPhase.Phase1) return;

        _stateMachine.ChangeState(BossState.PhaseTransition);
    }

    private void HandleDied()
    {
        _stateMachine.ChangeState(BossState.Dead);
    }

    private void Spawn()
    {
        // TODO : 등장 연출

        _bossHealth.SetInvulnerable(true);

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

    private void StartPhaseTransition()
    {
        // TODO : 무기 교체 등 페이즈 전환 연출

        _bossMove.Stop();

        StopPhaseTransition();
        _phaseTransitionCoroutine = StartCoroutine(PhaseTransitionCoroutine());
    }

    private IEnumerator PhaseTransitionCoroutine()
    {
        yield return new WaitForSeconds(_phaseTransitionDuration);

        _phaseTransitionCoroutine = null;
        _stateMachine.ChangeState(BossState.Combat);
    }

    private void StopPhaseTransition()
    {
        if (_phaseTransitionCoroutine == null) return;

        StopCoroutine(_phaseTransitionCoroutine);
        _phaseTransitionCoroutine = null;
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