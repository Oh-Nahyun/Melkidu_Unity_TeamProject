using System.Collections;
using UnityEngine;

public class BossComboAttackPattern : BossPatternBase
{
    [Header("공격 전 돌진을 멈추는 플레이어와의 거리")]
    [SerializeField, Min(0f)] private float _approachStopDistance = 1.5f;

    [Header("공격 전 돌진하는 최대 시간")]
    [SerializeField] private float _maxApproachTime = 2f;

    [Header("최소 연속 공격 횟수")]
    [SerializeField, Min(1)] private int _minComboCount = 1;

    [Header("최대 연속 공격 횟수")]
    [SerializeField, Min(1)] private int _maxComboCount = 5;

    [Header("다음 공격으로 넘어가는 시점")]
    [SerializeField, Range(0f, 1f)] private float _nextAttackTiming = 0.85f;

    [Header("마지막 공격이 끝났다고 보는 시점")]
    [SerializeField, Range(0f, 1f)] private float _lastAttackEndTiming = 0.95f;

    [Header("공격을 기다리는 최대 시간")]
    [SerializeField] private float _maxAttackWaitTime = 5f;

    [Header("공격 중 플레이어를 바라볼지 여부")]
    [SerializeField] private bool _lookAtPlayerWhileAttacking = true;

