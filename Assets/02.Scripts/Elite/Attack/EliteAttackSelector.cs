using System.Collections.Generic;
using UnityEngine;

// 엘리트 몬스터의 공격 패턴 선택, 예고(Telegraph) 및 공격 애니메이션 진입/종료 타이머를 조율하는 헬퍼 클래스.
public class EliteAttackSelector
{
    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");

    private static readonly int[] AttackHashes =
    {
        Animator.StringToHash("Attack1"),
        Animator.StringToHash("Attack2"),
        Animator.StringToHash("Attack3"),
        Animator.StringToHash("Attack4"),
        Animator.StringToHash("Attack5"),
        Animator.StringToHash("Attack6"),
        Animator.StringToHash("Attack7"),
    };

    private readonly EliteRig _rig;
    private readonly float _attackCooldown;
    private readonly float _attackEntryTimeout;
    private readonly float _telegraphDuration;
    private readonly float _telegraphCancelRange;
    private readonly float _rageTelegraphMultiplier;

    // 거리 조건에 맞는 공격 인덱스. 고를 때마다 다시 채우며, 매번 새로 할당하지 않도록 재사용한다.
    private readonly List<int> _candidates = new List<int>(AttackHashes.Length);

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

    // 지금 거리에서 고를 수 있는 공격이 있는지. 직전에 쓴 공격은 연달아 고르지 않으므로 후보에서 뺀다.
    public bool HasUsableAttack(float distance)
    {
        CollectCandidates(distance);
        return _candidates.Count > 0;
    }

    // 거리에 맞는 공격을 골라 예고를 시작한다. 고를 공격이 없으면 false 를 돌려준다.
    public bool TryStartTelegraph(bool hasRaged, Vector3 targetPosition, float distance)
    {
        CollectCandidates(distance);
        if (_candidates.Count == 0)
            return false;

        _telegraphIndex = _candidates[Random.Range(0, _candidates.Count)];
        _lastAttackIndex = _telegraphIndex;

        float multiplier = hasRaged ? _rageTelegraphMultiplier : 1f;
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

        _rig.Animator.SetTrigger(AttackHashes[_telegraphIndex]);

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

    // 플레이어 거리가 공격의 사용 거리 안에 있고, 직전에 쓴 공격이 아닌 것만 후보로 모은다.
    // 원거리에서 쓸 수 있는 공격이 직전 공격 하나뿐이면 후보가 비어, AI 는 다가가서 근접 공격을 고른다.
    private void CollectCandidates(float distance)
    {
        _candidates.Clear();

        int count = _rig.Attack != null ? Mathf.Min(_rig.Attack.AttackCount, AttackHashes.Length) : 0;
        for (int i = 0; i < count; i++)
        {
            EliteAttack.AttackData attack = _rig.Attack.GetAttack(i);
            if (attack == null || i == _lastAttackIndex)
                continue;

            if (distance < attack.MinUseDistance || distance > attack.MaxUseDistance)
                continue;

            _candidates.Add(i);
        }
    }

    private void ResetAttackTriggers()
    {
        for (int i = 0; i < AttackHashes.Length; i++)
        {
            _rig.Animator.ResetTrigger(AttackHashes[i]);
        }
    }
}
