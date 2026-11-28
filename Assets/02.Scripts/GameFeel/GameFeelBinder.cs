using UnityEngine;

// 플레이어·적이 알려 주는 사건을 받아 화면 전체 연출(FeedbackPreset)을 낸다
public class GameFeelBinder : MonoBehaviour
{
    [SerializeField] private GameFeelDirector _director;

    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField] private PlayerHealth _playerHealth;

    [Header("3단계")]
    [Tooltip("엘리트 그로기 진입: 0.3~0.5초 화면 전체 정지 + 주변 어둡게 + 큰 금빛 섬광")]
    [SerializeField] private FeedbackPreset _eliteGroggy;

    [Tooltip("보스 그로기 진입. 비우면 엘리트 반응을 쓴다")]
    [SerializeField] private FeedbackPreset _bossGroggy;

    [Header("피격")]
    [Tooltip("일반 공격에 맞음. 화면 테두리 붉게는 HUD가 내므로 보통 비워 둔다")]
    [SerializeField] private FeedbackPreset _hit;

    [Tooltip("붉은 공격(패링 가능 공격)에 맞음: 화면 전체 붉게 0.5초, 흔들림 약")]
    [SerializeField] private FeedbackPreset _redHit;

    [Header("확인용")]
    [Tooltip("사건을 받을 때마다 Console에 남긴다. 연출이 가끔 안 나오는 원인을 찾을 때 켠다")]
    [SerializeField] private bool _logEvents = true;

    private PlayerParry _playerParry;

    // 이번 프레임에 받은 공격
    private bool _hasPendingHit;
    private bool _wasGuarded;
    private DamageInfo _pendingHit;

    private void Awake()
    {
        if (_director == null)
            _director = GetComponent<GameFeelDirector>();

        if (_playerHealth == null)
            _playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (_playerHealth != null)
            _playerParry = _playerHealth.GetComponent<PlayerParry>();
    }

    private void OnEnable()
    {
        GroggyBroadcaster.GroggyEntered += HandleGroggyEntered;

        if (_playerHealth != null)
            _playerHealth.DamageReceivedEvent += HandleDamageReceived;

        if (_playerParry != null)
            _playerParry.GuardHitEvent += HandleGuardHit;
    }

    private void OnDisable()
    {
        GroggyBroadcaster.GroggyEntered -= HandleGroggyEntered;

        if (_playerHealth != null)
            _playerHealth.DamageReceivedEvent -= HandleDamageReceived;

        if (_playerParry != null)
            _playerParry.GuardHitEvent -= HandleGuardHit;

        _hasPendingHit = false;
        _wasGuarded = false;
    }

    private void LateUpdate()
    {
        if (!_hasPendingHit)
        {
            _wasGuarded = false;
            return;
        }

        if (!_wasGuarded)
        {
            Log($"피격: {(_pendingHit.IsParryable ? "붉은 공격" : "일반 공격")}, 피해 {_pendingHit.Damage:0}", this);
            Play(_pendingHit.IsParryable ? _redHit : _hit, _pendingHit.HitPoint);
        }

        _hasPendingHit = false;
        _wasGuarded = false;
    }

    private void HandleGroggyEntered(GroggyBroadcaster source)
    {
        FeedbackPreset preset = source.Type == GroggyBroadcastType.Boss && _bossGroggy != null ? _bossGroggy : _eliteGroggy;
        Log($"그로기 진입 알림: {source.DisplayName} ({source.Type}) → {(preset != null ? preset.name : "반응 설정 없음")}", source);
        Play(preset, source.transform.position);
    }

    private void HandleDamageReceived(DamageInfo damageInfo)
    {
        _pendingHit = damageInfo;
        _hasPendingHit = true;
    }

    private void HandleGuardHit(Vector3 toAttacker)
    {
        _wasGuarded = true;
    }

    private void Play(FeedbackPreset preset, Vector3 position)
    {
        if (_director == null || preset == null)
            return;

        bool played = _director.Play(preset, position);
        if (!played)
            Log($"{preset.name}: 더 높은 우선순위 연출이 진행 중이라 화면 연출을 건너뜀", this);
    }

    private void Log(string message, Object context)
    {
        if (_logEvents)
            Debug.Log($"[GameFeel] {message} (실제 시간 {Time.unscaledTime:0.00}, 게임 속도 {Time.timeScale:0.##})", context);
    }
}
