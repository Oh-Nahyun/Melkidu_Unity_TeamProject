using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

// 스테이지 클리어 연출(Timeline TL_StageClear)을 재생한다.
// 게임 시작과 구역 실패 뒤 부활은 고요한 밤(푸른 하늘)에서 시작하고, 웨이브가 시작되면 핏빛 밤으로 물든다.
public class StageClearSequence : MonoBehaviour
{
    // 매 프레임 넣는 게임 속도 요청의 수명 (초, 실제 시간). 넣기를 멈추면 이 시간 안에 저절로 풀린다
    private const float TimeScaleRequestLifetime = 0.05f;

    [SerializeField]
    private PlayableDirector _director;

    [SerializeField]
    private PlayableAsset _clearTimeline;

    [SerializeField]
    private PlayableAsset _bossEntryTimeline;

    [Tooltip("클리어되면 클리어 연출을, 전투가 시작되면 전투 상태로 되돌리는 구역들. 보스 구역도 넣는다")]
    [SerializeField]
    private BattleZone[] _battleZones;

    [Tooltip("웨이브 표시를 불태워 없앨 HUD 연출")]
    [SerializeField]
    private UI_HudCalm _hudCalm;

    [SerializeField]
    private bool _useTestKeys = true;

    [Tooltip("Timeline이 움직이는 게임 속도. 재생 중에만 Time.timeScale에 넣는다")]
    [Range(0.05f, 1f)]
    [SerializeField]
    private float _timeScale = 1f;

    [Tooltip("보스가 쓰러지면 클리어 연출(회색 · 슬로우)을 이 시점(초)에서 멈춰 두고, 보스 처치 연출이 끝나면 이어서 재생한다")]
    [SerializeField, Min(0f)]
    private float _bossDeathHoldTime = 1.2f;

    private bool _isDrivingTimeScale;
    private bool _isWaitingBossCinematic;
    private bool _isHeldForCinematic;
    private BossHealth _bossHealth;
    private bool _isPausedByGame;
    private bool _hasPausedDirector;
    private BossController _boss;

    public bool IsCleared { get; private set; }

    private void Awake()
    {
        if (_director == null)
            return;

        _director.playOnAwake = false;
        _director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
        _director.extrapolationMode = DirectorWrapMode.Hold;
    }

