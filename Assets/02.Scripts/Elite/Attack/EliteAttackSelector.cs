using System.Collections.Generic;
using UnityEngine;

// 엘리트 몬스터의 공격 패턴 선택, 예고(Telegraph) 및 공격 애니메이션 진입/종료 타이머를 조율하는 헬퍼 클래스.
public class EliteAttackSelector
{
    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");

    private readonly EliteRig _rig;
    private readonly float _attackCooldown;
    private readonly float _attackEntryTimeout;
    private readonly float _telegraphDuration;
    private readonly float _telegraphCancelRange;
    private readonly float _rageTelegraphMultiplier;

    // 거리 조건에 맞는 공격 인덱스. 고를 때마다 다시 채우며, 매번 새로 할당하지 않도록 재사용한다.
    private readonly List<int> _candidates = new List<int>();

    private EliteAttack.AttackData _telegraphAttack;
    private int _lastAttackIndex = -1;
    private int _telegraphIndex;
    private float _nextAttackTime;
    private float _attackEnterTime;
    private float _telegraphEnterTime;
    private float _telegraphDurationCurrent;
    private bool _attackEntered;

    public bool CanAttack => Time.time >= _nextAttackTime;

    // 예고 중 플레이어가 이 거리보다 멀어지면 취소한다. 원거리 공격은 그 공격의 최대 사용 거리까지 허용한다.
    public float TelegraphCancelRange => _telegraphAttack != null
        ? Mathf.Max(_telegraphCancelRange, _telegraphAttack.MaxUseDistance)
        : _telegraphCancelRange;

    public EliteAttackSelector(EliteRig rig, float attackCooldown, float attackEntryTimeout,
        float telegraphDuration, float telegraphCancelRange, float rageTelegraphMultiplier)
    {
        _rig = rig;
        _attackCooldown = attackCooldown;
        _attackEntryTimeout = attackEntryTimeout;
        _telegraphDuration = telegraphDuration;
        _telegraphCancelRange = telegraphCancelRange;
        _rageTelegraphMultiplier = rageTelegraphMultiplier;
    }

    // 지금 상태(일반/격노)의 공격 풀에서 지금 거리로 고를 수 있는 공격이 있는지.
    public bool HasUsableAttack(float distance, bool isRaging)
    {
        CollectCandidates(distance, isRaging);
        return _candidates.Count > 0;
    }

    // 지금 상태(일반/격노)의 공격 풀에서 거리에 맞는 공격을 무작위로 골라 예고를 시작한다. 고를 공격이 없으면 false 를 돌려준다.
    public bool TryStartTelegraph(bool isRaging, Vector3 targetPosition, float distance)
    {
        CollectCandidates(distance, isRaging);
        if (_candidates.Count == 0)
            return false;

        _telegraphIndex = _candidates[Random.Range(0, _candidates.Count)];
        _lastAttackIndex = _telegraphIndex;

        float multiplier = isRaging ? _rageTelegraphMultiplier : 1f;
        _telegraphDurationCurrent = Mathf.Max(0f, _telegraphDuration) * multiplier;

        _rig.Motor.StopMoving();
        _rig.Motor.SnapFacePosition(targetPosition);

        EliteAttack.AttackData attack = _rig.Attack != null ? _rig.Attack.GetAttack(_telegraphIndex) : null;
        _telegraphAttack = attack;

        if (_rig.Telegraph != null && attack != null && _telegraphDurationCurrent > 0f)
        {
            _rig.Telegraph.Begin(attack, _telegraphDurationCurrent);
        }

        if (_rig.WeaponGlow != null)
        {
            _rig.WeaponGlow.Charge(attack == null || attack.Parryable);
        }

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayAttackWarning(attack);
        }

        _telegraphEnterTime = Time.time;
        return true;
    }

    public bool IsTelegraphCompleted()
    {
        return Time.time - _telegraphEnterTime >= _telegraphDurationCurrent;
    }

    public void StartAttack()
    {
        ResetAttackTriggers();

        if (_rig.Attack != null)
        {
            _rig.Attack.BeginAttack();
        }

        _rig.Animator.SetTrigger(_rig.Attack.GetStateHash(_telegraphIndex));

        _attackEnterTime = Time.time;
        _attackEntered = false;
    }

    public bool TickAttack()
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
                EndAttack();
                return true;
            }

            return false;
        }

        if (stateInfo.shortNameHash == LocomotionHash)
        {
            EndAttack();
            return true;
        }

        return false;
    }

    public void EndAttack()
    {
        _rig.EndEffects();
        _nextAttackTime = Time.time + _attackCooldown;
    }

    public void SetCooldown(float duration)
    {
        _nextAttackTime = Time.time + duration;
    }

    // 지금 상태의 공격 풀(UseInNormal / UseInRage 체크)에 들어 있고, 플레이어 거리가 사용 거리 안인 공격만 후보로 모은다.
    // 직전에 쓴 공격은 연달아 고르지 않는다. 원거리에서 쓸 수 있는 공격이 직전 공격 하나뿐이면 후보가 비어, AI 는 다가가서 근접 공격을 고른다.
    // 단, 풀에 공격이 하나뿐이면 같은 공격을 계속 쓴다(빼면 영영 공격하지 못한다).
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
            EliteAttack.AttackData attack = _rig.Attack.GetAttack(i);
            if (!IsInPool(attack, isRaging) || (i == _lastAttackIndex && poolSize > 1))
                continue;

            if (distance < attack.MinUseDistance || distance > attack.MaxUseDistance)
                continue;

            _candidates.Add(i);
        }
    }

    private static bool IsInPool(EliteAttack.AttackData attack, bool isRaging)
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
