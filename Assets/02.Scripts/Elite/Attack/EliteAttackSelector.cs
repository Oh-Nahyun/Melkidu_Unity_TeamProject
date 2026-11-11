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

    private int _lastAttackIndex = -1;
    private int _telegraphIndex;
    private float _nextAttackTime;
    private float _attackEnterTime;
    private float _telegraphEnterTime;
    private float _telegraphDurationCurrent;
    private bool _attackEntered;

    public bool CanAttack => Time.time >= _nextAttackTime;
    public float TelegraphCancelRange => _telegraphCancelRange;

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

    public void StartTelegraph(bool hasRaged, Vector3 targetPosition)
    {
        _telegraphIndex = PickAttackIndex();
        _lastAttackIndex = _telegraphIndex;

        float multiplier = hasRaged ? _rageTelegraphMultiplier : 1f;
        _telegraphDurationCurrent = Mathf.Max(0f, _telegraphDuration) * multiplier;

        _rig.Motor.StopMoving();
        _rig.Motor.SnapFacePosition(targetPosition);

        EliteAttack.AttackData attack = _rig.Attack != null ? _rig.Attack.GetAttack(_telegraphIndex) : null;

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
    }

    public bool IsTelegraphCompleted()
    {
        return Time.time - _telegraphEnterTime >= _telegraphDurationCurrent;
    }

    public void StartAttack()
    {
        ResetAttackTriggers();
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

    private int PickAttackIndex()
    {
        if (AttackHashes.Length <= 1)
        {
            return 0;
        }

        int index;
        do
        {
            index = Random.Range(0, AttackHashes.Length);
        }
        while (index == _lastAttackIndex);

        return index;
    }

    private void ResetAttackTriggers()
    {
        for (int i = 0; i < AttackHashes.Length; i++)
        {
            _rig.Animator.ResetTrigger(AttackHashes[i]);
        }
    }
}
