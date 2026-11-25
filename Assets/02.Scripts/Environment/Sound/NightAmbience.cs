using UnityEngine;

// 스테이지의 배경 음악. 고요한 밤하늘일 때는 몽환적인 숲소리(BGM_NightForest, 2분 반복)를 깔고 가끔 먼 곳에서 부엉이가 울며,
// 보스전에서는 보스 전투 음악(Boss_BGM_Original_2, 보스 담당이 만든 곡)을 튼다. 모두 SoundManager.PlayBGM으로 반복 재생한다 (큐의 Loop가 켜져 있어야 한다).
// - 전투가 시작되면(웨이브 시작, 핏빛 밤) 숲소리를 줄여 끄고, 구역을 정화해 다시 밤하늘로 돌아오면 다시 튼다.
//   플레이어가 죽어 구역을 다시 시작해도 정화할 때까지는 틀지 않는다
// - 엘리트 전투 음악(EliteBgmPlayer, 엘리트 담당 코드)이 들리는 동안에도 끈다. 엘리트 코드는 고치지 않고 AudioSource 볼륨만 읽는다
// - 보스 음악: 보스가 나타나면(BattleZone.OnBossAppeared) 첫 등장 연출(BossIntroCinematic)이 끝난 뒤 시작한다.
//   1페이즈가 끝나 보스가 쓰러지면(BossHealth.Phase1Defeated) 잠깐 멈추고, 일어나 2페이즈 전투를 시작하면(BossController.Phase2CombatStarted) 다시 튼다.
//   보스를 처치하면 줄여 끄고 정화 뒤 숲소리로 돌아간다. 플레이어가 죽어 구역이 되돌려지면(OnZoneReset) 끄고, 다시 나타나면 다시 튼다
//   보스 코드는 고치지 않고 BattleZone 이벤트와 연출 재생 여부만 읽는다
// - 부엉이는 숲소리가 나올 때만, 플레이어 주변 아무 방향 먼 곳(기본 25~40m) 높은 곳에서 3D로 운다
// 핏빛 밤(잡몹 전투 구역)에 쓸 소리는 따로 정한다.
public class NightAmbience : MonoBehaviour
{
    // 엘리트 음악을 확인하는 간격 (초). 매 프레임 씬을 뒤지지 않게
    private const float EliteCheckInterval = 0.25f;

    // 줄여 끄는 중에 같은 곡을 다시 틀면 SoundManager가 같은 곡으로 보고 무시하므로, 다 꺼진 뒤 이만큼 더 기다렸다 튼다 (초)
    private const float RestartMargin = 0.1f;

    // 보스가 나타난 뒤 이만큼 기다렸다 보스 음악을 정한다 (초, 실제 시간). 등장 연출이 다음 프레임에 시작돼도 그 전에 음악이 새지 않게
    private const float BossMusicDelay = 0.5f;

    private enum Track
    {
        None,
        Forest,
        Boss,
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

    [Header("보스 음악")]
    [Tooltip("보스전에 반복되는 음악 (Loop가 켜진 큐). 비워 두면 보스전에는 음악 없이 둔다")]
    [SerializeField] private SoundCue _bossMusic;

    [Tooltip("보스 음악이 커지는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossFadeInTime = 1.5f;

    [Tooltip("보스를 처치하거나 구역이 되돌려질 때 보스 음악이 줄어드는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossFadeOutTime = 3f;

    [Tooltip("1페이즈가 끝나 보스 음악을 잠깐 멈출 때 줄어드는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossPauseFadeTime = 1f;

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
    private bool _isBossMusicPaused;
    private float _bossAppearTime;
    private Track _currentTrack;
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
        UpdateMusic(_resumeFadeTime);
        UpdateOwl();
    }

    // ---------------- 음악 ----------------

    // 지금 나와야 할 곡: 보스전(등장 연출 뒤) > 고요한 밤하늘의 숲소리 > 없음
    private Track GetWantedTrack()
    {
        bool isBossReady = _boss != null && Time.unscaledTime >= _bossAppearTime + BossMusicDelay;
        if (isBossReady && _bossMusic != null && !_isBossMusicPaused && !IsBossIntroPlaying())
            return Track.Boss;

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

            case Track.Boss:
                // 꺼진 상태에서 같은 곡을 다시 틀 때만 다 꺼지기를 기다린다. 다른 곡에서는 바로 섞어 바꾼다
                if (_currentTrack == Track.None && Time.unscaledTime < _canPlayTime)
                    return;

                SoundManager.Instance.PlayBGM(_bossMusic, _bossFadeInTime);
                _currentTrack = Track.Boss;
                break;
        }
    }

    private void StopCurrent()
    {
        if (_currentTrack == Track.None)
            return;

        float fadeTime = _stopFadeTime;
        if (_currentTrack == Track.Boss)
            fadeTime = _isBossMusicPaused ? _bossPauseFadeTime : _bossFadeOutTime;

        SoundManager.Instance.StopBGM(fadeTime);
        _currentTrack = Track.None;
        _canPlayTime = Mathf.Max(_canPlayTime, Time.unscaledTime + fadeTime + RestartMargin);
    }

    private static bool IsBossIntroPlaying()
    {
        return BossIntroCinematic.Instance != null && BossIntroCinematic.Instance.IsPlaying;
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

    private void HandleBossAppeared(GameObject boss)
    {
        ReleaseBoss();
        _boss = boss;
        _bossAppearTime = Time.unscaledTime;

        _bossHealth = boss.GetComponentInChildren<BossHealth>();
        if (_bossHealth != null)
            _bossHealth.Phase1Defeated += HandleBossPhase1Defeated;

        _bossController = boss.GetComponentInChildren<BossController>();
        if (_bossController != null)
            _bossController.Phase2CombatStarted += HandleBossPhase2CombatStarted;
    }

    private void HandleBossDefeated(GameObject boss)
    {
        ReleaseBoss();
    }

    // 플레이어가 죽어 구역이 되돌려지면 보스가 사라지므로 보스 음악을 끈다. 다시 들어가 보스가 나타나면 다시 튼다
    private void HandleZoneReset()
    {
        ReleaseBoss();
    }

    // 1페이즈가 끝나 쓰러진 동안은 음악을 멈춘다
    private void HandleBossPhase1Defeated()
    {
        _isBossMusicPaused = true;
    }

    // 일어나 2페이즈 전투를 시작하면 다시 튼다 (처음부터)
    private void HandleBossPhase2CombatStarted()
    {
        _isBossMusicPaused = false;
    }

    private void ReleaseBoss()
    {
        if (_bossHealth != null)
            _bossHealth.Phase1Defeated -= HandleBossPhase1Defeated;

        if (_bossController != null)
            _bossController.Phase2CombatStarted -= HandleBossPhase2CombatStarted;

        _boss = null;
        _bossHealth = null;
        _bossController = null;
        _isBossMusicPaused = false;
    }

    // ---------------- 엘리트 음악 ----------------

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

    // ---------------- 부엉이 ----------------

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