    [Header("마지막 공격(ComboAttack5)에서 검 손잡이로 바닥을 찍을 때 터지는 폭발 VFX (비워두면 없음. 끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _finalImpactEffectPrefab;

    [Header("마지막 공격에서 검 손잡이가 바닥에 꽂히는 시점 (ComboAttack5 정규화 시간)")]
    [SerializeField, Range(0f, 1f)] private float _finalImpactTiming = 0.26f;

    [Header("공격마다 칼이 닿는 시점 (ComboAttack1~5 정규화 시간). 모든 공격이 빨강 예고(패링 가능)이고, 이 시점 직전에 패링 창이 열린다")]
    [SerializeField] private float[] _hitTimings = { 0.12f, 0.16f, 0.18f, 0.2f, 0.26f };

    [Header("피격 판정 중심의 보스 앞쪽 거리와 높이 (m)")]
    [SerializeField, Min(0f)] private float _hitForwardDistance = 1.2f;

    [SerializeField, Min(0f)] private float _hitHeight = 1f;

    [Header("피격 판정 반지름 (m)")]
    [SerializeField, Min(0f)] private float _hitRadius = 1.3f;

    [Header("2타 이상 콤보의 마지막 공격을 강 공격(대시 무적 무시)으로 쓸지 여부")]
    [SerializeField] private bool _isFinalStrikeHeavy = true;

    [Header("효과음 : 일반 베기, 콤보 마지막 베기, ComboAttack5 바닥 폭발")]
    [SerializeField] private SoundCue _swingLightCue;

    [SerializeField] private SoundCue _swingHeavyCue;
    [SerializeField] private SoundCue _comboFinisherBlastCue;

    [Header("휘두르는 소리를 칼이 닿기 몇 초 전에 낼지")]
    [SerializeField, Min(0f)] private float _swingSoundLeadTime = 0.1f;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseComboAttackHash = Animator.StringToHash("UseComboAttack");

    private static readonly int UseDashHash = Animator.StringToHash("UseDash");
    private static readonly int ComboAttackCountHash = Animator.StringToHash("ComboAttackCount");
    private static readonly int IsComboAttackingHash = Animator.StringToHash("IsComboAttacking");
    private static readonly int IdleStateHash = Animator.StringToHash("Idle");

    /// <summary>
    /// 폭발 위치의 바닥 높이를 찾는 레이 대상 레이어. 테스트 씬 바닥처럼 Default 레이어인 바닥도 포함한다
    /// </summary>
    private static readonly int GroundLayerMask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;

    /// <summary>
    /// 바닥 확인 레이를 쏘기 시작하는 칼끝 위 높이와 최대 거리 (m)
    /// </summary>
    private const float GroundCheckStartHeight = 1f;

    private const float GroundCheckDistance = 3f;

    /// <summary>
    /// 마지막 공격을 강 공격으로 쓰는 최소 콤보 횟수. 1타로 끝나는 콤보는 예고를 볼 틈이 없어 일반 공격으로 둔다
    /// </summary>
    private const int MinHeavyComboCount = 2;

    /// <summary>
    /// 칼끝 위치를 알려 주는 보스 검 트레일
    /// </summary>
    private BossSwordTrail _swordTrail;

    protected override void Awake()
    {
        base.Awake();

        if (BossMove != null)
            _swordTrail = BossSwordTrail.FindRightHand(BossMove.transform);
    }

    private static readonly int[] ComboStateHashes =
    {
        Animator.StringToHash("ComboAttack1"),
        Animator.StringToHash("ComboAttack2"),
        Animator.StringToHash("ComboAttack3"),
        Animator.StringToHash("ComboAttack4"),
        Animator.StringToHash("ComboAttack5")
    };

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        yield return ApproachPlayer();

        int comboCount = ChooseComboCount();

        // 모든 공격은 빨강 예고(패링 가능)다. 공격이 시작될 때마다 검을 번쩍여 알리고, 칼이 닿기 직전에 패링 창을 연다.
        // 패링해도 연속 공격은 끊기지 않는다 (그로기에 들어갈 때만 컨트롤러가 패턴을 취소한다)
        BeginParryableStrike(IsHeavyAttack(0, comboCount));

        Animator.SetBool(IsComboAttackingHash, true);
        Animator.SetInteger(ComboAttackCountHash, 0);
        Animator.SetTrigger(UseComboAttackHash);

        for (int i = 0; i < comboCount; i++)
        {
            bool isLastAttack = i == comboCount - 1;
            float endTiming = isLastAttack ? _lastAttackEndTiming : _nextAttackTiming;
            bool isFinalSlam = i == ComboStateHashes.Length - 1;

            SoundCue swingCue = isLastAttack ? _swingHeavyCue : _swingLightCue;

            yield return WaitForAttackProgress(i, endTiming, isFinalSlam, IsHeavyAttack(i, comboCount), swingCue);

            if (!isLastAttack)
            {
                Animator.SetInteger(ComboAttackCountHash, i + 1);
                BeginParryableStrike(IsHeavyAttack(i + 1, comboCount));
            }
        }
    }

    // 2타 이상 콤보의 마지막 공격만 강 공격이다
    private bool IsHeavyAttack(int attackIndex, int comboCount)
    {
        return _isFinalStrikeHeavy && comboCount >= MinHeavyComboCount && attackIndex == comboCount - 1;
    }

    private Vector3 GetHitCenter()
    {
        Transform bossTransform = BossMove.transform;

        return bossTransform.position + Vector3.up * _hitHeight + bossTransform.forward * _hitForwardDistance;
    }

    private float GetHitTiming(int attackIndex)
    {
        return (attackIndex < _hitTimings.Length) ? _hitTimings[attackIndex] : _nextAttackTiming;
    }

    protected override void CleanUp()
    {
        Animator.SetBool(IsComboAttackingHash, false);
        Animator.ResetTrigger(UseDashHash);
        Animator.ResetTrigger(UseComboAttackHash);
        Animator.SetInteger(ComboAttackCountHash, 0);
    }

    private IEnumerator ApproachPlayer()
    {
        if (BossMove.Dash(_approachStopDistance)) yield break;

        Animator.SetTrigger(UseDashHash);

        float timeoutTime = Time.time + _maxApproachTime;

        while (!BossMove.Dash(_approachStopDistance) && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    private int ChooseComboCount()
    {
        int maxCount = Mathf.Clamp(_maxComboCount, 1, ComboStateHashes.Length);
        int minCount = Mathf.Clamp(_minComboCount, 1, maxCount);

        return Random.Range(minCount, maxCount + 1);
    }

    // 칼이 닿기 조금 전에 휘두르는 소리를 한 번 내고,
    // 칼이 닿기 직전에 패링 창을 열었다가, 닿는 순간 닫고 피해를 준다 (패링당했으면 플레이어는 맞지 않는다).
    // playsFinalImpact 가 true 면 검 손잡이가 바닥에 꽂히는 시점에 폭발을 한 번 터뜨린다
    private IEnumerator WaitForAttackProgress(
        int attackIndex,
        float endTiming,
        bool playsFinalImpact,
        bool isHeavy,
        SoundCue swingCue
    )
    {
        int stateHash = ComboStateHashes[attackIndex];
        float hitTiming = GetHitTiming(attackIndex);
        float timeoutTime = Time.time + _maxAttackWaitTime;
        bool hasPlayedImpact = false;
        bool hasPlayedSwing = false;
        bool isStrikePending = true;

        while (Time.time < timeoutTime)
        {
            if (_lookAtPlayerWhileAttacking)
            {
                BossMove.LookAtPlayer();
            }

            if (isStrikePending && TryGetSecondsToTiming(stateHash, hitTiming, out float secondsToHit))
            {
                if (!hasPlayedSwing && secondsToHit <= _swingSoundLeadTime)
                {
                    PlaySound(swingCue, BossMove.transform.position);
                    hasPlayedSwing = true;
                }

                TickParryableStrike(secondsToHit);

                if (secondsToHit <= 0f)
                {
                    bool wasParried = EndParryableStrike();
                    DealMeleeDamage(GetHitCenter(), _hitRadius, isHeavy, wasParried);
                    isStrikePending = false;
                }
            }

            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);
            bool isTargetState = stateInfo.shortNameHash == stateHash && !Animator.IsInTransition(0);

            if (playsFinalImpact && !hasPlayedImpact && isTargetState && stateInfo.normalizedTime >= _finalImpactTiming)
            {
                PlayFinalImpactEffect();
                hasPlayedImpact = true;
            }

            if (isTargetState && stateInfo.normalizedTime >= endTiming) break;

            yield return null;
        }

        // 타격 시점을 못 만나고 끝났으면 열어 둔 패링 창만 닫는다
        if (isStrikePending)
            EndParryableStrike();
    }

    // 검 손잡이 끝 바로 아래 바닥에서 폭발음과 폭발을 터뜨린다. 검을 모르면 보스 앞 바닥에서 터뜨린다
    private void PlayFinalImpactEffect()
    {
        Transform bossTransform = BossMove.transform;
        Vector3 position = (_swordTrail != null)
            ? _swordTrail.HiltEndPosition
            : bossTransform.position + bossTransform.forward;
        position.y = FindGroundY(position, bossTransform.position.y);

        PlaySound(_comboFinisherBlastCue, position);

        if (_finalImpactEffectPrefab == null) return;

        Instantiate(_finalImpactEffectPrefab, position, bossTransform.rotation);
    }

    private static float FindGroundY(Vector3 position, float fallbackY)
    {
        Vector3 origin = position + Vector3.up * GroundCheckStartHeight;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundCheckDistance, GroundLayerMask,
                QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return fallbackY;
    }
}