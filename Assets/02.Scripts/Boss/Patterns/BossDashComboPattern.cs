using System.Collections;
using UnityEngine;

/// <summary>
/// 보스 패턴 2 : 플레이어에게 돌진한 뒤 연속 공격하고, 공격이 끝난 자리에 착지한다
/// </summary>
public class BossDashComboPattern : BossPatternBase
{
    [Header("돌진을 멈추는 플레이어와의 거리")]
    [SerializeField, Min(0f)] private float _dashStopDistance = 3f;

    [Header("연속 공격 중 플레이어를 바라볼지 여부")]
    [SerializeField] private bool _lookAtPlayerWhileAttacking = true;

    [Header("한 단계(돌진·공격·착지)를 기다리는 최대 시간 (애니메이션이 넘어가지 않을 때의 안전장치)")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseDashComboHash = Animator.StringToHash("UseDashCombo");

    /// <summary>
    /// 보스 애니메이터 상태 해쉬값. DashBeforeAirAttack → AirAttackCombo → JumpOut 순서로 Exit Time에 따라 넘어간다
    /// </summary>
    private static readonly int AirAttackComboStateHash = Animator.StringToHash("AirAttackCombo");

    private static readonly int JumpOutStateHash = Animator.StringToHash("JumpOut");

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        Animator.SetTrigger(UseDashComboHash);

        // 1. 돌진 : 연속 공격 애니메이션으로 넘어가기 전까지 플레이어에게 다가간다
        yield return DashUntilAttack();

        // 2. 연속 공격 : 공격 애니메이션이 끝나 착지(JumpOut)로 넘어갈 때까지 기다린다
        yield return WaitUntilState(JumpOutStateHash, _lookAtPlayerWhileAttacking);

        // 3. 착지 : 이동 없이 공격이 끝난 자리에서 착지 애니메이션을 재생하고, Idle로 돌아갈 때까지 기다린다
        yield return WaitUntilCurrentState(JumpOutStateHash);
        yield return WaitWhileState(JumpOutStateHash);
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseDashComboHash);
        BossMove.Stop();
    }

    /// <summary>
    /// 연속 공격 상태로 넘어가기 시작할 때까지 매 프레임 돌진한다. 플레이어 앞에 도착하면 그 자리에서 멈춘다
    /// </summary>
    private IEnumerator DashUntilAttack()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;
        bool hasArrived = false;

        while (!IsInState(AirAttackComboStateHash) && Time.time < timeoutTime)
        {
            if (!hasArrived)
            {
                hasArrived = BossMove.Dash(_dashStopDistance);
            }

            yield return null;
        }
    }

    /// <summary>
    /// 해당 상태로 넘어가는 전환이 끝나 그 상태가 현재 상태가 될 때까지 기다린다
    /// </summary>
    private IEnumerator WaitUntilCurrentState(int stateHash)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash != stateHash && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    /// <summary>
    /// 해당 상태가 현재 상태이거나 그 상태로 넘어가는 중이 될 때까지 기다린다
    /// </summary>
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

    /// <summary>
    /// 해당 상태에서 다른 상태로 넘어갈 때까지 기다린다
    /// </summary>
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

    /// <summary>
    /// 해당 상태가 현재 재생 중이거나, 그 상태로 넘어가는 중인지 확인한다
    /// </summary>
    private bool IsInState(int stateHash)
    {
        if (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == stateHash) return true;

        return Animator.IsInTransition(0) && Animator.GetNextAnimatorStateInfo(0).shortNameHash == stateHash;
    }
}