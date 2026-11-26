using System.Collections.Generic;
using UnityEngine;

// 엘리트 몬스터의 공격 패턴 선택, 예고(Telegraph) 및 공격 애니메이션 진입/종료 타이머를 조율하는 헬퍼 클래스.
public class EliteAttackSelector
{
    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");

    // 격노 쿨다운 배율의 하한. 0이면 나눗셈이 불가능하므로 최소값으로 보정한다.
    private const float MinRageAttackCooldownMultiplier = 0.01f;

    private readonly EliteRig _rig;
    private readonly float _attackCooldown;
    private readonly float _attackEntryTimeout;
    private readonly float _telegraphDuration;
    private readonly float _telegraphCancelRange;
    private readonly float _rageTelegraphMultiplier;
    private readonly float _rageAttackCooldownMultiplier;

    private readonly List<int> _candidates = new List<int>();

    private EliteAttackData _telegraphAttack;
    private int _lastAttackIndex = -1;
    private int _telegraphIndex;
    private float _nextAttackTime;
    private float _attackEnterTime;
    private float _telegraphEnterTime;
    private float _telegraphDurationCurrent;
    private bool _attackEntered;

    public bool CanAttack => Time.time >= _nextAttackTime;

    // 다음 공격까지 남은 대기 시간(초). 공격 사이에 배회할지 정할 때 읽는다.
    public float RemainingCooldown => Mathf.Max(0f, _nextAttackTime - Time.time);

    // 원거리 공격은 그 공격의 최대 사용 거리까지 허용한다.
    public float TelegraphCancelRange => _telegraphAttack != null
        ? Mathf.Max(_telegraphCancelRange, _telegraphAttack.MaxUseDistance)
        : _telegraphCancelRange;

    public EliteAttackSelector(EliteRig rig, float attackCooldown, float attackEntryTimeout,
        float telegraphDuration, float telegraphCancelRange, float rageTelegraphMultiplier,
        float rageAttackCooldownMultiplier)
    {
        _rig = rig;
        _attackCooldown = attackCooldown;
        _attackEntryTimeout = attackEntryTimeout;
        _telegraphDuration = telegraphDuration;
        _telegraphCancelRange = telegraphCancelRange;
        _rageTelegraphMultiplier = rageTelegraphMultiplier;
        _rageAttackCooldownMultiplier = Mathf.Max(MinRageAttackCooldownMultiplier, rageAttackCooldownMultiplier);
    }

    public bool HasUsableAttack(float distance, bool isRaging)
    {
        CollectCandidates(distance, isRaging);
        return _candidates.Count > 0;
    }

    public bool TryStartTelegraph(bool isRaging, Vector3 targetPosition, float distance)
    {
        CollectCandidates(distance, isRaging);
        if (_candidates.Count == 0)
            return false;

        _telegraphIndex = _candidates[Random.Range(0, _candidates.Count)];
        _lastAttackIndex = _telegraphIndex;

        _rig.Motor.StopMoving();
        _rig.Motor.SnapFacePosition(targetPosition);

        EliteAttackData attack = _rig.Attack != null ? _rig.Attack.GetAttack(_telegraphIndex) : null;
        _telegraphAttack = attack;
        _telegraphDurationCurrent = GetTelegraphDuration(attack, isRaging);

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayAttackWarning(attack);
        }

        if (attack != null && attack.IsHeavy && _rig.HeavyAura != null)
        {
            _rig.HeavyAura.Play();
        }

