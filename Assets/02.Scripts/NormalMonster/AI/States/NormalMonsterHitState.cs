// 일반 몬스터 Hit 상태. 일반 피격 경직 동안 행동을 멈춘다.
// 진입은 NormalMonsterHealth가 피해를 알리면 NormalMonsterAI.NotifyDamaged가 시킨다. 이동은 Chase 상태가 나가면서 이미 멈췄다.
// 경직은 피격 모션이 끝날 때까지다. 이 상태에 타이머를 따로 두지 않는다.
// TODO: 경직 시간(NormalMonsterStat.HitStaggerDuration)·연속 경직·경직 면역은 StaggerController를 만들면 그쪽이 관리한다.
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
        if (_ai.Animation.IsHitPlaying)
            return;

        // 피격 모션이 끝나면 Idle로 돌아가 타깃을 다시 찾는다.
        _ai.ChangeState(NormalMonsterStateType.Idle);
    }

    public void Exit()
    {
    }

    // 피격 모션을 처음부터 다시 재생한다. 이미 Hit 상태에서 또 맞았을 때 NormalMonsterAI가 호출한다.
    public void Restart()
    {
        _ai.Animation.PlayHit();
    }
}
