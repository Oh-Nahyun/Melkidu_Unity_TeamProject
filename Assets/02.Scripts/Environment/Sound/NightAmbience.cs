using UnityEngine;

// 스테이지의 배경 음악
public class NightAmbience : MonoBehaviour
{
    // 엘리트 음악을 확인하는 간격 (초)
    private const float EliteCheckInterval = 0.25f;

    // 줄여 끄는 중에 같은 곡을 다시 틀면 SoundManager가 같은 곡으로 보고 무시하므로, 다 꺼진 뒤 이만큼 더 기다렸다 튼다 (초)
    private const float RestartMargin = 0.1f;

    private enum Track
    {
        None,
        Forest,
        Combat,
        BossIntro,
        BossPhase1,
        BossTransition,
        BossPhase2,
        BossClear,
    }

    [Header("숲소리")]
    [Tooltip("반복되는 숲소리 (Loop가 켜진 큐)")]
    [SerializeField] private SoundCue _forestLoop;

    [Tooltip("씬이 시작될 때 숲소리가 커지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _fadeInTime = 3f;

    [Tooltip("전투 · 엘리트 음악이 시작될 때 숲소리가 줄어드는 시간 (초)")]
    [SerializeField, Min(0f)] private float _stopFadeTime = 2.5f;

    [Tooltip("다시 밤하늘로 돌아오거나 엘리트 음악이 끝나 숲소리가 다시 커지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _resumeFadeTime = 4f;

    [Tooltip("구역을 정화한 뒤 숲소리를 다시 틀기까지 기다리는 시간 (초, 실제 시간). 밤하늘이 걷히는 연출에 맞춘다")]
    [SerializeField, Min(0f)] private float _resumeDelayAfterClear = 2f;

    [Tooltip("씬을 나갈 때 음악이 줄어드는 시간 (초)")]
    [SerializeField, Min(0f)] private float _fadeOutTime = 1.5f;

    [Header("전투 음악")]
    [Tooltip("웨이브 전투 중에 반복되는 음악 (Loop가 켜진 큐). 엘리트 · 보스 음악이 나오는 동안은 틀지 않는다")]
    [SerializeField] private SoundCue _combatMusic;

    [Tooltip("전투 음악이 커지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _combatFadeInTime = 1.5f;

    [Header("보스 등장 · 1페이즈")]
    [Tooltip("등장 연출이 시작될 때 트는 음악 (Loop 끈 큐). 끝나면 1페이즈 전투 음악으로 넘어간다")]
    [SerializeField] private SoundCue _bossIntroMusic;

    [Tooltip("등장 연출 음악 타이밍 (초). +면 연출 시작보다 그만큼 늦게 틀고, -면 곡 앞부분을 그만큼 건너뛰고 튼다")]
    [SerializeField] private float _bossIntroOffset;

    [Tooltip("등장 연출 음악이 커지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossIntroFadeInTime = 0.5f;

    [Tooltip("보스가 나타난 뒤 등장 연출이 시작되기를 기다리는 시간 (초, 실제 시간). 그동안 연출이 없으면(재도전 등) 1페이즈 전투 음악을 바로 튼다")]
    [SerializeField, Min(0f)] private float _bossIntroWaitTime = 0.5f;

    [Tooltip("1페이즈 전투 중에 반복되는 음악 (Loop가 켜진 큐)")]
    [SerializeField] private SoundCue _bossMusic;

    [Header("보스 페이즈 전환 · 2페이즈")]
    [Tooltip("페이즈 전환 연출이 시작될 때 트는 음악 (Loop 끈 큐). 끝나면 2페이즈 전투 음악으로 넘어간다")]
    [SerializeField] private SoundCue _bossTransitionMusic;

    [Tooltip("페이즈 전환 연출 음악 타이밍 (초). +면 연출 시작보다 그만큼 늦게 틀고, -면 곡 앞부분을 그만큼 건너뛰고 튼다")]
    [SerializeField] private float _bossTransitionOffset;

    [Tooltip("페이즈 전환 연출 음악이 커지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossTransitionFadeInTime = 0.5f;

    [Tooltip("2페이즈 전투 중에 반복되는 음악 (Loop가 켜진 큐)")]
    [SerializeField] private SoundCue _bossPhase2Music;

    [Header("보스 음악 공통")]
    [Tooltip("재도전처럼 등장 연출 없이 1페이즈 전투 음악을 바로 틀 때 커지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossFadeInTime = 1.5f;

    [Tooltip("연출 음악이 끝나 갈 때 전투 음악으로 겹쳐 넘어가는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossLoopCrossfadeTime = 1f;

    [Tooltip("구역이 되돌려지거나 처치 음악을 기다리는 동안 보스 음악이 줄어드는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossFadeOutTime = 3f;

    [Tooltip("1페이즈가 끝나 쓰러진 동안 보스 음악이 줄어드는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossPauseFadeTime = 1f;

    [Header("보스 처치 음악")]
    [Tooltip("보스가 쓰러지는 순간부터 처치 연출 · 엔딩 화면까지 이어지는 음악")]
    [SerializeField] private SoundCue _bossClearMusic;

    [Tooltip("처치 음악 타이밍 (초). +면 쓰러지는 순간보다 그만큼 늦게 틀고, -면 곡 앞부분을 그만큼 건너뛰고 튼다")]
    [SerializeField] private float _bossClearOffset;

    [Tooltip("보스 처치 음악이 커지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossClearFadeInTime = 1f;

    [Header("엘리트 음악")]
    [Tooltip("엘리트 음악 볼륨이 이보다 커지면 숲소리를 끈다")]
    [SerializeField, Range(0f, 1f)] private float _eliteStartVolume = 0.05f;

    [Tooltip("엘리트 음악 볼륨이 이보다 작아지면 숲소리를 다시 튼다")]
    [SerializeField, Range(0f, 1f)] private float _eliteEndVolume = 0.15f;

    [Header("부엉이")]
    [Tooltip("부엉이 울음 (클립 여러 개면 무작위)")]
    [SerializeField] private SoundCue _owl;

    [Tooltip("다음 울음까지 기다리는 시간 범위 (초)")]
    [SerializeField] private Vector2 _owlInterval = new Vector2(25f, 50f);

    [Tooltip("플레이어에게서 떨어진 거리 범위 (m)")]
    [SerializeField] private Vector2 _owlDistance = new Vector2(25f, 40f);

    [Tooltip("플레이어보다 이만큼 높은 곳에서 운다 (나무 위, m)")]
    [SerializeField] private float _owlHeight = 8f;

    [Tooltip("비워 두면 PlayerHealth로 찾는다")]
    [SerializeField] private PlayerHealth _player;

    private WaveStartArea[] _waveStartAreas;
    private BattleZone[] _battleZones;
    private GameObject _boss;
    private BossHealth _bossHealth;
    private BossController _bossController;
    private BossPhaseCinematic _phaseCinematic;

    // 지금 보스전에서 틀어야 할 곡과, 그 곡을 틀어도 되는 시각 · 건너뛸 앞부분 (초, 실제 시간)
    private Track _bossTrack;
    private float _bossTrackStartTime;
    private float _bossTrackSeek;

    private bool _isWaitingIntro;
    private float _introDecideTime;
    private bool _isWaitingTransition;
    private bool _isBossMusicPaused;
    private bool _isBossCleared;
    private float _clearStartTime;
    private float _clearSeek;

    private Track _currentTrack;
    private Track _lastStoppedTrack;

    // 연출 음악(등장 · 전환)이 끝나 가서 전투 음악으로 넘길 시각 (초, 실제 시간)
    private float _currentTrackEndTime;
    private bool _isInBattle;
    private bool _isEliteMusicPlaying;
    private bool _hasStarted;
    private float _canPlayTime;
    private float _nextEliteCheckTime;
    private float _nextOwlTime;

    private void Awake()
    {
        if (_player == null)
            _player = FindAnyObjectByType<PlayerHealth>();

        _waveStartAreas = FindObjectsByType<WaveStartArea>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _battleZones = new BattleZone[_waveStartAreas.Length];
        for (int i = 0; i < _waveStartAreas.Length; i++)
            _battleZones[i] = _waveStartAreas[i].GetComponent<BattleZone>();
    }

    private void OnEnable()
    {
        for (int i = 0; i < _waveStartAreas.Length; i++)
        {
            _waveStartAreas[i].WaveStartRequested += HandleWaveStarted;
            _waveStartAreas[i].ZoneCleared += HandleZoneCleared;

            if (_battleZones[i] != null)
            {
                _battleZones[i].OnBossAppeared += HandleBossAppeared;
                _battleZones[i].OnBossDefeated += HandleBossDefeated;
                _battleZones[i].OnZoneReset += HandleZoneReset;
            }
        }
    }

    private void OnDisable()
    {
        for (int i = 0; i < _waveStartAreas.Length; i++)
        {
            if (_waveStartAreas[i] != null)
            {
                _waveStartAreas[i].WaveStartRequested -= HandleWaveStarted;
                _waveStartAreas[i].ZoneCleared -= HandleZoneCleared;
            }

            if (_battleZones[i] != null)
            {
                _battleZones[i].OnBossAppeared -= HandleBossAppeared;
                _battleZones[i].OnBossDefeated -= HandleBossDefeated;
                _battleZones[i].OnZoneReset -= HandleZoneReset;
            }
        }
    }

    private void Start()
    {
        _hasStarted = true;
        ScheduleNextOwl();
        UpdateMusic(_fadeInTime);
    }

    // SoundManager는 씬을 넘어 남으므로, 이 씬을 나갈 때 음악을 줄여 끈다
    private void OnDestroy()
    {
        ReleaseBoss();

        if (_currentTrack != Track.None && SoundManager.Instance != null)
            SoundManager.Instance.StopBGM(_fadeOutTime);
    }

    private void Update()
    {
        CheckEliteMusic();
        UpdateBossTrack();
        UpdateMusic(_resumeFadeTime);
        UpdateOwl();
    }

    // 지금 나와야 할 곡: 보스 처치 > 보스전 > 웨이브 전투 > 고요한 밤하늘의 숲소리 > 없음
    private Track GetWantedTrack()
    {
        float now = Time.unscaledTime;
        if (_isBossCleared && _bossClearMusic != null)
            return now >= _clearStartTime ? Track.BossClear : Track.None;

        // 보스가 나온 뒤에는 연출 사이 · 1페이즈 쓰러짐 동안에도 전투 음악으로 돌아가지 않는다
        if (_boss != null)
        {
            bool isReady = _bossTrack != Track.None && now >= _bossTrackStartTime && GetCue(_bossTrack) != null;
            return isReady ? _bossTrack : Track.None;
        }

        if (_isInBattle && !_isEliteMusicPlaying && _combatMusic != null)
            return Track.Combat;

        if (!_isInBattle && !_isEliteMusicPlaying && _forestLoop != null)
            return Track.Forest;

        return Track.None;
    }

    // 나와야 할 곡과 지금 곡이 다르면 바꾼다
    private void UpdateMusic(float forestFadeTime)
    {
        if (!_hasStarted || SoundManager.Instance == null)
            return;

        Track wanted = GetWantedTrack();
        if (wanted == _currentTrack)
            return;

        switch (wanted)
        {
            case Track.None:
                StopCurrent();
                break;

            case Track.Forest:
                // 정화 직후 등 아직 틀 때가 아니면, 나오던 곡(보스 음악)만 먼저 줄여 끈다
                if (Time.unscaledTime < _canPlayTime)
                {
                    StopCurrent();
                    return;
                }

                SoundManager.Instance.PlayBGM(_forestLoop, forestFadeTime);
                _currentTrack = Track.Forest;
                ScheduleNextOwl();
                break;

            case Track.Combat:
                SoundManager.Instance.PlayBGM(_combatMusic, _combatFadeInTime);
                _currentTrack = Track.Combat;
                break;

            default:
                PlayBossTrack(wanted);
                break;
        }
    }

    // 보스전 곡(등장 · 1페이즈 · 전환 · 2페이즈 · 처치)을 튼다
    private void PlayBossTrack(Track track)
    {
        // 방금 줄여 끈 곡을 다시 틀 때만 다 꺼지기를 기다린다
        if (_currentTrack == Track.None && track == _lastStoppedTrack && Time.unscaledTime < _canPlayTime)
            return;

        SoundCue cue = GetCue(track);
        float seek = track == Track.BossClear ? _clearSeek : _bossTrackSeek;
        float fadeTime = GetFadeInTime(track);
        UiSound.PlayMusicFrom(cue, fadeTime, seek);

        if (track == Track.BossIntro || track == Track.BossTransition)
        {
            float remaining = UiSound.GetLength(cue) - seek - _bossLoopCrossfadeTime;
            _currentTrackEndTime = Time.unscaledTime + Mathf.Max(0f, remaining);
        }

        _currentTrack = track;
    }

    private SoundCue GetCue(Track track)
    {
        switch (track)
        {
            case Track.BossIntro:
                return _bossIntroMusic;
            case Track.BossPhase1:
                return _bossMusic;
            case Track.BossTransition:
                return _bossTransitionMusic;
            case Track.BossPhase2:
                return _bossPhase2Music;
            case Track.BossClear:
                return _bossClearMusic;
            default:
                return null;
        }
    }

    private float GetFadeInTime(Track track)
    {
        switch (track)
        {
            case Track.BossIntro:
                return _bossIntroFadeInTime;
            case Track.BossTransition:
                return _bossTransitionFadeInTime;
            case Track.BossClear:
                return _bossClearFadeInTime;
            default:
                // 연출 음악에서 이어지면 겹쳐 넘어가고, 처음부터 틀면 천천히 커진다
                bool isFromCinematic = _currentTrack == Track.BossIntro || _currentTrack == Track.BossTransition;
                return isFromCinematic ? _bossLoopCrossfadeTime : _bossFadeInTime;
        }
    }

    // 등장 · 전환 연출이 시작되는지, 연출 음악이 끝나 가는지 보고 보스전 곡을 정한다
    private void UpdateBossTrack()
    {
        if (_boss == null || _isBossCleared)
            return;

        if (_isWaitingIntro)
        {
            if (IsIntroPlaying())
            {
                _isWaitingIntro = false;
                ScheduleBossTrack(Track.BossIntro, _bossIntroOffset);
            }
            else if (Time.unscaledTime >= _introDecideTime)
            {
                _isWaitingIntro = false;
                ScheduleBossTrack(Track.BossPhase1, 0f);
            }

            return;
        }

        if (_isWaitingTransition && _phaseCinematic != null && _phaseCinematic.IsPlaying)
        {
            _isWaitingTransition = false;
            _isBossMusicPaused = false;
            ScheduleBossTrack(Track.BossTransition, _bossTransitionOffset);
            return;
        }

        if (_currentTrack != _bossTrack || Time.unscaledTime < _currentTrackEndTime)
            return;

        if (_bossTrack == Track.BossIntro)
            ScheduleBossTrack(Track.BossPhase1, 0f);
        else if (_bossTrack == Track.BossTransition)
            ScheduleBossTrack(Track.BossPhase2, 0f);
    }

    // offset이 +면 그만큼 늦게 틀고, -면 곡 앞부분을 그만큼 건너뛰고 바로 튼다
    private void ScheduleBossTrack(Track track, float offset)
    {
        _bossTrack = track;
        _bossTrackStartTime = Time.unscaledTime + Mathf.Max(0f, offset);
        _bossTrackSeek = Mathf.Max(0f, -offset);
    }

    private static bool IsIntroPlaying()
    {
        return BossIntroCinematic.Instance != null && BossIntroCinematic.Instance.IsPlaying;
    }

    private void StopCurrent()
    {
        if (_currentTrack == Track.None)
            return;

        float fadeTime = _stopFadeTime;
        if (_currentTrack >= Track.BossIntro)
            fadeTime = _isBossMusicPaused ? _bossPauseFadeTime : _bossFadeOutTime;

        SoundManager.Instance.StopBGM(fadeTime);
        _lastStoppedTrack = _currentTrack;
        _currentTrack = Track.None;
        _canPlayTime = Mathf.Max(_canPlayTime, Time.unscaledTime + fadeTime + RestartMargin);
    }

    private void HandleWaveStarted(WaveStartArea area)
    {
        _isInBattle = true;
    }

    // 정화하면 밤하늘이 걷히는 연출 뒤에 숲소리를 다시 튼다
    private void HandleZoneCleared(WaveStartArea area)
    {
        _isInBattle = false;
        _canPlayTime = Mathf.Max(_canPlayTime, Time.unscaledTime + _resumeDelayAfterClear);
    }

    // 보스가 나오면 등장 연출을 기다린다
    private void HandleBossAppeared(GameObject boss)
    {
        ReleaseBoss();
        _boss = boss;
        _isWaitingIntro = true;
        _introDecideTime = Time.unscaledTime + _bossIntroWaitTime;

        _bossHealth = boss.GetComponentInChildren<BossHealth>();
        if (_bossHealth != null)
        {
            _bossHealth.Phase1Defeated += HandleBossPhase1Defeated;
            _bossHealth.Defeated += HandleBossDying;
        }

        _bossController = boss.GetComponentInChildren<BossController>();
        if (_bossController != null)
            _bossController.Phase2CombatStarted += HandleBossPhase2CombatStarted;

        _phaseCinematic = boss.GetComponentInChildren<BossPhaseCinematic>(true);
        if (_phaseCinematic == null)
            _phaseCinematic = FindAnyObjectByType<BossPhaseCinematic>(FindObjectsInactive.Include);
    }

    private void HandleBossDefeated(GameObject boss)
    {
        ReleaseBoss();
    }

    // 플레이어가 죽어 구역이 되돌려지면 보스가 사라지므로 보스 음악을 끈다
    private void HandleZoneReset()
    {
        ReleaseBoss();
        _isBossCleared = false;
    }

    // 보스가 쓰러지는 순간 처치 음악을 정한다. 처치 알림(OnBossDefeated)은 처치 연출이 끝난 뒤에 온다
    private void HandleBossDying()
    {
        _isBossCleared = true;
        _isBossMusicPaused = false;
        _clearStartTime = Time.unscaledTime + Mathf.Max(0f, _bossClearOffset);
        _clearSeek = Mathf.Max(0f, -_bossClearOffset);
    }

    // 1페이즈가 끝나 쓰러진 동안은 음악을 멈추고 페이즈 전환 연출을 기다린다
    private void HandleBossPhase1Defeated()
    {
        _bossTrack = Track.None;
        _isBossMusicPaused = true;
        _isWaitingTransition = true;
    }

    // 2페이즈 전투를 시작했는데 전환 연출이 없었다면 2페이즈 전투 음악을 바로 튼다
    private void HandleBossPhase2CombatStarted()
    {
        if (!_isWaitingTransition)
            return;

        _isWaitingTransition = false;
        _isBossMusicPaused = false;
        ScheduleBossTrack(Track.BossPhase2, 0f);
    }

    private void ReleaseBoss()
    {
        if (_bossHealth != null)
        {
            _bossHealth.Phase1Defeated -= HandleBossPhase1Defeated;
            _bossHealth.Defeated -= HandleBossDying;
        }

        if (_bossController != null)
            _bossController.Phase2CombatStarted -= HandleBossPhase2CombatStarted;

        _boss = null;
        _bossHealth = null;
        _bossController = null;
        _phaseCinematic = null;
        _bossTrack = Track.None;
        _isWaitingIntro = false;
        _isWaitingTransition = false;
        _isBossMusicPaused = false;
    }

    private void CheckEliteMusic()
    {
        if (Time.unscaledTime < _nextEliteCheckTime)
            return;

        _nextEliteCheckTime = Time.unscaledTime + EliteCheckInterval;
        float eliteVolume = GetEliteMusicVolume();

        if (!_isEliteMusicPlaying && eliteVolume > _eliteStartVolume)
            _isEliteMusicPlaying = true;
        else if (_isEliteMusicPlaying && eliteVolume < _eliteEndVolume)
            _isEliteMusicPlaying = false;
    }

    // 씬에 있는 엘리트 음악 플레이어들의 가장 큰 볼륨 (없으면 0)
    private static float GetEliteMusicVolume()
    {
        float loudest = 0f;
        foreach (EliteBgmPlayer player in FindObjectsByType<EliteBgmPlayer>(FindObjectsSortMode.None))
        {
            foreach (AudioSource source in player.GetComponents<AudioSource>())
            {
                if (source.isPlaying)
                    loudest = Mathf.Max(loudest, source.volume);
            }
        }

        return loudest;
    }

    private void UpdateOwl()
    {
        if (Time.time < _nextOwlTime)
            return;

        ScheduleNextOwl();
        if (CanOwlCall())
            PlayOwl();
    }

    private bool CanOwlCall()
    {
        if (_currentTrack != Track.Forest || _owl == null || _player == null || SoundManager.Instance == null)
            return false;

        return !_player.IsDead;
    }

    private void PlayOwl()
    {
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float distance = Random.Range(_owlDistance.x, _owlDistance.y);
        var offset = new Vector3(Mathf.Cos(angle) * distance, _owlHeight, Mathf.Sin(angle) * distance);
        SoundManager.Instance.Play(_owl, _player.transform.position + offset);
    }

    private void ScheduleNextOwl()
    {
        _nextOwlTime = Time.time + Random.Range(_owlInterval.x, _owlInterval.y);
    }
}