    private void OnEnable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnWaveStarted += HandleWaveStarted;
            zone.OnBossAppeared += HandleBossAppeared;
            zone.OnBossDefeated += HandleBossDefeated;
            zone.OnZoneReset += HandleZoneReset;
            zone.OnZoneCleared += PlayClear;
        }
    }

    // 게임 시작은 고요한 밤(푸른 하늘). 이어하기로 정화한 구역에서 시작해도 같다
    private void Start()
    {
        if (!IsCleared)
            SetCalmImmediate();
    }

    private void Update()
    {
        if (_useTestKeys)
            HandleTestKeys();

        if (UpdatePause())
            return;

        UpdateBossCinematicHold();

        if (_isDrivingTimeScale)
            DriveTimeScale();
    }

    // Timeline이 움직이는 게임 속도를 넣는다. GameTimeController가 있으면 짧은 요청으로 넣어 그로기 슬로우 등 다른 연출과 겹치면 더 느린 쪽이 이기게 한다.
    // Timeline이 끝까지 재생되면 더 이상 게임 속도를 붙잡지 않는다
    private void DriveTimeScale()
    {
        bool isFinished = !_isHeldForCinematic && _director.time >= _director.duration;
        if (isFinished)
        {
            StopDrivingTimeScale();
            return;
        }

        GameTimeController timeController = GameTimeController.Instance;
        if (timeController == null)
        {
            Time.timeScale = _timeScale;
            return;
        }

        if (_timeScale < 1f)
            timeController.SlowMotion(_timeScale, TimeScaleRequestLifetime);
    }

    // 일시정지 동안 Timeline을 멈춰 두고, 풀리면 이어서 재생한다
    private bool UpdatePause()
    {
        bool isPaused = UnpausedTime.IsPaused;
        if (isPaused == _isPausedByGame || _director == null)
            return isPaused;

        _isPausedByGame = isPaused;
        if (isPaused && _director.state == PlayState.Playing)
        {
            _director.Pause();
            _hasPausedDirector = true;
        }
        else if (!isPaused && _hasPausedDirector)
        {
            _hasPausedDirector = false;
            _director.Resume();
        }

        return isPaused;
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnWaveStarted -= HandleWaveStarted;
            zone.OnBossAppeared -= HandleBossAppeared;
            zone.OnBossDefeated -= HandleBossDefeated;
            zone.OnZoneReset -= HandleZoneReset;
            zone.OnZoneCleared -= PlayClear;
        }

        ReleaseBoss();
        StopDrivingTimeScale();
    }

    public void PlayClear()
    {
        if (_director == null || IsCleared)
            return;

        IsCleared = true;
        _isDrivingTimeScale = true;
        BurnOutWave();
        PlayFromStart(_clearTimeline);
    }

    public void PlayBossEntry()
    {
        if (_director == null || !IsCleared)
            return;

        IsCleared = false;
        StopDrivingTimeScale();
        BurnOutWave();
        PlayFromStart(_bossEntryTimeline);
    }

    // 다음 구역 첫 웨이브: 달에서부터 핏빛이 번지며 전투 하늘로 돌아간다(TL_BossEntry)
    public void PlayReturnToCombat()
    {
        if (_director == null || !IsCleared)
            return;

        if (_bossEntryTimeline == null)
        {
            ResetToCombat();
            return;
        }

        IsCleared = false;
        StopDrivingTimeScale();
        RestoreWave();
        PlayFromStart(_bossEntryTimeline);
    }

    // 연출 없이 바로 고요한 밤으로 맞춘다
    public void SetCalmImmediate()
    {
        if (_director == null)
            return;

        IsCleared = true;
        StopDrivingTimeScale();
        BurnOutWave();

        PlayFromStart(_clearTimeline);
        _director.time = _director.duration;
        _director.Evaluate();
        _director.Pause();
    }

    public void ResetToCombat()
    {
        if (_director == null)
            return;

        IsCleared = false;
        StopDrivingTimeScale();
        RestoreWave();

        // 클리어 Timeline의 0초 값(전투 상태)을 한 번 적용하고 멈춰 둔다
        PlayFromStart(_clearTimeline);
        _director.Evaluate();
        _director.Pause();
    }

    // 이전 구역의 클리어 연출(고요한 밤)이 남아 있으면 핏빛이 번지며 핏빛 밤으로 되돌아간다.
    private void HandleWaveStarted(int waveNumber, int waveCount)
    {
        if (IsCleared)
            PlayReturnToCombat();
    }

    // 보스 1페이즈는 고요한 밤에서 시작한다
    private void HandleBossAppeared(GameObject boss)
    {
        if (!IsCleared)
            SetCalmImmediate();

        // 앞 구역 클리어 연출이 게임 속도를 붙잡고 있었다면 보스전 전에 놓는다
        StopDrivingTimeScale();

        ReleaseBoss();
        _boss = boss.GetComponentInChildren<BossController>();
        if (_boss != null)
            _boss.Phase2CombatStarted += HandlePhase2CombatStarted;

        _bossHealth = boss.GetComponentInChildren<BossHealth>();
        if (_bossHealth != null)
            _bossHealth.Defeated += HandleBossDying;
    }

    // 보스가 쓰러지는 순간 클리어 연출을 시작한다. 처치 연출로 넘어가기 전 회색 화면 · 슬로우를 보여 준다
    private void HandleBossDying()
    {
        PlayClear();
        _isWaitingBossCinematic = IsCleared;
    }

    // 처치 연출이 재생되는 동안은 클리어 연출을 멈춰 두고, 끝나면(화면이 다시 밝아지면) 이어서 재생한다
    private void UpdateBossCinematicHold()
    {
        if (_isHeldForCinematic)
        {
            if (CinematicManager.IsAnyPlaying)
                return;

            _isHeldForCinematic = false;
            _director.Resume();
            return;
        }

        if (!_isWaitingBossCinematic || _director.time < _bossDeathHoldTime)
            return;

        _isWaitingBossCinematic = false;
        if (!CinematicManager.IsAnyPlaying)
            return;

        _director.Pause();
        _isHeldForCinematic = true;
    }

    private void HandleBossDefeated(GameObject boss)
    {
        ReleaseBoss();
    }

    // 구역에서 죽어 되돌려지면(웨이브 · 보스전), 사망 화면이 덮고 있는 동안(부활 직전) 고요한 밤으로 되돌린다.
    // 다시 웨이브 시작 영역에 들어가면 핏빛 밤으로 물든다 (HandleWaveStarted)
    private void HandleZoneReset()
    {
        ReleaseBoss();

        if (!IsCleared)
            SetCalmImmediate();
    }

    // 가짜 사망: 쓰러져 있는 동안은 고요한 밤을 유지해 클리어한 것처럼 보이게 하고, 일어나 2페이즈 전투를 시작할 때 핏빛 밤으로 물든다
    private void HandlePhase2CombatStarted()
    {
        PlayBossEntry();
    }

    private void ReleaseBoss()
    {
        if (_bossHealth != null)
        {
            _bossHealth.Defeated -= HandleBossDying;
            _bossHealth = null;
        }

        if (_boss == null)
            return;

        _boss.Phase2CombatStarted -= HandlePhase2CombatStarted;
        _boss = null;
    }

    private void HandleTestKeys()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.cKey.wasPressedThisFrame)
            PlayClear();

        if (keyboard.bKey.wasPressedThisFrame)
            PlayBossEntry();

        if (keyboard.xKey.wasPressedThisFrame)
            ResetToCombat();
    }

    // 다른 Timeline으로 바꿀 때는 먼저 멈추고 바꿔 끼운 뒤 처음부터 재생한다
    private void PlayFromStart(PlayableAsset timeline)
    {
        _isWaitingBossCinematic = false;
        _isHeldForCinematic = false;

        if (timeline != null && _director.playableAsset != timeline)
        {
            _director.Stop();
            _director.playableAsset = timeline;
        }

        _director.time = 0d;
        _director.Play();
    }

    // 2스테이지 클리어 때 이미 없어졌으면 보스 등장 때는 아무것도 하지 않는다
    private void BurnOutWave()
    {
        if (_hudCalm != null)
            _hudCalm.BurnOutWave();
    }

    private void RestoreWave()
    {
        if (_hudCalm != null)
            _hudCalm.RestoreWave();
    }

    private void StopDrivingTimeScale()
    {
        if (!_isDrivingTimeScale)
            return;

        _isDrivingTimeScale = false;

        // GameTimeController에 넣은 요청은 수명이 짧아 저절로 풀리고, 다른 연출이 걸어 둔 슬로우는 건드리지 않는다
        if (GameTimeController.Instance == null)
            Time.timeScale = 1f;
    }
}
