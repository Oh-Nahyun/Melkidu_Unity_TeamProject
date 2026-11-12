using System.Collections;
using UnityEngine;

public class BossComboAttackPattern : BossPatternBase
{
    [Header("최소 연속 공격 횟수")]
    [SerializeField, Min(1)] private int _minComboCount = 1;

    [Header("최대 연속 공격 횟수 (애니메이터 공격 상태 수를 넘지 않는다)")]
    [SerializeField, Min(1)] private int _maxComboCount = 5;

    [Header("다음 공격으로 넘어가는 시점 (현재 공격 애니메이션 진행률 0~1)")]
    [SerializeField, Range(0f, 1f)] private float _nextAttackTiming = 0.85f;

    [Header("마지막 공격이 끝났다고 보는 시점")]
    [SerializeField, Range(0f, 1f)] private float _lastAttackEndTiming = 0.95f;

    [Header("공격을 기다리는 최대 시간")]
    [SerializeField] private float _maxAttackWaitTime = 5f;

    [Header("공격 중 플레이어를 바라볼지 여부")]
    [SerializeField] private bool _lookAtPlayerWhileAttacking = true;

    [Header("공격이 끝난 뒤 Idle로 돌아가는 전환 시간")]
    [SerializeField] private float _returnToIdleDuration = 0.25f;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseComboAttackHash = Animator.StringToHash("UseComboAttack");

    private static readonly int ComboAttackCountHash = Animator.StringToHash("ComboAttackCount");
    private static readonly int IsComboAttackingHash = Animator.StringToHash("IsComboAttacking");
    private static readonly int IdleStateHash = Animator.StringToHash("Idle");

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

        int comboCount = ChooseComboCount();

        Animator.SetBool(IsComboAttackingHash, true);
        Animator.SetInteger(ComboAttackCountHash, 0);
        Animator.SetTrigger(UseComboAttackHash);

        for (int i = 0; i < comboCount; i++)
        {
            bool isLastAttack = i == comboCount - 1;
            float endTiming = isLastAttack ? _lastAttackEndTiming : _nextAttackTiming;

            yield return WaitForAttackProgress(ComboStateHashes[i], endTiming);

            if (!isLastAttack)
            {
                Animator.SetInteger(ComboAttackCountHash, i + 1);
            }
        }
    }

    protected override void CleanUp()
    {
        Animator.SetBool(IsComboAttackingHash, false);
        Animator.ResetTrigger(UseComboAttackHash);
        Animator.SetInteger(ComboAttackCountHash, 0);
    }

    private int ChooseComboCount()
    {
        int maxCount = Mathf.Clamp(_maxComboCount, 1, ComboStateHashes.Length);
        int minCount = Mathf.Clamp(_minComboCount, 1, maxCount);

        return Random.Range(minCount, maxCount + 1);
    }

    private IEnumerator WaitForAttackProgress(int stateHash, float endTiming)
    {
        float timeoutTime = Time.time + _maxAttackWaitTime;

        while (Time.time < timeoutTime)
        {
            if (_lookAtPlayerWhileAttacking)
            {
                BossMove.LookAtPlayer();
            }

            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);
            bool isTargetState = stateInfo.shortNameHash == stateHash && !Animator.IsInTransition(0);

            if (isTargetState && stateInfo.normalizedTime >= endTiming) yield break;

            yield return null;
        }
    }
}