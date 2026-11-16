using System.Collections;
using UnityEngine;

public class BossDashComboPattern : BossPatternBase
{
    [Header("돌진을 멈추는 플레이어와의 거리")]
    [SerializeField, Min(0f)] private float _dashStopDistance = 3f;

    [Header("연속 공격 중 플레이어를 바라볼지 여부")]
    [SerializeField] private bool _lookAtPlayerWhileAttacking = true;

    [Header("한 단계(돌진·공격·착지)를 기다리는 최대 시간")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseDashComboHash = Animator.StringToHash("UseDashCombo");

    private static readonly int UseAirAttackComboHash = Animator.StringToHash("UseAirAttackCombo");
    private static readonly int AirAttackComboStateHash = Animator.StringToHash("AirAttackCombo");
    private static readonly int JumpOutStateHash = Animator.StringToHash("JumpOut");

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        Animator.SetTrigger(UseDashComboHash);

        yield return DashUntilArrived();
        Animator.SetTrigger(UseAirAttackComboHash);
        yield return WaitUntilState(AirAttackComboStateHash, false);

        yield return WaitUntilState(JumpOutStateHash, _lookAtPlayerWhileAttacking);

        yield return WaitUntilCurrentState(JumpOutStateHash);
        yield return WaitWhileState(JumpOutStateHash);
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseDashComboHash);
        Animator.ResetTrigger(UseAirAttackComboHash);
        BossMove.Stop();
    }

    private IEnumerator DashUntilArrived()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!BossMove.Dash(_dashStopDistance) && Time.time < timeoutTime)
        {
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

    private IEnumerator WaitUntilState(int stateHash, bool lookAtPlayer)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (!IsInState(stateHash) && Time.time < timeoutTime)
        {
            if (lookAtPlayer)
            {
                BossMove.LookAtPlayer();
            }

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

    private bool IsInState(int stateHash)
    {
        if (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash) return true;

        return Animator.IsInTransition(0) && Animator.GetNextAnimatorStateInfo(0).shortNameHash == stateHash;
    }
}