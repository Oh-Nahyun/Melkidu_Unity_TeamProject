using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

// 스테이지 클리어 연출(Timeline TL_StageClear)을 재생한다.
// _battleZones(잡몹 담당 BattleZone)가 모든 웨이브를 끝내면(보스 구역은 보스를 처치하면) PlayClear()를,
// 다음 구역의 첫 웨이브가 시작되면 PlayReturnToCombat()을, 보스가 나타나면 PlayBossEntry()를 부른다.
// 다음 구역으로 돌아갈 때도 하늘이 한 번에 바뀌지 않게, 보스 2페이즈와 같은 연출(TL_BossEntry: 달에서부터 핏빛이 번짐)로 전투 하늘이 된다.
// 처치 순간 잠깐 느려지는 연출: Timeline이 _timeScale을 움직이고 이 스크립트가 Time.timeScale에 넣는다.
// Timeline은 실제 시간(Unscaled)으로 흐르므로 느려지는 동안에도 연출 길이는 그대로다.
// 일시정지(일시정지 메뉴 · 카운트다운 · 튜토리얼 팝업) 중에는 Timeline을 멈추고 게임 속도도 건드리지 않는다 (멈춘 게임이 다시 움직이지 않게).
// 보스 1페이즈는 고요한 밤에서 싸운다. 보스가 나타날 때 핏빛 밤이면 연출 없이 바로 고요한 밤으로 맞춘다(SetCalmImmediate).
// 보스가 가짜 사망(1페이즈 체력 0)했다가 일어나 2페이즈 전투를 시작할 때 핏빛 밤으로 돌아간다
// (BossController.Phase2CombatStarted → PlayBossEntry, TL_BossEntry). 쓰러져 있는 동안은 고요한 밤을 유지한다.
// 클리어·보스 등장 때 HUD의 웨이브 표시를 불태워 없앤다(UI_HudCalm). 되돌리기(X)는 다시 보이게 한다.
// 테스트 키(테스트 씬 전용): C = 클리어 연출, B = (클리어된 상태에서) 핏빛 밤 연출, X = 전투 상태로 되돌리기
public class StageClearSequence : MonoBehaviour
{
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

    private bool _isDrivingTimeScale;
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

    private void Update()
    {
        if (_useTestKeys)
            HandleTestKeys();

        if (UpdatePause())
            return;

        if (_isDrivingTimeScale)
            Time.timeScale = _timeScale;
    }

    // 일시정지 동안 Timeline을 멈춰 두고, 풀리면 이어서 재생한다. 일시정지 중이면 true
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

    // 다음 구역 첫 웨이브: 달에서부터 핏빛이 번지며 전투 하늘로 돌아간다(TL_BossEntry). 웨이브 표시는 다시 보이게 한다.
    // 보스 등장 Timeline이 없으면 연출 없이 바로 되돌린다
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

    // 연출 없이 바로 고요한 밤으로 맞춘다. 클리어 Timeline의 마지막 값(고요한 밤)을 한 번 적용하고 멈춰 둔다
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
    // 구역 시작이 아니라 웨이브 시작에 맞추는 것은, 웨이브가 없는 보스 구역에서는 보스 등장 연출로 되돌리기 위해서다
    private void HandleWaveStarted(int waveNumber, int waveCount)
    {
        if (IsCleared)
            PlayReturnToCombat();
    }

    // 보스 1페이즈는 고요한 밤에서 시작한다. 앞 구역을 깨고 왔으면 이미 고요한 밤이고,
    // 핏빛 밤이면(구역을 다시 시작했거나 바로 보스 구역부터 테스트할 때) 바로 고요한 밤으로 맞춘다
    private void HandleBossAppeared(GameObject boss)
    {
        if (!IsCleared)
            SetCalmImmediate();

        ReleaseBoss();
        _boss = boss.GetComponentInChildren<BossController>();
        if (_boss != null)
            _boss.Phase2CombatStarted += HandlePhase2CombatStarted;
    }

    private void HandleBossDefeated(GameObject boss)
    {
        ReleaseBoss();
    }

    // 보스전 중에 죽어 구역이 되돌려지면, 사망 화면이 덮고 있는 동안(부활 직전) 고요한 밤으로 되돌린다.
    // 2페이즈(핏빛 밤)에서 죽었을 때 부활한 뒤에도 붉은 하늘이 남았다가, 다시 보스가 나타날 때 갑자기 파래지지 않게 하기 위해서다
    private void HandleZoneReset()
    {
        bool wasBossFight = _boss != null;
        ReleaseBoss();

        if (wasBossFight && !IsCleared)
            SetCalmImmediate();
    }

    // 가짜 사망: 쓰러져 있는 동안은 고요한 밤을 유지해 클리어한 것처럼 보이게 하고, 일어나 2페이즈 전투를 시작할 때 핏빛 밤으로 물든다
    private void HandlePhase2CombatStarted()
    {
        PlayBossEntry();
    }

    private void ReleaseBoss()
    {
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
        Time.timeScale = 1f;
    }
}
