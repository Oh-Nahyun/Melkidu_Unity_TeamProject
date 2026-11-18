using UnityEngine;

// 플레이어·적이 알려 주는 사건을 받아 어느 반응(FeedbackPreset)을 낼지 정한다 (「게임 필 · 사운드 세부 기획서」 2장 강도 표).
// 받는 사건 (11/18 플레이어 담당과 합의, 이벤트 이름은 아직 정해지지 않음):
// - 플레이어: 패링 성공 · 가드로 막음 · 가드 깨짐 · 피격
// - 적: 그로기 진입 (일반 몹 = 2단계, 엘리트 · 보스 = 3단계)
// 연결된 것: 엘리트 · 보스 그로기 진입 (GroggyBroadcaster.GroggyEntered, 프리팹에 GroggyBroadcaster가 붙은 적만 알린다)
// 아직: 플레이어 사건 4종 · 일반 몹 그로기. 이벤트가 생기면 OnEnable/OnDisable에서 구독하고 아래 Handle 함수로 넘긴다.
// 그로기 중 쌍검 타격은 따로 연출하지 않는다 (1단계, 플레이어 쪽 베기 이펙트로 충분).
public class GameFeelBinder : MonoBehaviour
{
    // 그로기에 들어간 적의 종류. 일반 몹은 패링 포인트가 1개라 패링이 곧 그로기다
    public enum EnemyRank
    {
        Normal,
        Elite,
        Boss
    }

    [SerializeField] private GameFeelDirector _director;

    [Header("1단계")]
    [Tooltip("가드로 막음: 작고 어두운 불꽃, 둔한 막기 소리")]
    [SerializeField] private FeedbackPreset _guard;

    [Header("2단계")]
    [Tooltip("패링 성공 (그로기 아님, 붉은 공격 포함): 금빛 불꽃, 맑은 금속음")]
    [SerializeField] private FeedbackPreset _parry;

    [Tooltip("일반 몹 그로기 진입: 금빛 불꽃, 금속음")]
    [SerializeField] private FeedbackPreset _normalGroggy;

    [Tooltip("가드 깨짐: 1단계와 2단계 사이 (스테미나 바 흔들림은 HUD 쪽)")]
    [SerializeField] private FeedbackPreset _guardBreak;

    [Header("3단계")]
    [Tooltip("엘리트 · 보스 그로기 진입: 0.3~0.5초 화면 전체 정지 + 주변 어둡게 + 큰 금빛 섬광")]
    [SerializeField] private FeedbackPreset _bossGroggy;

    [Header("피격")]
    [Tooltip("일반 공격에 맞음: 화면 테두리 붉게(HUD), 피 파편")]
    [SerializeField] private FeedbackPreset _hit;

    [Tooltip("붉은 공격에 맞음: 화면 전체 붉게 0.5초, 흔들림 약")]
    [SerializeField] private FeedbackPreset _redHit;

    private void Awake()
    {
        if (_director == null)
            _director = GetComponent<GameFeelDirector>();
    }

    private void OnEnable()
    {
        GroggyBroadcaster.GroggyEntered += HandleGroggyBroadcast;
    }

    private void OnDisable()
    {
        GroggyBroadcaster.GroggyEntered -= HandleGroggyBroadcast;
    }

    // ---------------- 플레이어 사건 ----------------

    // 패링 성공. 그로기 진입은 적 쪽 사건(HandleEnemyGroggy)에서 따로 받으므로, 여기서는 2단계만 낸다
    public void HandlePlayerParry(Vector3 contactPoint)
    {
        Play(_parry, contactPoint);
    }

    public void HandlePlayerGuard(Vector3 contactPoint)
    {
        Play(_guard, contactPoint);
    }

    public void HandlePlayerGuardBreak(Vector3 contactPoint)
    {
        Play(_guardBreak, contactPoint);
    }

    // isRedAttack: 붉은 공격(패링 가능 공격)이었는지. 지금은 DamageInfo.IsParryable
    public void HandlePlayerHit(Vector3 hitPoint, bool isRedAttack)
    {
        Play(isRedAttack ? _redHit : _hit, hitPoint);
    }

    // ---------------- 적 사건 ----------------

    // 적이 그로기에 들어갔다 (ParryStack.GroggyChanged(true))
    public void HandleEnemyGroggy(Vector3 enemyPosition, EnemyRank rank)
    {
        Play(rank == EnemyRank.Normal ? _normalGroggy : _bossGroggy, enemyPosition);
    }

    // 엘리트 · 보스 그로기 진입 알림
    private void HandleGroggyBroadcast(GroggyBroadcaster source)
    {
        EnemyRank rank = source.Type == GroggyBroadcastType.Boss ? EnemyRank.Boss : EnemyRank.Elite;
        HandleEnemyGroggy(source.transform.position, rank);
    }

    private void Play(FeedbackPreset preset, Vector3 position)
    {
        if (_director != null)
            _director.Play(preset, position);
    }
}
