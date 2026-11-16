// 일반 몬스터 Attack 상태. 공격 한 번(예고 → 판정 → 후딜레이)이 끝날 때까지 머문다.
// 공격의 단계 진행과 판정은 NormalMonsterAttack이 한다. 이 상태는 시작시키고, 끝났는지 확인하고, 끊기면 그만두게 한다.
// 이동은 Chase 상태가 나가면서 이미 멈췄다.
public class NormalMonsterAttackState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterAttackState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // 공격하는 동안에는 방향을 바꾸지 않는다. 예고를 본 플레이어가 옆으로 피할 수 있게 하기 위해서다.
        _ai.Facing.SetTarget(null);

        // Chase 상태가 시작할 수 있는지 확인하고 넘기므로 보통은 시작된다.
        // 그래도 시작하지 못하면 다음 Tick에서 바로 Idle로 돌아간다.
        _ai.Attack.TryBegin();
    }

    public void Tick(float deltaTime)
    {
        if (_ai.Attack.IsAttacking)
            return;

        // 후딜레이까지 끝나면 Idle로 돌아가 타깃을 다시 찾는다. 타깃이 가까이 있으면 다시 쫓아가 공격한다.
        _ai.ChangeState(NormalMonsterStateType.Idle);
    }

    public void Exit()
    {
        // 피격·그로기·사망으로 중간에 끊겨도 판정과 예고 이펙트가 남지 않게 한다. 이미 끝난 공격이면 아무 일도 없다.
        _ai.Attack.Cancel();

        // 어떤 이유로 나가든 공격 토큰을 반납한다. 토큰이 새지 않게 여기서는 조건 없이 부른다.
        _ai.ReleaseAttackToken();
    }
}
