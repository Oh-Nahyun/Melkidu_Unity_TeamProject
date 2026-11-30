using System.Collections;
using UnityEngine;

public class BossStealthSlamPattern : BossPatternBase
{
    [Header("은신 동작 시작 후 모습이 사라지기까지의 시간")]
    [SerializeField, Min(0f)] private float _vanishDelay = 1f;

    [Header("사라지는 효과음을 모습이 사라지기 몇 초 전에 낼지. 천천히 커지는 소리라 가장 큰 부분(0.6~0.8초)이 사라지는 순간에 오게 한다")]
    [SerializeField, Min(0f)] private float _vanishSoundLeadTime = 0.6f;

    [Header("모습이 사라진 뒤 다시 나타나기까지의 시간")]
    [SerializeField, Min(0f)] private float _hiddenDuration = 1f;

    [Header("다시 나타나는 위치와 플레이어 사이의 거리")]
    [SerializeField, Min(0f)] private float _appearDistance = 6f;

    [Header("다시 나타나는 방향의 범위 (도). 플레이어가 바라보는 방향을 가운데로 둔다")]
    [SerializeField, Range(0f, 360f)] private float _appearArcAngle = 180f;

    [Header("내려찍기 준비 동작에서 돌진으로 넘어가는 시점")]
    [SerializeField, Range(0f, 1f)] private float _slamStartEndTiming = 0.9f;

    [Header("내려찍기 돌진을 멈추는 플레이어와의 거리")]
    [SerializeField, Min(0f)] private float _slamStopDistance = 1.5f;

    [Header("한 단계를 기다리는 최대 시간")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    [Header("플레이어에게 날아올 때의 돌진 연출 : 연기·불씨·뒤쪽 바람 선·까마귀 깃털, 잔상, 모션 블러 (비워두면 없음, 예: VFX_BossRushSmoke)")]
    [SerializeField] private ParticleSystem _rushEffectPrefab;

    [Header("돌진 VFX 를 붙이는 보스 기준 위치")]
    [SerializeField] private Vector3 _rushEffectOffset = new Vector3(0f, 1f, 0f);

    [Header("강 공격 여부 : 대시 무적으로 피할 수 없다")]
    [SerializeField] private bool _isHeavyAttack = true;

    [Header("내려찍기 피격 판정 중심의 보스 앞쪽 거리와 높이, 반지름 (m)")]
    [SerializeField, Min(0f)] private float _hitForwardDistance = 1f;

    [SerializeField, Min(0f)] private float _hitHeight = 0.5f;
    [SerializeField, Min(0f)] private float _hitRadius = 1.5f;

    [Header("효과음 : 플레이어에게 날아드는 소리, 내려찍으며 착지 (비워두면 없음. 사라지기·나타나기는 BossSound 가 낸다)")]
    [SerializeField] private SoundCue _stealthSlamDiveCue;

    [SerializeField] private SoundCue _heavyLandingCue;

    [Header("효과음 : 검을 휘둘러 내려찍는 소리와, 도착 몇 초 전에 낼지 (소리의 가장 큰 부분이 도착 순간에 맞도록)")]
    [SerializeField] private SoundCue _slamSwingCue;

    [SerializeField, Min(0f)] private float _slamSwingLeadTime = 0.18f;

    // 이번 내려찍기에서 휘두르는 소리를 냈는지
    private bool _hasPlayedSlamSwing;

    /// <summary>
    /// 보스에 붙여 둔 돌진 연출
    /// </summary>
    private BossRushVfx _rushVfx;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseStealthHash = Animator.StringToHash("UseStealth");

    private static readonly int UseStealthSlamHash = Animator.StringToHash("UseStealthSlam");
    private static readonly int IsSlammingHash = Animator.StringToHash("IsSlamming");
    private static readonly int StealthSlamStartStateHash = Animator.StringToHash("StealthSlamStart");
    private static readonly int StealthSlamEndStateHash = Animator.StringToHash("StealthSlamEnd");

    /// <summary>
    /// 은신 중 무적 처리를 위한 보스 체력 클래스
    /// </summary>
    private BossHealth _bossHealth;

    // 사라지는 효과음을 내는 보스 공통 효과음 (없으면 소리 없이 사라진다)
    private BossSound _stealthSound;

    protected override void Awake()
    {
        base.Awake();
        _bossHealth = GetComponentInParent<BossHealth>();
        _stealthSound = GetComponentInParent<BossSound>();

        if (_rushEffectPrefab != null && BossMove != null)
        {
            ParticleSystem rushEffect = Instantiate(_rushEffectPrefab, BossMove.transform);
            rushEffect.transform.localPosition = _rushEffectOffset;
            rushEffect.transform.localRotation = Quaternion.identity;
            rushEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // BossRushVfx 가 없는 파티클 프리팹을 넣으면 기본값(잔상 없음, 모션 블러 켬)으로 붙여 쓴다
            if (!rushEffect.TryGetComponent(out _rushVfx))
                _rushVfx = rushEffect.gameObject.AddComponent<BossRushVfx>();

            _rushVfx.Bind(BossMove.transform);
        }
    }

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        // 1. 은신 : 은신 동작을 보여 준 뒤 사라져서, 플레이어와 떨어진 곳으로 이동.
        // 사라지는 소리는 사라지기 조금 전에 미리 낸다
        Animator.SetTrigger(UseStealthHash);
        float soundDelay = Mathf.Max(0f, _vanishDelay - _vanishSoundLeadTime);
        yield return new WaitForSeconds(soundDelay);

        if (_stealthSound != null)
            _stealthSound.PlayStealthVanish(BossMove.transform.position);

        yield return new WaitForSeconds(_vanishDelay - soundDelay);
        BossMove.EnterStealth(_appearDistance, _appearArcAngle);
        SetInvulnerable(true);
        yield return new WaitForSeconds(_hiddenDuration);

        // 2. 등장 : 은신을 풀고 내려찍기 준비 동작 시작
        BossMove.ExitStealth();
        SetInvulnerable(false);
        Animator.SetTrigger(UseStealthSlamHash);

        // 빨강 예고 : 다시 나타나며 칼날에 검붉은 섬광을 흘려 패링할 수 있는 공격임을 알린다. 도착 직전에 패링 창을 연다
        BeginParryableStrike(_isHeavyAttack);

        yield return WaitForStateProgress(StealthSlamStartStateHash, _slamStartEndTiming);

        // 3. 내려찍기 : 플레이어 앞까지 돌진하고, 도착하기 직전에 패링 창을 연다
        Animator.SetBool(IsSlammingHash, true);
        PlayRushEffect(true);
        PlaySoundFollow(_stealthSlamDiveCue, BossMove.transform);
        _hasPlayedSlamSwing = false;
        yield return SlamToPlayer();
        PlayRushEffect(false);
        PlaySlamSwing();
        PlaySound(_heavyLandingCue, BossMove.transform.position);

        // 패링당해도 내려찍기는 그대로 땅에 닿는다. 패링한 플레이어만 피해를 받지 않는다
        bool wasParried = EndParryableStrike();
        DealMeleeDamage(GetHitCenter(BossMove.transform), _hitRadius, _isHeavyAttack, wasParried);
        Animator.SetBool(IsSlammingHash, false);

        // 4. 착지 : 착지 동작이 끝나 Idle로 넘어갈 때까지 대기
        yield return WaitUntilCurrentState(StealthSlamEndStateHash);
        yield return WaitWhileState(StealthSlamEndStateHash);
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseStealthHash);
        Animator.ResetTrigger(UseStealthSlamHash);
        Animator.SetBool(IsSlammingHash, false);

