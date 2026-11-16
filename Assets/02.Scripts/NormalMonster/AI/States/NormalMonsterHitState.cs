using UnityEngine;

// 일반 몬스터 Hit 상태. 피격 경직 동안 행동을 멈춘다.
// 진입은 NormalMonsterHealth가 피해를 알리면 NormalMonsterAI.NotifyDamaged가 시킨다. 이동은 Chase 상태가 나가면서 이미 멈췄다.
// 경직 시간·연속 경직·경직 면역은 NormalMonsterStagger가 정한다. 이 상태는 끝나는 시각까지 기다리기만 한다.
// 피격 모션(NormalMonster_Hit)은 경직보다 길어서, 경직이 끝나면 모션을 끊고 Locomotion으로 돌려보낸다.
public class NormalMonsterHitState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterHitState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        Restart();
    }

    public void Tick(float deltaTime)
    {
        if (Time.time < _ai.Stagger.StaggerEndTime)
            return;

        // 경직이 끝나면 피격 모션을 끊고 Idle로 돌아가 타깃을 다시 찾는다.
        _ai.Animation.StopHit();
        _ai.ChangeState(NormalMonsterStateType.Idle);
    }

    public void Exit()
    {
        // 넉백·그로기·사망으로 중간에 끊겨도 경직이 끝난 시각을 남겨야 연속 경직을 바르게 센다.
        _ai.Stagger.End(Time.time);
    }

    // 피격 모션을 처음부터 다시 재생한다. 이미 Hit 상태에서 또 맞았을 때 NormalMonsterAI가 호출한다.
    public void Restart()
    {
        _ai.Animation.PlayHit();
    }
}
