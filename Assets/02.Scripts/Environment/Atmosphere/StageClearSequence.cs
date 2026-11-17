using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

// 스테이지 클리어 연출(Timeline TL_StageClear)을 재생한다.
// _battleZones(잡몹 담당 BattleZone)가 모든 웨이브를 끝내면(보스 구역은 보스를 처치하면) PlayClear()를,
// 다음 구역의 첫 웨이브가 시작되면 ResetToCombat()을, 보스가 나타나면 PlayBossEntry()를 부른다.
// 처치 순간 잠깐 느려지는 연출: Timeline이 _timeScale을 움직이고 이 스크립트가 Time.timeScale에 넣는다.
// Timeline은 실제 시간(Unscaled)으로 흐르므로 느려지는 동안에도 연출 길이는 그대로다.
// 보스 등장(PlayBossEntry): 클리어 후 고요한 밤이 다시 핏빛 밤으로 돌아간다(TL_BossEntry).
// 클리어·보스 등장 때 HUD의 웨이브 표시를 불태워 없앤다(UI_HudCalm). 되돌리기(X)는 다시 보이게 한다.
// 테스트 키(테스트 씬 전용): C = 클리어 연출, B = (클리어된 상태에서) 보스 등장 연출, X = 전투 상태로 되돌리기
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
            zone.OnZoneCleared += PlayClear;
        }
    }

    private void Update()
    {
        if (_useTestKeys)
            HandleTestKeys();

        if (_isDrivingTimeScale)
            Time.timeScale = _timeScale;
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnWaveStarted -= HandleWaveStarted;
            zone.OnBossAppeared -= HandleBossAppeared;
            zone.OnZoneCleared -= PlayClear;
        }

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

    // 이전 구역의 클리어 연출(고요한 밤)이 남아 있으면 핏빛 밤으로 되돌린다.
    // 구역 시작이 아니라 웨이브 시작에 맞추는 것은, 웨이브가 없는 보스 구역에서는 보스 등장 연출로 되돌리기 위해서다
    private void HandleWaveStarted(int waveNumber, int waveCount)
    {
        if (IsCleared)
            ResetToCombat();
    }

    // 고요한 밤에서 보스가 나타나면 보스 등장 연출로 핏빛 밤을 되돌린다. 이미 핏빛 밤이면 아무것도 하지 않는다
    private void HandleBossAppeared(GameObject boss)
    {
        PlayBossEntry();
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