        _telegraphEnterTime = Time.time;
        return true;
    }

    // 예고 없이 근접 공격 하나를 바로 시작한다(도약 착지 직후). 강 공격은 붉은 기운을 미리 둘러야 해서 고르지 않는다.
    // 근접 공격: 공격 풀에 있고, 최소 사용 거리가 0이며, 최대 사용 거리가 meleeMaxDistance 이하인 공격.
    public bool TryStartImmediateMelee(Transform target, bool isRaging, float meleeMaxDistance)
    {
        _candidates.Clear();
        int count = _rig.Attack != null ? _rig.Attack.AttackCount : 0;
        for (int i = 0; i < count; i++)
        {
            EliteAttackData attack = _rig.Attack.GetAttack(i);
            if (IsInPool(attack, isRaging) && !attack.IsHeavy
                && attack.MinUseDistance <= 0f && attack.MaxUseDistance <= meleeMaxDistance)
            {
                _candidates.Add(i);
            }
        }

        if (_candidates.Count == 0)
            return false;

        _telegraphIndex = _candidates[Random.Range(0, _candidates.Count)];
        _lastAttackIndex = _telegraphIndex;
        _telegraphAttack = _rig.Attack.GetAttack(_telegraphIndex);

        if (target != null)
        {
            _rig.Motor.SnapFacePosition(target.position);
        }

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayAttackWarning(_telegraphAttack);
        }

        StartAttack(target, isRaging);
        return true;
    }

    public bool IsTelegraphCompleted()
    {
        return Time.time - _telegraphEnterTime >= _telegraphDurationCurrent;
    }

    // target 은 공격 중 다시 조준하고 내딛을 대상이다.
    public void StartAttack(Transform target, bool isRaging)
    {
        ResetAttackTriggers();

        if (_rig.Attack != null)
        {
            _rig.Attack.BeginAttack(target, isRaging);
        }

        _rig.Animator.SetTrigger(_rig.Attack.GetStateHash(_telegraphIndex));

        _attackEnterTime = Time.time;
        _attackEntered = false;
    }

    public bool TickAttack(bool isRaging)
    {
        if (_rig.Animator == null)
        {
            return false;
        }

        AnimatorStateInfo stateInfo = _rig.Animator.GetCurrentAnimatorStateInfo(0);

        if (!_attackEntered)
        {
            if (stateInfo.shortNameHash != LocomotionHash)
            {
                _attackEntered = true;
                return false;
            }

            if (Time.time - _attackEnterTime >= _attackEntryTimeout)
            {
                Debug.LogWarning("[EliteAttackSelector] 공격 상태로 진입하지 못했습니다.");
                EndAttack(isRaging);
                return true;
            }

            return false;
        }

        if (stateInfo.shortNameHash == LocomotionHash)
        {
            EndAttack(isRaging);
            return true;
        }

        return false;
    }

    // 격노 중에는 배율로 나눈 쿨다운을 둔다. 배율이 클수록 다음 공격이 빨라진다.
    public void EndAttack(bool isRaging)
    {
        _rig.EndEffects();
        float multiplier = isRaging ? _rageAttackCooldownMultiplier : 1f;
        _nextAttackTime = Time.time + Mathf.Max(0f, _attackCooldown) / multiplier;
    }

    public void SetCooldown(float duration)
    {
        _nextAttackTime = Time.time + duration;
    }

    // 강 공격은 붉은 기운 시간에 맞춘 예고 시간을 쓰고, 격노 배율로 줄이지 않는다.
    private float GetTelegraphDuration(EliteAttackData attack, bool isRaging)
    {
        if (attack != null && attack.TryGetHeavyTelegraphDuration(out float heavyDuration))
        {
            return heavyDuration;
        }

        float multiplier = isRaging ? _rageTelegraphMultiplier : 1f;
        return Mathf.Max(0f, _telegraphDuration) * multiplier;
    }

    // 직전 공격은 연달아 고르지 않는다. 단, 풀에 공격이 하나뿐이면 계속 쓴다.
    private void CollectCandidates(float distance, bool isRaging)
    {
        _candidates.Clear();

        int count = _rig.Attack != null ? _rig.Attack.AttackCount : 0;
        int poolSize = 0;
        for (int i = 0; i < count; i++)
        {
            if (IsInPool(_rig.Attack.GetAttack(i), isRaging))
                poolSize++;
        }

        for (int i = 0; i < count; i++)
        {
            EliteAttackData attack = _rig.Attack.GetAttack(i);
            if (!IsInPool(attack, isRaging) || (i == _lastAttackIndex && poolSize > 1))
                continue;

            if (distance < attack.MinUseDistance || distance > attack.MaxUseDistance)
                continue;

            _candidates.Add(i);
        }
    }

    private static bool IsInPool(EliteAttackData attack, bool isRaging)
    {
        return attack != null && (isRaging ? attack.UseInRage : attack.UseInNormal);
    }

    private void ResetAttackTriggers()
    {
        int count = _rig.Attack != null ? _rig.Attack.AttackCount : 0;
        for (int i = 0; i < count; i++)
        {
            int stateHash = _rig.Attack.GetStateHash(i);
            if (stateHash != 0)
            {
                _rig.Animator.ResetTrigger(stateHash);
            }
        }
    }
}
