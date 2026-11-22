using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BossSlamAttackPattern : BossPatternBase
{
    [Header("내려찍기가 땅에 닿는 시점")]
    [SerializeField, Range(0f, 1f)] private float _impactTiming = 0.52f;

    [Header("점프 전에 플레이어 쪽으로 몸을 돌리는 시간")]
    [SerializeField, Min(0f)] private float _turnDuration = 0.3f;

    [Header("피격 판정 중심의 보스 앞쪽 거리")]
    [SerializeField, Min(0f)] private float _hitForwardDistance = 1.2f;

    [Header("피격 판정 중심의 높이")]
    [SerializeField, Min(0f)] private float _hitHeight = 0.5f;

    [Header("피격 판정 반지름")]
    [SerializeField, Min(0f)] private float _hitRadius = 1.2f;

    [Header("대시 무적 중인 플레이어도 맞힐지 여부")]
    [SerializeField] private bool _ignoresDashInvincibility;

    [Header("공격을 기다리는 최대 시간")]
    [SerializeField] private float _maxAttackWaitTime = 5f;

    [Header("땅에 닿을 때 터지는 폭발 VFX (비워두면 터지지 않는다. 끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _impactEffectPrefab;

    [Header("효과음 : 땅에 닿을 때 폭발")]
    [SerializeField] private SoundCue _slamImpactCue;

    /// <summary>
    /// 피격 판정 대상 레이어
    /// </summary>
    private static readonly int TargetLayerMask = 1 << Layers.Player;

    /// <summary>
    /// 피격 판정 결과를 담는 버퍼 크기
    /// </summary>
    private const int HitBufferSize = 8;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseSlamAttackHash = Animator.StringToHash("UseSlamAttack");

    private static readonly int SlamAttackStateHash = Animator.StringToHash("SlamAttack");

    /// <summary>
    /// 피격 판정 결과 콜라이더
    /// </summary>
    private readonly Collider[] _hitColliders = new Collider[HitBufferSize];

    /// <summary>
    /// 한 번의 내려찍기에서 이미 피해를 준 대상
    /// </summary>
    private readonly List<IDamageable> _damagedTargets = new List<IDamageable>();

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        yield return TurnToPlayer();

        // 빨강 예고 : 칼날에 검붉은 섬광을 흘려 패링할 수 있는 공격임을 알리고, 타격 직전에 패링 창을 연다
        Animator.SetTrigger(UseSlamAttackHash);
        BeginParryableStrike();
        yield return WaitForAttackProgress(_impactTiming);

        bool wasParried = EndParryableStrike();
        PlayImpactEffect();

        if (!wasParried)
            DealDamage();

        yield return WaitUntilSlamFinished();
    }

    // 검이 땅에 닿는 보스 앞 바닥에서 폭발음과 폭발을 터뜨린다
    private void PlayImpactEffect()
    {
        Transform bossTransform = BossMove.transform;
        Vector3 position = bossTransform.position + bossTransform.forward * _hitForwardDistance;

        PlaySound(_slamImpactCue, position);

        if (_impactEffectPrefab == null) return;

        Instantiate(_impactEffectPrefab, position, bossTransform.rotation);
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseSlamAttackHash);
        BossMove.Stop();
    }

    private void DealDamage()
    {
        Transform bossTransform = BossMove.transform;
        Vector3 hitCenter = GetHitCenter(bossTransform);

        int hitCount = Physics.OverlapSphereNonAlloc(
            hitCenter,
            _hitRadius,
            _hitColliders,
            TargetLayerMask,
            QueryTriggerInteraction.Ignore
        );

        _damagedTargets.Clear();

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _hitColliders[i];
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();

            if (damageable == null || _damagedTargets.Contains(damageable)) continue;

            _damagedTargets.Add(damageable);
            damageable.TakeDamage(new DamageInfo(
                GetDamage(),
                hit.bounds.center,
                bossTransform.forward,
                false,
                _ignoresDashInvincibility,
                isParryable: true
            ));
        }
    }

    private float GetDamage()
    {
        return (PatternData != null) ? PatternData.Damage : 0f;
    }

    private Vector3 GetHitCenter(Transform bossTransform)
    {
        return bossTransform.position + Vector3.up * _hitHeight + bossTransform.forward * _hitForwardDistance;
    }

    private IEnumerator WaitUntilSlamFinished()
    {
        float timeoutTime = Time.time + _maxAttackWaitTime;

        while (Time.time < timeoutTime)
        {
            bool isSlamState = Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == SlamAttackStateHash;

            if (!isSlamState && !Animator.IsInTransition(0)) yield break;

            yield return null;
        }
    }

    private IEnumerator TurnToPlayer()
    {
        float endTime = Time.time + _turnDuration;

        while (Time.time < endTime)
        {
            BossMove.LookAtPlayer();
            yield return null;
        }
    }

    private IEnumerator WaitForAttackProgress(float endTiming)
    {
        float timeoutTime = Time.time + _maxAttackWaitTime;

        while (Time.time < timeoutTime)
        {
            if (TryGetSecondsToTiming(SlamAttackStateHash, endTiming, out float secondsToImpact))
                TickParryableStrike(secondsToImpact);

            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);
            bool isTargetState = stateInfo.shortNameHash == SlamAttackStateHash && !Animator.IsInTransition(0);

            if (isTargetState && stateInfo.normalizedTime >= endTiming) yield break;

            yield return null;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Transform bossTransform = (BossMove != null) ? BossMove.transform : transform;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(GetHitCenter(bossTransform), _hitRadius);
    }
}