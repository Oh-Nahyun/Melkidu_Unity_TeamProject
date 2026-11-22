using System.Collections;
using UnityEngine;

public class BossStealthSlamPattern : BossPatternBase
{
    [Header("은신 동작 시작 후 모습이 사라지기까지의 시간")]
    [SerializeField, Min(0f)] private float _vanishDelay = 1f;

    [Header("모습이 사라진 뒤 다시 나타나기까지의 시간")]
    [SerializeField, Min(0f)] private float _hiddenDuration = 1f;

    [Header("다시 나타나는 위치와 플레이어 사이의 거리")]
    [SerializeField, Min(0f)] private float _appearDistance = 6f;

    [Header("내려찍기 준비 동작에서 돌진으로 넘어가는 시점")]
    [SerializeField, Range(0f, 1f)] private float _slamStartEndTiming = 0.9f;

    [Header("내려찍기 돌진을 멈추는 플레이어와의 거리")]
    [SerializeField, Min(0f)] private float _slamStopDistance = 1.5f;

    [Header("한 단계를 기다리는 최대 시간")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    [Header("플레이어에게 날아올 때 바람을 가르는 VFX (비워두면 없음. Local 시뮬레이션, 보스 앞쪽 = +Z)")]
    [SerializeField] private ParticleSystem _rushEffectPrefab;

    [Header("바람 VFX 를 붙이는 보스 기준 위치")]
    [SerializeField] private Vector3 _rushEffectOffset = new Vector3(0f, 1f, 0f);

    [Header("효과음 : 플레이어에게 날아드는 소리, 내려찍으며 착지 (사라지기·나타나기는 BossSound 가 낸다)")]
    [SerializeField] private SoundCue _stealthSlamDiveCue;

    [SerializeField] private SoundCue _heavyLandingCue;

    /// <summary>
    /// 보스에 붙여 둔 바람 VFX
    /// </summary>
    private ParticleSystem _rushEffect;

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

    protected override void Awake()
    {
        base.Awake();
        _bossHealth = GetComponentInParent<BossHealth>();

        if (_rushEffectPrefab != null && BossMove != null)
        {
            _rushEffect = Instantiate(_rushEffectPrefab, BossMove.transform);
            _rushEffect.transform.localPosition = _rushEffectOffset;
            _rushEffect.transform.localRotation = Quaternion.identity;
            _rushEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        // 1. 은신 : 은신 동작을 보여 준 뒤 사라져서, 플레이어와 떨어진 곳으로 이동
        Animator.SetTrigger(UseStealthHash);
        yield return new WaitForSeconds(_vanishDelay);
        BossMove.EnterStealth(_appearDistance);
        SetInvulnerable(true);
        yield return new WaitForSeconds(_hiddenDuration);

        // 2. 등장 : 은신을 풀고 내려찍기 준비 동작 시작
        BossMove.ExitStealth();
        SetInvulnerable(false);
        Animator.SetTrigger(UseStealthSlamHash);

        // 보라 예고 : 다시 나타나며 검에 검보라 연기를 감아, 패링할 수 없는 공격임을 알린다
        FlashWeapon(BossTelegraphType.Unparryable);

        yield return WaitForStateProgress(StealthSlamStartStateHash, _slamStartEndTiming);

        // 3. 내려찍기 : 플레이어 앞까지 돌진
        Animator.SetBool(IsSlammingHash, true);
        PlayRushEffect(true);
        PlaySoundFollow(_stealthSlamDiveCue, BossMove.transform);
        yield return SlamToPlayer();
        PlayRushEffect(false);
        PlaySound(_heavyLandingCue, BossMove.transform.position);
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

    // 날아오는 동안만 바람 줄기를 뿜고, 멈추면 남은 줄기는 마저 흩어지게 둔다
    private void PlayRushEffect(bool isPlaying)
    {
        if (_rushEffect == null) return;

        if (isPlaying)
        {
            _rushEffect.Play(true);
            return;
        }

        _rushEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void SetInvulnerable(bool isInvulnerable)
    {
        if (_bossHealth == null) return;

        _bossHealth.SetInvulnerable(isInvulnerable);
    }

    private IEnumerator SlamToPlayer()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!BossMove.Dash(_slamStopDistance) && Time.time < timeoutTime)
        {
            yield return null;
        }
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