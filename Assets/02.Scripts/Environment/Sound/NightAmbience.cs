using UnityEngine;

// 한밤중 숲의 바탕 소리. 고요한 밤하늘일 때 몽환적인 숲소리(BGM_NightForest, 2분 반복)를 깔고,
// 가끔 먼 곳에서 부엉이가 운다 (울음 3가지 중 무작위, SoundCue가 고른다).
// - 숲소리는 SoundManager.PlayBGM으로 반복 재생한다 (큐의 Loop가 켜져 있어야 한다)
// - 전투가 시작되면(웨이브 시작, 핏빛 밤) 숲소리를 줄여 끄고, 구역을 정화해 다시 밤하늘로 돌아오면 다시 튼다.
//   플레이어가 죽어 구역을 다시 시작해도 정화할 때까지는 틀지 않는다
// - 엘리트 전투 음악(EliteBgmPlayer, 엘리트 담당 코드)이 들리는 동안에도 끈다. 엘리트 코드는 고치지 않고 AudioSource 볼륨만 읽는다
// - 부엉이는 숲소리가 나올 때만, 플레이어 주변 아무 방향 먼 곳(기본 25~40m) 높은 곳에서 3D로 운다
// 핏빛 밤(전투 구역)에 쓸 소리는 따로 정한다.
public class NightAmbience : MonoBehaviour
{
    // 엘리트 음악을 확인하는 간격 (초). 매 프레임 씬을 뒤지지 않게
    private const float EliteCheckInterval = 0.25f;

    // 줄여 끄는 중에 다시 틀면 SoundManager가 같은 곡으로 보고 무시하므로, 다 꺼진 뒤 이만큼 더 기다렸다 튼다 (초)
    private const float RestartMargin = 0.1f;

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

    [Tooltip("씬을 나갈 때 숲소리가 줄어드는 시간 (초)")]
    [SerializeField, Min(0f)] private float _fadeOutTime = 1.5f;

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
    private bool _isInBattle;
    private bool _isEliteMusicPlaying;
    private bool _isForestPlaying;
    private bool _hasStarted;
    private float _canPlayTime;
    private float _nextEliteCheckTime;
    private float _nextOwlTime;

    private void Awake()
    {
        if (_player == null)
            _player = FindAnyObjectByType<PlayerHealth>();

        _waveStartAreas = FindObjectsByType<WaveStartArea>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (WaveStartArea area in _waveStartAreas)
        {
            area.WaveStartRequested += HandleWaveStarted;
            area.ZoneCleared += HandleZoneCleared;
        }
    }

    private void OnDisable()
    {
        foreach (WaveStartArea area in _waveStartAreas)
        {
            if (area == null)
                continue;

            area.WaveStartRequested -= HandleWaveStarted;
            area.ZoneCleared -= HandleZoneCleared;
        }
    }

    private void Start()
    {
        _hasStarted = true;
        ScheduleNextOwl();
        UpdateForest(_fadeInTime);
    }

    // SoundManager는 씬을 넘어 남으므로, 이 씬을 나갈 때 숲소리를 줄여 끈다
    private void OnDestroy()
    {
        if (_isForestPlaying && SoundManager.Instance != null)
            SoundManager.Instance.StopBGM(_fadeOutTime);
    }

    private void Update()
    {
        CheckEliteMusic();
        UpdateForest(_resumeFadeTime);
        UpdateOwl();
    }

    // ---------------- 숲소리 ----------------

    private bool ShouldPlayForest => !_isInBattle && !_isEliteMusicPlaying;

    // 틀어야 하는데 꺼져 있으면 틀고, 꺼야 하는데 나오고 있으면 줄여 끈다
    private void UpdateForest(float playFadeTime)
    {
        if (!_hasStarted || _forestLoop == null || SoundManager.Instance == null)
            return;

        bool shouldPlay = ShouldPlayForest;
        if (shouldPlay == _isForestPlaying)
            return;

        if (shouldPlay)
        {
            if (Time.unscaledTime < _canPlayTime)
                return;

            SoundManager.Instance.PlayBGM(_forestLoop, playFadeTime);
            _isForestPlaying = true;
            ScheduleNextOwl();
            return;
        }

        SoundManager.Instance.StopBGM(_stopFadeTime);
        _isForestPlaying = false;
        _canPlayTime = Mathf.Max(_canPlayTime, Time.unscaledTime + _stopFadeTime + RestartMargin);
    }

    private void HandleWaveStarted(WaveStartArea area)
    {
        _isInBattle = true;
    }

    // 정화하면 밤하늘이 걷히는 연출 뒤에 다시 튼다
    private void HandleZoneCleared(WaveStartArea area)
    {
        _isInBattle = false;
        _canPlayTime = Mathf.Max(_canPlayTime, Time.unscaledTime + _resumeDelayAfterClear);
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
        if (!_isForestPlaying || _owl == null || _player == null || SoundManager.Instance == null)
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
