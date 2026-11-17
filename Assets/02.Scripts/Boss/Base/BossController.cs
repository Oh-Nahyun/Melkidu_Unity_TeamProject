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

    [Header("플레이어가 이 거리보다 멀면 다가가는 패턴을 반드시 사용")]
    [SerializeField, Min(0f)] private float _approachTriggerDistance = 6f;

    [Header("멀어졌을 때 사용하는 다가가는 패턴 목록")]
    [SerializeField] private BossPatternDataSO[] _approachPatterns;

    [Header("패턴 사이 걷는 최소 시간")]
    [SerializeField, Min(0f)] private float _minIntervalTime = 1f;

    [Header("패턴 사이 걷는 최대 시간")]
    [SerializeField, Min(0f)] private float _maxIntervalTime = 2.5f;

    [Header("패턴이 끝난 뒤 회피하는 플레이어와의 거리")]
    [SerializeField, Min(0f)] private float _dodgeTriggerDistance = 2f;

    [Header("회피 거리 안에 있을 때 회피할 확률")]
    [SerializeField, Range(0f, 1f)] private float _dodgeChance = 0.7f;

    [Header("몸통 피격 판정 콜라이더")]
    [SerializeField] private Collider _bodyCollider;

    [Header("피격 효과음")]
    [SerializeField] private SoundCue _hitSound;

    [Header("사망 효과음")]
    [SerializeField] private SoundCue _deathSound;

    [Header("Grogging2 상태의 애니메이션 클립")]
    [SerializeField] private AnimationClip _grogging2Clip;

    [Header("그로기 회복 애니메이션을 기다리는 최대 시간")]
    [SerializeField, Min(0f)] private float _maxGroggyRecoveryWaitTime = 5f;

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
    /// 패링 누적 및 그로기 관리 컴포넌트
    /// </summary>
    private ParryStack _parryStack;

    /// <summary>
    /// 보스 패링 처리 클래스
    /// </summary>
    private BossParryable _bossParryable;

    /// <summary>
    /// 1페이즈에서 실행 조건을 만족할 때만 쓰는 패턴 목록
    /// </summary>
    private BossPatternDataSO[] _phase1ConditionalPatterns;

    /// <summary>
    /// 2페이즈에서 실행 조건을 만족할 때만 쓰는 패턴 목록
    /// </summary>
    private BossPatternDataSO[] _phase2ConditionalPatterns;

    /// <summary>
    /// 보스 현재 페이즈
    /// </summary>
    private BossPhase _currentPhase = BossPhase.Phase1;

    public BossPhase CurrentPhase => _currentPhase;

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
    /// 그로기 진입 후 Grogging1 반복을 끝낼 시점까지 기다리는 코루틴
    /// </summary>
    private Coroutine _groggyLoopCoroutine;

    /// <summary>
    /// 그로기가 끝난 뒤 회복 애니메이션을 기다리는 코루틴
    /// </summary>
    private Coroutine _groggyRecoveryCoroutine;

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
    /// 걷는 방향을 시계/반시계 중 고를 확률
    /// </summary>
    private const float ClockwiseChance = 0.5f;

    /// <summary>
    /// 보스 애니메이터 파라미터
    /// </summary>
    private static readonly int DieHash = Animator.StringToHash("Die");

    private static readonly int UseGroggyHash = Animator.StringToHash("UseGroggy");
    private static readonly int IsGroggyStateHash = Animator.StringToHash("IsGroggyState");
    private static readonly int GroggyStartStateHash = Animator.StringToHash("GroggyStart");
    private static readonly int Grogging1StateHash = Animator.StringToHash("Grogging1");
    private static readonly int Grogging2StateHash = Animator.StringToHash("Grogging2");
    private static readonly int GroggyEndStateHash = Animator.StringToHash("GroggyEnd");

    private void Awake()
    {
        _bossMove = GetComponent<BossMove>();
        _bossHealth = GetComponent<BossHealth>();
        _parryStack = GetComponent<ParryStack>();
        _bossParryable = GetComponent<BossParryable>();
        _animator = GetComponent<Animator>();
        _stateMachine = new BossStateMachine(BossState.Spawn);

        CollectPatterns();

        _phase1ConditionalPatterns = FilterPatterns(_phase1Patterns, true);
        _phase2ConditionalPatterns = FilterPatterns(_phase2Patterns, true);
        _patternSelector = new BossPatternSelector(
            FilterPatterns(_phase1Patterns, false),
            FilterPatterns(_phase2Patterns, false)
        );
    }

    private BossPatternDataSO[] FilterPatterns(BossPatternDataSO[] patterns, bool isConditional)
    {
        var result = new List<BossPatternDataSO>();

        if (patterns == null) return result.ToArray();

        foreach (BossPatternDataSO patternData in patterns)
        {
            if (patternData == null) continue;

            bool hasPattern = _patterns.TryGetValue(patternData, out BossPatternBase pattern);
            bool isPatternConditional = hasPattern && pattern.IsConditional;

            if (isPatternConditional == isConditional)
            {
                result.Add(patternData);
            }
        }

        return result.ToArray();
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

        if (_parryStack != null)
        {
            _parryStack.GroggyChanged += HandleGroggyChanged;
        }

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

        if (_parryStack != null)
        {
            _parryStack.GroggyChanged -= HandleGroggyChanged;
        }

        StopSpawn();
        StopPhaseTransition();
        StopPattern();
        StopGroggyLoop();
        StopGroggyRecovery();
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

        if (previous == BossState.Groggy)
        {
            ExitGroggy();
        }

        _bossHealth.SetInvulnerable(next == BossState.Spawn || next == BossState.PhaseTransition);

        if (next == BossState.Combat)
        {
            ResetConditionalPatterns();
        }

        if (next == BossState.Groggy)
        {
            EnterGroggy();
        }

        if (next == BossState.PhaseTransition)
        {
            _currentPhase = BossPhase.Phase2;
            _patternSelector.ResetPatternData();
            StartPhaseTransition();

            if (_parryStack != null)
            {
                _parryStack.ResetStack();
            }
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

    private void HandleGroggyChanged(bool isGroggy)
    {
        if (isGroggy)
        {
            _stateMachine.ChangeState(BossState.Groggy);
            return;
        }

        if (_stateMachine.CurrentState != BossState.Groggy) return;

        StartGroggyRecovery();
    }

    private void EnterGroggy()
    {
        _bossMove.Stop();
        CloseParryWindow();

        _animator.SetBool(IsGroggyStateHash, true);
        _animator.SetTrigger(UseGroggyHash);

        StopGroggyLoop();
        _groggyLoopCoroutine = StartCoroutine(GroggyLoopCoroutine());
    }

    private void ExitGroggy()
    {
        StopGroggyLoop();
        StopGroggyRecovery();

        _animator.ResetTrigger(UseGroggyHash);
        _animator.SetBool(IsGroggyStateHash, false);
    }

    private IEnumerator GroggyLoopCoroutine()
    {
        yield return new WaitForSeconds(GetGroggyLoopTime());

        _groggyLoopCoroutine = null;
        _animator.SetBool(IsGroggyStateHash, false);
    }

    private float GetGroggyLoopTime()
    {
        float groggyDuration = (_parryStack != null) ? _parryStack.GroggyDuration : 0f;
        float grogging2Length = (_grogging2Clip != null) ? _grogging2Clip.length : 0f;

        return Mathf.Max(0f, groggyDuration - grogging2Length);
    }

    private void StopGroggyLoop()
    {
        if (_groggyLoopCoroutine == null) return;

        StopCoroutine(_groggyLoopCoroutine);
        _groggyLoopCoroutine = null;
    }

    private void StartGroggyRecovery()
    {
        StopGroggyLoop();
        _animator.SetBool(IsGroggyStateHash, false);

        StopGroggyRecovery();
        _groggyRecoveryCoroutine = StartCoroutine(GroggyRecoveryCoroutine());
    }

    private IEnumerator GroggyRecoveryCoroutine()
    {
        float timeoutTime = Time.time + _maxGroggyRecoveryWaitTime;

        while (IsPlayingGroggyAnimation() && Time.time < timeoutTime)
        {
            yield return null;
        }

        _groggyRecoveryCoroutine = null;
        _stateMachine.ChangeState(BossState.Combat);
    }

    private bool IsPlayingGroggyAnimation()
    {
        if (_animator.IsInTransition(0))
        {
            return IsGroggyAnimationState(_animator.GetNextAnimatorStateInfo(0).shortNameHash);
        }

        return IsGroggyAnimationState(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
    }

    private static bool IsGroggyAnimationState(int stateHash)
    {
        return stateHash == GroggyStartStateHash
               || stateHash == Grogging1StateHash
               || stateHash == Grogging2StateHash
               || stateHash == GroggyEndStateHash;
    }

    private void StopGroggyRecovery()
    {
        if (_groggyRecoveryCoroutine == null) return;

        StopCoroutine(_groggyRecoveryCoroutine);
        _groggyRecoveryCoroutine = null;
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

        BossPatternDataSO pattern = SelectConditionalPattern();

        if (pattern == null && _bossMove.DistanceToPlayer > _approachTriggerDistance)
        {
            pattern = _patternSelector.SelectApproachPattern(_approachPatterns);
        }

        if (pattern == null)
        {
            pattern = _patternSelector.SelectPattern(_currentPhase, _bossMove.DistanceToPlayer);
        }

        if (pattern == null)
        {
            Move();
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

        yield return PatternIntervalCoroutine();

        _patternCoroutine = null;
    }

    private IEnumerator PatternIntervalCoroutine()
    {
        if (ShouldDodge())
        {
            while (!_bossMove.Dodge())
            {
                yield return null;
            }
        }

        _bossMove.SetWalkDirection(Random.value < ClockwiseChance);

        float endTime = Time.time + Random.Range(_minIntervalTime, _maxIntervalTime);

        while (Time.time < endTime)
        {
            if (SelectConditionalPattern() != null) break;

            Move();
            yield return null;
        }

        _bossMove.Stop();
    }

    private BossPatternDataSO SelectConditionalPattern()
    {
        BossPatternDataSO[] patterns = (_currentPhase == BossPhase.Phase1)
            ? _phase1ConditionalPatterns
            : _phase2ConditionalPatterns;

        foreach (BossPatternDataSO patternData in patterns)
        {
            if (!_patternSelector.IsReady(patternData)) continue;
            if (!_patterns.TryGetValue(patternData, out BossPatternBase pattern)) continue;

            if (pattern.IsTriggerConditionMet()) return patternData;
        }

        return null;
    }

    private void ResetConditionalPatterns()
    {
        foreach (BossPatternBase pattern in _patterns.Values)
        {
            pattern.ResetTriggerCondition();
        }
    }

    private bool ShouldDodge()
    {
        if (_bossMove.DistanceToPlayer > _dodgeTriggerDistance) return false;

        return Random.value < _dodgeChance;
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

        CloseParryWindow();
        _bossMove.Stop();
    }

    private void CloseParryWindow()
    {
        if (_bossParryable == null) return;

        _bossParryable.CloseParryWindow();
    }

    private void Move()
    {
        _bossMove.Walk();
        //_bossMove.Dodge();
    }
}