using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerParry : MonoBehaviour
{
    [Header("패링 설정값")]
    [SerializeField] private float _parryWaitDuration = 0.2f;
    [SerializeField] private float _parryRadius = 3.5f;
    [SerializeField] private float _parryCenterHeight = 1f;
    [SerializeField] private float _reparryLockDuration = 0.3f;

    [Header("강공격 패링 설정값")]
    [SerializeField] private float _attackParryDuration = 0.2f;

    [Header("가드 설정값")]
    [SerializeField] private float _guardAngle = 180f;

    private PlayerAnimation _playerAnimation;

    private const int MaxParryTargets = 8;
    private const int EnemyMask = 1 << Layers.Enemy;

    private readonly Collider[] _parryTargets = new Collider[MaxParryTargets];
    private readonly List<IParryable> _parriedTargets = new List<IParryable>(MaxParryTargets);
    private float _parryStartTime;
    private float _attackParryStartTime = float.NegativeInfinity;
    private float _guardReleaseTime = float.NegativeInfinity;
    private bool _isParryWindowOpen;
    private bool _isInParrySuccess;
    private bool _isAttackParrySucceeded;
    private float _parrySuccessTime;

    public bool IsParryWindowOver => !_isParryWindowOpen || Time.time - _parryStartTime >= _parryWaitDuration;
    public bool IsReparryLocked => Time.time - _guardReleaseTime < _reparryLockDuration;
    public bool IsInParrySuccess => _isInParrySuccess;
    public bool IsAttackParrySucceeded => _isAttackParrySucceeded;
    public EnemyTier SucceededTier { get; private set; }

    // 마지막 패링 성공 후 지난 시간
    public float ParrySuccessElapsed => Time.time - _parrySuccessTime;

    public event Action<ParryResult, Vector3> ParriedEvent;
    // 가드로 막았을 때. 매개변수는 공격자 쪽 수평 방향이다(피격 지점이 아니다).
    public event Action<Vector3> GuardHitEvent;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    public void BeginParry()
    {
        _playerAnimation.ResetParryTriggers();
        _parryStartTime = Time.time;
        _isParryWindowOpen = !IsReparryLocked;
        _isInParrySuccess = false;
        _parriedTargets.Clear();
        _playerAnimation.PlayGuardAnimation(true);
        _playerAnimation.SetParryWindow(_isParryWindowOpen);
        _playerAnimation.PlayGuardStartAnimation();
    }

    public void BeginGuard()
    {
        _playerAnimation.PlayGuardAnimation(true);
        _playerAnimation.SetParryWindow(false);
        _playerAnimation.PlayGuardStartAnimation();
    }

    public void EndGuard()
    {
        if (!_isInParrySuccess) _guardReleaseTime = Time.time;

        _isInParrySuccess = false;
        _playerAnimation.PlayGuardAnimation(false);
        _playerAnimation.SetParryWindow(false);
        _playerAnimation.ResetGuardStartTrigger();
    }

    public void PlayParrySuccess()
    {
        _isInParrySuccess = true;
        _parrySuccessTime = Time.time;
        _playerAnimation.PlayGuardAnimation(false);
        _playerAnimation.SetParryWindow(false);
        _playerAnimation.PlayParrySuccessAnimation();
    }

    public int TryParry()
    {
        if (IsParryWindowOver) return 0;

        return ParryTargetsInRange();
    }

    public void BeginAttackParry()
    {
        _attackParryStartTime = Time.time;
        _isAttackParrySucceeded = false;
        _parriedTargets.Clear();
    }

    public void MarkAttackParrySucceeded()
    {
        _isAttackParrySucceeded = true;
    }

    public int TryParryDuringAttack()
    {
        if (Time.time - _attackParryStartTime >= _attackParryDuration) return 0;

        return ParryTargetsInRange();
    }

    private int ParryTargetsInRange()
    {
        Vector3 center = transform.position + Vector3.up * _parryCenterHeight;
        int count = Physics.OverlapSphereNonAlloc(
            center,
            _parryRadius,
            _parryTargets,
            EnemyMask,
            QueryTriggerInteraction.Ignore
        );

        int successCount = 0;
        SucceededTier = EnemyTier.Normal;

        for (int i = 0; i < count; i++)
        {
            IParryable parryable = _parryTargets[i].GetComponentInParent<IParryable>();
            if (parryable == null || !parryable.IsParryableAttackActive) continue;
            if (_parriedTargets.Contains(parryable)) continue;

            Vector3 hitPoint = _parryTargets[i].bounds.center;
            if (!IsInGuardAngle(hitPoint - transform.position)) continue;

            _parriedTargets.Add(parryable);
            ParryResult result = parryable.OnParried(new ParryContext(gameObject, hitPoint, false));
            ParriedEvent?.Invoke(result, hitPoint);

            if (result == ParryResult.Blocked) continue;

            successCount++;
            EnemyTier tier = GetTier(_parryTargets[i]);
            if (tier > SucceededTier) SucceededTier = tier;
            Debug.Log($"[PlayerParry] - 패링 성공");
        }

        return successCount;
    }

    private static EnemyTier GetTier(Collider target)
    {
        EnemyTierTag tierTag = target.GetComponentInParent<EnemyTierTag>();
        return tierTag != null ? tierTag.Tier : EnemyTier.Normal;
    }

    public bool TryBlock(in DamageInfo damageInfo)
    {
        if (!IsInGuardAngle(-damageInfo.HitDirection)) return false;

        _playerAnimation.PlayGuardHitAnimation();
        GuardHitEvent?.Invoke(-damageInfo.HitDirection);
        return true;
    }

    private bool IsInGuardAngle(Vector3 toAttacker)
    {
        toAttacker.y = 0f;

        if (toAttacker.sqrMagnitude <= Mathf.Epsilon) return true;

        return Vector3.Angle(transform.forward, toAttacker) <= _guardAngle * 0.5f;
    }
}
