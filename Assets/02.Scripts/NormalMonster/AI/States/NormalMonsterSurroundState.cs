using UnityEngine;

// 일반 몬스터 Surround 상태. 타깃을 바라보며 주위를 둥글게 돌면서 공격 차례를 기다린다.
// 반경은 NormalMonsterStat의 최소·최대 맴돌기 거리 사이로 유지한다. 실제 이동은 NormalMonsterMove, 회전은 NormalMonsterFacing이 한다.
// 걷는 모션은 Walk2다. 들어올 때 켜고, 어떤 상태로 나가든 Exit에서 이동과 함께 끈다.
public class NormalMonsterSurroundState : INormalMonsterState
{
    // 타깃이 최대 맴돌기 거리보다 이 거리(m) 넘게 멀어지면 다시 쫓는다.
    // 맴도는 속도가 느려서 타깃이 달아나면 반경 보정만으로는 따라가지 못하기 때문이다.
    private const float LeaveMargin = 1f;

    private readonly NormalMonsterAI _ai;

    public NormalMonsterSurroundState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        _ai.Move.StartSurround(_ai.Target);
        _ai.Facing.SetTarget(_ai.Target);
        _ai.Animation.SetSurround(true);
    }

    public void Tick(float deltaTime)
    {
        if (!_ai.HasTarget)
        {
            _ai.ChangeState(NormalMonsterStateType.Idle);
            return;
        }

        if (IsTargetTooFar())
        {
            _ai.ChangeState(NormalMonsterStateType.Chase);
            return;
        }

        // TODO: 공용 관리자에게 공격 권한을 얻으면 Chase로 전환해 다가가 공격한다.
        //       동시 공격 수 제한은 공용 관리자가 담당한다. 이 상태는 권한을 요청만 한다.
    }

    public void Exit()
    {
        _ai.Move.Stop();
        _ai.Animation.SetSurround(false);
    }

    // 높이 차이를 뺀 수평 거리로 잰다.
    private bool IsTargetTooFar()
    {
        Vector3 toTarget = _ai.Target.position - _ai.transform.position;
        toTarget.y = 0f;

        float leaveDistance = _ai.Stat.SurroundMaxDistance + LeaveMargin;
        return toTarget.sqrMagnitude > leaveDistance * leaveDistance;
    }
}