        BossMove.Stop();
        SetInvulnerable(false);
        PlayRushEffect(false);
    }

    // 날아오는 동안만 연출을 켜고, 도착하면 연기·깃털·잔상을 바로 지운다
    private void PlayRushEffect(bool isPlaying)
    {
        if (_rushVfx == null) return;

        if (isPlaying)
        {
            _rushVfx.Play();
            return;
        }

        _rushVfx.Stop();
    }

    private void SetInvulnerable(bool isInvulnerable)
    {
        if (_bossHealth == null) return;

        _bossHealth.SetInvulnerable(isInvulnerable);
    }

    // 플레이어 앞까지 돌진한다. 도착까지 남은 시간이 패링 창 길이 안으로 들어오면 패링 창을 열고,
    // 휘두르는 소리 앞당김 시간 안으로 들어오면 휘두르는 소리를 낸다
    private IEnumerator SlamToPlayer()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!BossMove.Dash(_slamStopDistance) && Time.time < timeoutTime)
        {
            float secondsToArrive = GetSecondsToArrive();
            TickParryableStrike(secondsToArrive);

            if (secondsToArrive <= _slamSwingLeadTime)
                PlaySlamSwing();

            yield return null;
        }
    }

    // 이번 내려찍기에서 휘두르는 소리를 한 번만 낸다 (돌진이 짧아 앞당겨 내지 못했으면 도착할 때 낸다)
    private void PlaySlamSwing()
    {
        if (_hasPlayedSlamSwing) return;

        _hasPlayedSlamSwing = true;
        PlaySound(_slamSwingCue, BossMove.transform.position);
    }

    private float GetSecondsToArrive()
    {
        if (BossMove.DashSpeed <= 0f) return 0f;

        return Mathf.Max(0f, BossMove.DistanceToPlayer - _slamStopDistance) / BossMove.DashSpeed;
    }

    private Vector3 GetHitCenter(Transform bossTransform)
    {
        return bossTransform.position + Vector3.up * _hitHeight + bossTransform.forward * _hitForwardDistance;
    }

    private void OnDrawGizmosSelected()
    {
        Transform bossTransform = (BossMove != null) ? BossMove.transform : transform;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(GetHitCenter(bossTransform), _hitRadius);
    }

    /// <summary>
    /// 해당 상태가 endTiming만큼 재생될 때까지 플레이어를 바라보며 기다린다
    /// </summary>
    private IEnumerator WaitForStateProgress(int stateHash, float endTiming)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Time.time < timeoutTime)
        {
            BossMove.LookAtPlayer();

            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);
            bool isTargetState = stateInfo.shortNameHash == stateHash && !Animator.IsInTransition(0);

            if (isTargetState && stateInfo.normalizedTime >= endTiming) yield break;

            yield return null;
        }
    }

    private IEnumerator WaitUntilCurrentState(int stateHash)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash != stateHash && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    private IEnumerator WaitWhileState(int stateHash)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash
               && !Animator.IsInTransition(0)
               && Time.time < timeoutTime)
        {
            yield return null;
        }
    }
}