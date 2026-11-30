using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class BossPatternBase : MonoBehaviour
{
    [Header("패턴 설정 데이터")]
    [SerializeField] private BossPatternDataSO _patternData;

    [Header("빨강 예고 공격: 타격 몇 초 전부터 패링을 받아 줄지")]
    [SerializeField, Min(0f)] private float _parryWindowLeadTime = 0.3f;

    /// <summary>
    /// 보스 패턴 설정값
    /// </summary>
    public BossPatternDataSO PatternData => _patternData;

    /// <summary>
    /// 보스 패턴 실행 중 여부
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// 보스 이동 클래스
    /// </summary>
    protected BossMove BossMove { get; private set; }

    /// <summary>
    /// 보스 애니메이터
    /// </summary>
    protected Animator Animator { get; private set; }

    /// <summary>
    /// 보스 공격 예고 표시 (없으면 null)
    /// </summary>
    protected BossTelegraph Telegraph { get; private set; }

    /// <summary>
    /// 빨강 예고 공격의 패링 창을 여닫는 보스 패링 클래스
    /// </summary>
    private BossParryable _parryable;

    /// <summary>
    /// 무기 예고와 함께 예고음을 내는 보스 공통 효과음 (없으면 null)
    /// </summary>
    private BossSound _bossSound;

    // 지금 패턴이 빨강 예고 공격을 준비 중인지, 그 공격의 패링 창을 열었는지, 강 공격(대시 무적 무시)인지
    private bool _isParryableStrikeActive;
    private bool _isParryWindowOpened;
    private bool _isCurrentStrikeHeavy;

    /// <summary>
    /// 근접 공격이 맞히는 레이어. 부서지는 소품도 보스 공격에 맞으면 힘을 받아 부서진다
    /// </summary>
    private static readonly int MeleeTargetLayerMask = (1 << Layers.Player) | (1 << Layers.Destructible);

    /// <summary>
    /// 근접 공격 피격 판정 결과 버퍼 크기
    /// </summary>
    private const int MeleeHitBufferSize = 16;

    private readonly Collider[] _meleeHitColliders = new Collider[MeleeHitBufferSize];
    private readonly List<IDamageable> _meleeDamagedTargets = new List<IDamageable>();

    /// <summary>
    /// 이 패턴 공격 한 번의 피해량
    /// </summary>
    protected float Damage => (_patternData != null) ? _patternData.Damage : 0f;

    protected virtual void Awake()
    {
        BossMove = GetComponentInParent<BossMove>();
        Animator = GetComponentInParent<Animator>();
        Telegraph = GetComponentInParent<BossTelegraph>();
        _parryable = GetComponentInParent<BossParryable>();
        _bossSound = GetComponentInParent<BossSound>();
    }

    public virtual bool IsConditional => false;

    // 지금 이 패턴을 시작할 수 있는지. false 면 이번 패턴 선택 후보에서 빠지고, 나머지 패턴이 그만큼 더 자주 뽑힌다
    public virtual bool CanStart => true;

    public virtual bool IsTriggerConditionMet()
    {
        return false;
    }

    public virtual void ResetTriggerCondition()
    {
    }

    public IEnumerator Execute()
    {
        IsRunning = true;

        yield return RunPattern();

        IsRunning = false;
        ResetTelegraph();
        CleanUp();
    }

    public void Cancel()
    {
        if (!IsRunning) return;

        IsRunning = false;
        ResetTelegraph();
        CleanUp();
    }

    protected abstract IEnumerator RunPattern();

    protected virtual void CleanUp()
    {
        // TODO : 패턴으로 인해 바뀐 부분 되돌리기
    }

    // 무기 예고와 예고음으로 곧 공격이 나간다고 알린다 (빨강 = 칼날 섬광, 보라 = 검보라 연기). 패링 창은 열지 않는다.
    // withSmoke 면 빨강 예고에도 빨간 연기를 함께 뿜는다. withWarningSound 가 false 면 예고음 없이 무기 예고만 띄운다
    protected void FlashWeapon(BossTelegraphType type, bool isLeftHand = false, bool withSmoke = false, bool withWarningSound = true)
    {
        if (withWarningSound && _bossSound != null)
            _bossSound.PlayAttackWarning(type);

        if (Telegraph == null) return;

        Telegraph.FlashWeapon(type, isLeftHand, withSmoke);
    }

    // 칼에서 빨간 연기만 뿜는다 (칼날 섬광 · 패링 창 없음). 패링할 수 없는 큰 기술의 시작을 알릴 때 쓴다.
    // withWarningSound 면 패링 불가 예고음도 낸다 (양손에 함께 뿜을 때는 한 번만 낸다)
    protected void SmokeWeapon(bool isLeftHand = false, bool withWarningSound = true)
    {
        if (withWarningSound && _bossSound != null)
            _bossSound.PlayAttackWarning(BossTelegraphType.Unparryable);

        if (Telegraph == null) return;

        Telegraph.PlayRedSmoke(isLeftHand);
    }

    // 패턴에만 있는 효과음을 position 에서 한 번 낸다. 큐가 비어 있으면 건너뛴다
    protected static void PlaySound(SoundCue cue, Vector3 position)
    {
        BossSound.Play(cue, position);
    }

    // target 을 따라다니며 효과음을 낸다. target 이 사라지면 반복 소리도 멈춘다 (1회 소리는 끝까지 나므로 필요하면 돌려준 핸들로 멈춘다)
    protected static SoundHandle PlaySoundFollow(SoundCue cue, Transform target)
    {
        return BossSound.Follow(cue, target);
    }

    // 패링할 수 있는 근접 공격을 시작한다. 칼날에 빨강 예고(검붉은 섬광)를 흘리고, 타격 직전에 패링 창을 열 준비를 한다.
    // isHeavy 면 대시 무적으로 피할 수 없는 강 공격이다.
    // flashesWeapon 이 false 면 빨강 예고를 띄우지 않는다 (패턴이 패링 창을 여는 순간 따로 띄울 때)
    protected void BeginParryableStrike(bool isHeavy = false, bool flashesWeapon = true)
    {
        CloseParryWindow();

        _isParryableStrikeActive = true;
        _isCurrentStrikeHeavy = isHeavy;

        if (flashesWeapon)
            FlashWeapon(BossTelegraphType.Parryable);
    }

    // 빨강 예고 공격의 타격까지 남은 시간을 알린다. 남은 시간이 패링 창 길이 안으로 들어오면 패링 창을 연다
    protected void TickParryableStrike(float secondsToImpact)
    {
        if (!_isParryableStrikeActive || _isParryWindowOpened) return;
        if (secondsToImpact > _parryWindowLeadTime) return;

        _isParryWindowOpened = true;

        if (_parryable != null)
            _parryable.OpenParryWindow(_isCurrentStrikeHeavy);
    }

    // 빨강 예고 공격의 타격 순간. 패링 창을 닫고, 그 전에 플레이어가 패링했으면 true 를 돌려준다
    protected bool EndParryableStrike()
    {
        // 패링에 성공하면 BossParryable 이 스스로 창을 닫으므로, 열어 둔 창이 닫혀 있으면 패링당한 것이다
        bool wasParried = _isParryWindowOpened && _parryable != null && !_parryable.IsParryableAttackActive;

        CloseParryWindow();

        return wasParried;
    }

    // center 반경 radius 안의 플레이어와 부서지는 소품에 근접 공격 피해(패턴 피해량, 빨강 예고 공격)를 준다.
    // wasParried 면 패링당한 공격이라 플레이어는 맞히지 않고, 소품만 부순다.
    // isHeavy 면 대시 무적으로 피할 수 없다
    protected void DealMeleeDamage(Vector3 center, float radius, bool isHeavy, bool wasParried)
    {
        DealMeleeDamage(center, radius, Damage, isHeavy, wasParried, true);
    }

    // 피해량과 패링 가능 여부를 직접 정하는 근접 공격 (한 패턴 안에서 타격마다 피해가 다를 때)
    protected void DealMeleeDamage(Vector3 center, float radius, float damage, bool isHeavy, bool wasParried,
        bool isParryable)
    {
        Transform bossTransform = BossMove.transform;

        int hitCount = Physics.OverlapSphereNonAlloc(
            center,
            radius,
            _meleeHitColliders,
            MeleeTargetLayerMask,
            QueryTriggerInteraction.Ignore
        );

        _meleeDamagedTargets.Clear();

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _meleeHitColliders[i];

            if (wasParried && hit.gameObject.layer == Layers.Player) continue;

            IDamageable damageable = hit.GetComponentInParent<IDamageable>();

            if (damageable == null || _meleeDamagedTargets.Contains(damageable)) continue;

            _meleeDamagedTargets.Add(damageable);

            // 보스에서 맞은 대상 쪽으로 미는 방향. 소품은 이 방향으로 날아간다
            Vector3 hitPoint = hit.bounds.center;
            Vector3 hitDirection = hitPoint - bossTransform.position;
            hitDirection.y = 0f;
            hitDirection = (hitDirection.sqrMagnitude > Mathf.Epsilon) ? hitDirection.normalized : bossTransform.forward;

            damageable.TakeDamage(new DamageInfo(
                damage,
                hitPoint,
                hitDirection,
                false,
                isHeavy,
                isParryable: isParryable
            ));
        }
    }

    // stateHash 상태가 timing(정규화 시간)에 닿기까지 남은 시간(초)을 구한다.
    // 그 상태로 넘어가는 중이면 다음 상태 기준으로 구하고, 아직 그 상태가 아니면 false
    protected bool TryGetSecondsToTiming(int stateHash, float timing, out float seconds)
    {
        AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);

        if (Animator.IsInTransition(0))
        {
            AnimatorStateInfo nextStateInfo = Animator.GetNextAnimatorStateInfo(0);

            if (nextStateInfo.shortNameHash == stateHash)
                stateInfo = nextStateInfo;
        }

        if (stateInfo.shortNameHash != stateHash)
        {
            seconds = 0f;
            return false;
        }

        seconds = (timing - stateInfo.normalizedTime) * stateInfo.length;
        return true;
    }

    // 패턴이 끝나거나 끊기면 열어 둔 패링 창을 닫고 남은 무기 예고를 멈춘다
    private void ResetTelegraph()
    {
        CloseParryWindow();

        if (Telegraph != null)
            Telegraph.StopAll();
    }

    private void CloseParryWindow()
    {
        if (_isParryWindowOpened && _parryable != null)
            _parryable.CloseParryWindow();

        _isParryableStrikeActive = false;
        _isParryWindowOpened = false;
        _isCurrentStrikeHeavy = false;
    }
}
