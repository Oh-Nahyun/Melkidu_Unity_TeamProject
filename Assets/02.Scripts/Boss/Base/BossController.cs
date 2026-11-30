using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BossHealth))]
public class BossController : MonoBehaviour
{
    [Header("스폰 후 대기 시간")]
    [SerializeField] private float _afterSpawnWaitTime = 5f;

    [Header("페이즈 전환: 일어나기·각성 동작 하나를 기다리는 최대 시간 (초)")]
    [SerializeField] private float _phaseTransitionDuration = 3f;

    [Header("페이즈 전환: 1페이즈 체력이 0 이 된 뒤 죽은 척 쓰러져 있는 시간 (초)")]
    [SerializeField, Min(0f)] private float _fakeDeathDuration = 4f;

    [Header("페이즈 전환: 각성 동작 중 왼손에 검이 나타나는 시점 (Phase2PowerUp 정규화 시간)")]
    [SerializeField, Range(0f, 1f)] private float _dualSwordAppearTiming = 0.4f;

    [Header("2페이즈에서 왼손에 드는 검 (1페이즈에는 꺼 둔다)")]
    [SerializeField] private GameObject _leftHandSword;

    [Header("왼손 검이 나타날 때 재생할 VFX (비워두면 없음. 끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _dualSwordAppearEffectPrefab;

    [Header("얼굴 VFX (1페이즈에는 꺼 두고, 2페이즈 각성으로 왼손 검이 나타날 때 켠다)")]
    [SerializeField] private GameObject _faceEffect;

    [Header("페이즈 전환 연출 (비워두면 연출 없이 쓰러짐 → 일어나기 → 각성으로 바로 전환한다)")]
    [SerializeField] private BossPhaseCinematic _phaseCinematic;

    [Header("각성할 때 보스 주위에 터뜨릴 VFX (비워두면 없음. 끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _powerUpEffectPrefab;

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

    [Header("Grogging2 상태의 애니메이션 클립")]
    [SerializeField] private AnimationClip _grogging2Clip;

    [Header("그로기 회복 애니메이션을 기다리는 최대 시간")]
    [SerializeField, Min(0f)] private float _maxGroggyRecoveryWaitTime = 5f;

    [Header("피격 움찔: 일반 공격에 맞아 움찔하는 동안 멈춰 있는 시간 (초). 플레이어 히트스톱보다 길어 공격 기회가 된다")]
    [SerializeField, Min(0f)] private float _hitFlinchDuration = 0.7f;

    [Header("피격 움찔: 스킬 · 강공격(밀어내는 공격)에 맞아 크게 움찔하는 동안 멈춰 있는 시간 (초)")]
    [SerializeField, Min(0f)] private float _largeHitFlinchDuration = 0.9f;

    [Header("피격 움찔: 움찔이 끝난 뒤 다시 움찔하지 않는 시간 (초). 계속 맞아도 보스가 다음 행동을 할 수 있게 한다")]
    [SerializeField, Min(0f)] private float _hitFlinchCooldown = 2f;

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

    // 피격 움찔이 끝나는 시각과, 다시 움찔할 수 있는 시각
    private float _flinchEndTime;
    private float _nextFlinchTime;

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
    /// 등장·페이즈 전환 효과음을 내는 보스 공통 효과음 (없으면 null). 피격·사망음은 BossSound 가 스스로 낸다
    /// </summary>
    private BossSound _bossSound;

    // 가짜 사망 때 몸을 바닥에 내려놓는 컴포넌트 (없으면 null). 일어날 때 루트를 되돌린다
    private BossCorpseGrounding _corpseGrounding;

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
    /// 1페이즈 전투를 시작한 순간 (등장 연출이 끝난 순간)의 보스 · 플레이어 자리. 페이즈 전환 · 사망 연출을 이 자리에서 찍는다
    /// </summary>
    private bool _hasBattleStart;

    private BossBattleStart _battleStart;

    /// <summary>
    /// 페이즈 전환 연출(가짜 사망 → 일어나기 → 양손 검 각성)이 모두 끝나고 2페이즈 전투에 들어갈 때 발생할 액션.
    /// 2페이즈 체력·패링 누적이 새로 채워진 뒤에 발생하므로, 보스 UI 를 다시 띄울 때 쓴다
    /// </summary>
    public event System.Action Phase2CombatStarted;

    /// <summary>
    /// 보스 스폰 시 실행되는 코루틴
    /// </summary>
    private Coroutine _spawnCoroutine;

    /// <summary>
    /// Start 를 거쳤는지. 생성된 순간의 OnEnable 에서는 BossHealth 가 아직 체력을 채우기 전이라 1페이즈 패배로 잘못 보인다
    /// </summary>
    private bool _hasStarted;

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
    private static readonly int Phase2GetUpStateHash = Animator.StringToHash("Phase2GetUp");
    private static readonly int Phase2PowerUpStateHash = Animator.StringToHash("Phase2PowerUp");

    /// <summary>
    /// 피격 움찔 상태 (공격한 쪽 방향 : 앞, 뒤, 왼쪽, 오른쪽 순). 일반 공격은 Hit, 스킬 · 강공격은 HitLarge
    /// </summary>
    private static readonly int[] HitStateHashes =
    {
        Animator.StringToHash("HitF"), Animator.StringToHash("HitB"),
        Animator.StringToHash("HitL"), Animator.StringToHash("HitR")
    };

    private static readonly int[] LargeHitStateHashes =
    {
        Animator.StringToHash("HitLargeF"), Animator.StringToHash("HitLargeB"),
        Animator.StringToHash("HitLargeL"), Animator.StringToHash("HitLargeR")
    };

    /// <summary>
    /// 피격 움찔 동작으로 섞어 넘어가는 시간 (초)
    /// </summary>
    private const float HitFlinchCrossFade = 0.05f;

    /// <summary>
    /// 일어나기 동작 첫 자세의 엉덩이 위치 (보스 기준, 엎드려 머리가 앞쪽 +Z). 쓰러진 몸에 이어 붙일 때 쓴다
    /// </summary>
    private static readonly Vector3 GetUpStartHipsLocal = new Vector3(0.01f, 0f, -0.06f);

    /// <summary>
    /// 페이즈 전환 동작이 끝났다고 보는 정규화 시간
    /// </summary>
    private const float TransitionClipEndTiming = 0.95f;

    /// <summary>
    /// 일어나기에서 각성으로 넘어가는 시점과 섞는 시간 (초). 일어나기 클립이 반복되기 전에 섞기가 끝나게 한다
    /// </summary>
    private const float GetUpEndTiming = 0.85f;

    private const float GetUpToPowerUpBlend = 0.15f;

    private void Awake()
    {
        _bossMove = GetComponent<BossMove>();
        _bossHealth = GetComponent<BossHealth>();
        _parryStack = GetComponent<ParryStack>();
        _bossParryable = GetComponent<BossParryable>();
        _bossSound = GetComponent<BossSound>();
        _corpseGrounding = GetComponent<BossCorpseGrounding>();
        _animator = GetComponent<Animator>();
        _stateMachine = new BossStateMachine(BossState.Spawn);

        CollectPatterns();

        // 1페이즈는 한손검으로 싸우고, 얼굴 VFX 는 꺼 둔다
        if (_leftHandSword != null)
        {
            _leftHandSword.SetActive(false);
        }

        if (_faceEffect != null)
        {
            _faceEffect.SetActive(false);
        }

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
        _bossHealth.Phase1Defeated += HandlePhase1Defeated;
        _bossHealth.Defeated += HandleDied;
        _bossHealth.Damaged += HandleDamaged;

        if (_parryStack != null)
        {
            _parryStack.GroggyChanged += HandleGroggyChanged;
        }

        if (_stateMachine.CurrentState == BossState.Spawn)
        {
            Spawn();
        }

        // 컨트롤러가 꺼져 있던 동안(패턴 테스터 등) 1페이즈 체력이 다 닳았다면 다시 켜질 때 전환을 시작한다
        if (_hasStarted && _bossHealth.IsPhase1Defeated && _stateMachine.CurrentState != BossState.PhaseTransition)
        {
            HandlePhase1Defeated();
        }
    }

    private void OnDisable()
    {
        _stateMachine.StateChanged -= HandleStateChanged;
        _bossHealth.Phase1Defeated -= HandlePhase1Defeated;
        _bossHealth.Defeated -= HandleDied;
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

    private void Start()
    {
        _hasStarted = true;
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

            // 1페이즈 전투를 시작한 자리 (등장 연출이 끝난 자리). 페이즈 전환 · 사망 연출을 이 자리에서 찍고, 2페이즈도 이 자리에서 시작한다
            if (next == BossState.Combat)
            {
                RecordBattleStart();
            }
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
            StartPhaseTransition();
        }

        if (next == BossState.Dead)
        {
            PlayDeath();
        }
    }

    // 진짜 사망. 씬에 사망 연출이 있으면 쓰러지는 동작 없이 선 채로 연출(처형)에 넘기고, 없으면 사망 동작을 재생한다
    private void PlayDeath()
    {
        _bossMove.Stop();

        if (_bodyCollider != null)
        {
            _bodyCollider.enabled = false;
        }

        gameObject.layer = Layers.Corpse;

        // 사망 연출은 연출 매니저가 재생한다. 연출이 끝날 때까지 다른 시스템(클리어 연출·엔딩 화면 등)에 사망을 알리지 않는다.
        // 연출이 ReleaseDeathNotice 로 알린다
        if (BossDeathCinematic.TryRequest(this))
        {
            _bossHealth.HoldDeathNotice();
            return;
        }

        _animator.SetTrigger(DieHash);
    }

    // 사망 연출이 끝나거나 끊길 때, 미뤄 둔 진짜 사망 알림을 보낸다
    public void ReleaseDeathNotice()
    {
        _bossHealth.ReleaseDeathNotice();
    }

    private void HandlePhase1Defeated()
    {
        if (_currentPhase != BossPhase.Phase1) return;

        // 그로기 등 다른 상태에서 맞아 쓰러져도 전환할 수 있도록 먼저 전투 상태로 돌린다
        if (!_stateMachine.ChangeState(BossState.PhaseTransition))
        {
            _stateMachine.ChangeState(BossState.Combat);
            _stateMachine.ChangeState(BossState.PhaseTransition);
        }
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
        _bossHealth.SetInvulnerable(true);
        StopSpawn();

        // 씬에 등장 연출이 있으면 처음 한 번은 연출 매니저에 재생을 맡기고, 연출이 끝나면 바로 전투를 시작한다
        if (BossIntroCinematic.TryRequest(this, HandleIntroFinished)) return;

        if (_bossSound != null)
        {
            _bossSound.PlayRoar();
        }

        _spawnCoroutine = StartCoroutine(WaitSecondsCoroutine());
    }

    private void HandleIntroFinished()
    {
        if (_stateMachine.CurrentState != BossState.Spawn) return;

        _stateMachine.ChangeState(BossState.Combat);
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
        _bossMove.Stop();

        StopPhaseTransition();
        _phaseTransitionCoroutine = StartCoroutine(PhaseTransitionCoroutine());
    }

    // 1페이즈 체력이 0 이 되면: 진짜처럼 쓰러져 죽은 척 → 일어나기 → 각성하며 왼손에 검 복제 → 2페이즈 체력으로 전투 재개
    private IEnumerator PhaseTransitionCoroutine()
    {
        // 1. 가짜 사망: 진짜 사망과 같은 동작으로 플레이어가 클리어했다고 착각하게 한다 (쓰러지는 소리는 BossSound 가 낸다)
        _animator.SetTrigger(DieHash);

        if (_phaseCinematic != null && _phaseCinematic.isActiveAndEnabled)
        {
            // 연출이 있으면 쓰러져 있는 시간을 연출에 맞추고, 일어나기부터 각성까지를 연출이 맡는다.
            // 쓰러지는 동안 손에 든 검을 놓아, 연출 2컷에서 검이 놓여 있을 자리(오른손 앞쪽 땅)로 떨어뜨린다
            _phaseCinematic.BeginFakeDeath();
            yield return new WaitForSeconds(_phaseCinematic.FakeDeathDuration);

            // 암전부터의 연출은 연출 매니저가 재생한다. 끝나거나 끊길 때까지 기다린다
            bool isCinematicFinished = false;
            _phaseCinematic.Request(() => isCinematicFinished = true);

            while (!isCinematicFinished)
            {
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(_fakeDeathDuration);

            // 2. 일어나기: 쓰러진 몸 위치·방향에 맞춰 보스를 옮긴 뒤 바로 일어나는 동작으로 잇는다
            BeginPhase2GetUp();
            yield return WaitForTransitionClip(Phase2GetUpStateHash, GetUpEndTiming, false);

            // 3. 각성: 플레이어를 바라보며 힘을 모으고, 도중에 왼손에 검이 나타난다.
            // 일어나기 클립은 반복 재생이라, 끝나서 처음 자세로 돌아가기 전에 넘어간다
            BeginPhase2PowerUp();
            yield return WaitForTransitionClip(Phase2PowerUpStateHash, _dualSwordAppearTiming, true);
            ShowLeftHandSword();
            yield return WaitForTransitionClip(Phase2PowerUpStateHash, TransitionClipEndTiming, true);
        }

        // 4. 2페이즈 시작
        _currentPhase = BossPhase.Phase2;
        _bossHealth.StartPhase2();
        _patternSelector.ResetPatternData();

        if (_parryStack != null)
        {
            _parryStack.ResetStack();
        }

        _phaseTransitionCoroutine = null;
        _stateMachine.ChangeState(BossState.Combat);

        Phase2CombatStarted?.Invoke();
    }

    // 2페이즈 왼손 검 (페이즈 전환 연출이 검을 복제해 생겨나게 할 때 쓴다)
    public GameObject LeftHandSword => _leftHandSword;

    // 1페이즈 전투를 시작한 순간의 보스 · 플레이어 자리. 아직 전투에 들어가지 않았으면 false
    public bool TryGetBattleStart(out BossBattleStart battleStart)
    {
        battleStart = _battleStart;
        return _hasBattleStart;
    }

    // 전투에 들어가는 순간 한 번 부른다. 등장 연출이 끝난 자리를 기억해 두었으면 그 자리를 쓴다
    // (재시작으로 연출 없이 다시 싸워도 같은 자리). 등장 연출을 본 적이 없으면 지금 보스 · 플레이어 자리를 쓴다
    private void RecordBattleStart()
    {
        _hasBattleStart = true;

        if (BossIntroCinematic.TryGetEndPose(out _battleStart)) return;

        PlayerController player = FindFirstObjectByType<PlayerController>();
        bool hasPlayer = player != null;

        _battleStart = new BossBattleStart(
            transform.position,
            transform.rotation,
            hasPlayer,
            hasPlayer ? player.transform.position : Vector3.zero,
            hasPlayer ? player.transform.rotation : Quaternion.identity
        );
    }

    // 2페이즈 얼굴 VFX (페이즈 전환 연출이 깜빡이며 켜지게 할 때 쓴다)
    public GameObject FaceEffect => _faceEffect;

    // 쓰러진 몸 자리(엉덩이 아래)로 보스를 옮긴다. 페이즈 전환 연출이 암전 동안 일어나기 동작 없이 바로 세울 때 쓴다
    public void StandAtFallenBody()
    {
        ReleaseFakeDeathGrounding();
        _animator.ResetTrigger(DieHash);

        Transform hips = _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Hips) : null;

        if (hips == null) return;

        Vector3 position = hips.position;
        position.y = transform.position.y;
        transform.position = position;
    }

    // 쓰러진 몸 위치·방향에 맞춰 보스를 옮긴 뒤 바로 일어나는 동작을 시작한다
    public void BeginPhase2GetUp()
    {
        ReleaseFakeDeathGrounding();
        AlignRootToFallenBody();
        _animator.ResetTrigger(DieHash);
        _animator.CrossFade(Phase2GetUpStateHash, 0f, 0, 0f);
        _animator.Update(0f);
    }

    // 각성 동작(2페이즈 전투 준비)을 시작하며 주위에 힘을 터뜨린다.
    // playsAwakenSound 가 false 면 각성 소리를 내지 않는다 (페이즈 전환 연출이 자기 효과음을 낼 때)
    public void BeginPhase2PowerUp(bool playsAwakenSound = true)
    {
        _animator.CrossFade(Phase2PowerUpStateHash, GetUpToPowerUpBlend, 0, 0f);
        PlayEffect(_powerUpEffectPrefab, transform.position);

        if (playsAwakenSound && _bossSound != null)
        {
            _bossSound.PlayPhase2Awaken();
        }
    }

    // 2페이즈 체력을 미리 채운다. 연출 마지막 컷에서 플레이어 카메라가 보스를 고정할 수 있게 살아 있는 상태로 만든다
    // (전환이 끝날 때 다시 불러도 한 번만 채워진다)
    public void StartPhase2Health()
    {
        _bossHealth.StartPhase2();
    }

    public void ShowFaceEffect()
    {
        if (_faceEffect != null)
        {
            _faceEffect.SetActive(true);
        }
    }

    // 사망 동작은 쓰러진 자리·방향이 일어나기 동작의 첫 자세와 달라서, 엉덩이 위치와 머리 방향이 맞도록 보스를 옮긴다
    private void AlignRootToFallenBody()
    {
        if (!TryGetFallenBodyRoot(out Vector3 position, out Quaternion rotation)) return;

        transform.SetPositionAndRotation(position, rotation);
    }

    // 쓰러진 몸에 일어나기 동작의 첫 자세를 맞추려면 보스 루트가 있어야 할 자리·방향 (페이즈 전환 연출이 루트를 천천히 옮길 때도 쓴다)
    public bool TryGetFallenBodyRoot(out Vector3 position, out Quaternion rotation)
    {
        position = transform.position;
        rotation = transform.rotation;

        if (!_animator.isHuman) return false;

        Transform hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
        Transform head = _animator.GetBoneTransform(HumanBodyBones.Head);

        if (hips == null || head == null) return false;

        Vector3 headDirection = head.position - hips.position;
        headDirection.y = 0f;

        if (headDirection.sqrMagnitude < Mathf.Epsilon) return false;

        rotation = Quaternion.LookRotation(headDirection.normalized, Vector3.up);
        position = hips.position - rotation * GetUpStartHipsLocal;
        position.y = transform.position.y;
        return true;
    }

    // 전환 동작이 정해진 시점까지 재생되기를 기다린다. 너무 오래 걸리면 넘어간다
    private IEnumerator WaitForTransitionClip(int stateHash, float timing, bool lookAtPlayer)
    {
        float timeoutTime = Time.time + _phaseTransitionDuration;

        while (Time.time < timeoutTime)
        {
            if (lookAtPlayer)
            {
                _bossMove.LookAtPlayer();
            }

            AnimatorStateInfo stateInfo = _animator.GetCurrentAnimatorStateInfo(0);

            if (stateInfo.shortNameHash == stateHash && stateInfo.normalizedTime >= timing) yield break;

            yield return null;
        }
    }

    // 왼손에 검이 나타난다 (얼굴 VFX 도 함께 켠다)
    public void ShowLeftHandSword()
    {
        ShowLeftHandSword(true);
    }

    // playsAppearEffect 가 false 면 검이 나타나는 연기를 터뜨리지 않는다 (페이즈 전환 연출이 자기 VFX 를 쓸 때)
    public void ShowLeftHandSword(bool playsAppearEffect)
    {
        if (_leftHandSword == null || _leftHandSword.activeSelf) return;

        _leftHandSword.SetActive(true);

        if (playsAppearEffect)
        {
            PlayEffect(_dualSwordAppearEffectPrefab, _leftHandSword.transform.position);
        }

        ShowFaceEffect();

        if (_bossSound != null)
        {
            _bossSound.PlayDualSwordSummon(_leftHandSword.transform.position);
        }
    }

    private void PlayEffect(GameObject effectPrefab, Vector3 position)
    {
        if (effectPrefab == null) return;

        Instantiate(effectPrefab, position, transform.rotation);
    }

    private void StopPhaseTransition()
    {
        if (_phaseTransitionCoroutine == null) return;

        StopCoroutine(_phaseTransitionCoroutine);
        _phaseTransitionCoroutine = null;

        // 전환이 끊기면 연출도 끊어 화면·카메라·플레이어 조작을 되돌린다
        if (_phaseCinematic != null)
        {
            _phaseCinematic.Stop();
        }

        ReleaseFakeDeathGrounding();
    }

    // 가짜 사망으로 바닥에 내려놓은 몸(루트)을 원래 자리 · 방향으로 되돌리고 바닥 따라가기를 다시 켠다. 일어나기 전에 부른다
    private void ReleaseFakeDeathGrounding()
    {
        if (_corpseGrounding != null)
        {
            _corpseGrounding.ReleaseFakeDeath();
        }
    }

    private void Combat()
    {
        // 맞아서 움찔하는 동안은 새 패턴을 시작하지 않는다 (공격 기회)
        if (IsFlinching) return;
        if (_patternCoroutine != null) return;

        BossPatternDataSO pattern = SelectConditionalPattern();

        if (pattern == null && _bossMove.DistanceToPlayer > _approachTriggerDistance)
        {
            pattern = _patternSelector.SelectApproachPattern(_approachPatterns);
        }

        if (pattern == null)
        {
            pattern = _patternSelector.SelectPattern(_currentPhase, _bossMove.DistanceToPlayer, CanStartPattern);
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

            // 돌진 애니메이션은 대기로 돌아가는 전이가 없어, 남아 있으면 다음 패턴까지 돌진 자세로 플레이어에 붙어 버린다.
            // 정상적으로 끝난 패턴이 남겼다면 원인을 찾을 수 있게 패턴 이름을 남기고 대기로 되돌린다
            if (_bossMove.LeaveDashState())
                Debug.LogWarning($"[BossController] '{patternData.name}' 패턴이 끝났는데 돌진 애니메이션이 남아 있어 대기로 되돌립니다", this);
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

    // 패턴이 지금 시작할 수 있다고 하는지 (패턴 컴포넌트가 없으면 막지 않는다)
    private bool CanStartPattern(BossPatternDataSO patternData)
    {
        return !_patterns.TryGetValue(patternData, out BossPatternBase pattern) || pattern.CanStart;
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
        // 방금 회피했으면 (회피 패턴 포함) 대기 시간 동안 다시 회피하지 않는다
        if (!_bossMove.IsDodgeReady) return false;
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

        // 돌진 도중에 끊긴 패턴이 남긴 돌진 애니메이션을 대기로 되돌린다 (그로기 · 페이즈 전환 · 사망은 이어서 자기 동작을 튼다)
        _bossMove.LeaveDashState();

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
        // 맞아서 움찔하는 동안은 걷지 않는다
        if (IsFlinching) return;

        _bossMove.Walk();
        //_bossMove.Dodge();
    }

    private bool IsFlinching => Time.time < _flinchEndTime;

    // 맞았을 때, 공격 · 회피 · 은신 중이 아닌 전투 상태(패턴 사이에 쉬거나 걷는 중)면 맞은 방향에 맞춰 움찔한다.
    // 공격 중에는 움찔하지 않고 HitFlash(BossHitFlash)만 나온다. 움찔한 뒤 대기 시간 동안은 다시 움찔하지 않는다
    private void HandleDamaged(DamageInfo damageInfo)
    {
        if (_bossHealth.IsDead) return;
        if (_stateMachine.CurrentState != BossState.Combat) return;
        if (_currentPattern != null || _bossMove.IsDodging || _bossMove.IsStealthed) return;
        if (Time.time < _nextFlinchTime) return;

        // 한손검 · 쌍검 스킬과 강공격은 맞은 쪽을 밀어내는 공격이라 크게 움찔한다
        bool isLarge = damageInfo.Knockback != KnockbackType.None;
        int[] stateHashes = isLarge ? LargeHitStateHashes : HitStateHashes;

        _bossMove.Stop();
        _animator.CrossFadeInFixedTime(stateHashes[GetHitDirectionIndex(damageInfo.HitDirection)], HitFlinchCrossFade);

        _flinchEndTime = Time.time + (isLarge ? _largeHitFlinchDuration : _hitFlinchDuration);
        _nextFlinchTime = _flinchEndTime + _hitFlinchCooldown;
    }

    // 공격한 쪽이 보스의 앞(0) · 뒤(1) · 왼쪽(2) · 오른쪽(3) 중 어디인지. hitDirection 은 공격한 쪽 → 보스 방향이다
    private int GetHitDirectionIndex(Vector3 hitDirection)
    {
        Vector3 toAttacker = -hitDirection;
        toAttacker.y = 0f;
        if (toAttacker.sqrMagnitude <= Mathf.Epsilon) return 0;

        float front = Vector3.Dot(toAttacker, transform.forward);
        float right = Vector3.Dot(toAttacker, transform.right);

        if (Mathf.Abs(front) >= Mathf.Abs(right))
            return (front >= 0f) ? 0 : 1;

        return (right >= 0f) ? 3 : 2;
    }
}