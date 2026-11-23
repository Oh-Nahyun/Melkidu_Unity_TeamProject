// 일반 몬스터 Spawn 상태. 활성화 직후 땅에서 올라오는 소환 모션을 재생하고, 끝날 때까지 아무 행동도 하지 않는다.
// NormalMonsterAI의 초기 상태라 씬 배치 몬스터는 첫 Update에서, 풀에서 꺼낸 몬스터는 BeginSpawn으로 바로 들어온다.
// 이 상태에서는 타깃을 찾지 않으므로 이동·공격을 시작하지 않고, NormalMonsterAI가 사망 말고는 다른 전환을 막는다.
// 소환 중에는 피해를 받지 않는다(NormalMonsterHealth가 NormalMonsterAI.IsSpawning으로 확인).
public class NormalMonsterSpawnState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    public NormalMonsterSpawnState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    public void Enter()
    {
        // 풀에서 다시 나온 몬스터에 이전 타깃이 남아 있으면 소환 중에 그쪽으로 돌기 때문에 비운다.
        _ai.Facing.SetTarget(null);
        _ai.Animation.PlaySpawn();

        // 멀리서도 등장 위치를 알아보도록 소환 지점에서 빛기둥을 솟게 한다.
        _ai.PlaySpawnPillar();
    }

    public void Tick(float deltaTime)
    {
        if (_ai.Animation.IsSpawnPlaying)
            return;

        // 소환 모션이 끝나면 Idle로 가서 타깃을 찾기 시작한다.
        _ai.ChangeState(NormalMonsterStateType.Idle);
    }

    public void Exit()
    {
        // 소환이 끝난 순간부터 등장 연출 시간 동안 공격하지 않는다. 사망으로 나가도 영향이 없다.
        _ai.BeginPostSpawnAttackDelay();
    }
}
