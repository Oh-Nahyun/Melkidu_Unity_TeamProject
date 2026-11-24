using UnityEngine;

// 일반 몬스터 Knockback 상태. 넉백 모션(NormalMonster_Knockback)을 재생하며 뒤로 밀려나고, 모션이 끝나면 복귀한다.
// 진입은 넉백 공격(DamageInfo.Knockback)에 맞았을 때 NormalMonsterAI가 시킨다. 그로기 중에는 들어오지 않는다.
// 밀려나는 방향과 거리는 NormalMonsterAI가 Prepare로 먼저 넣어 준다. 실제 이동은 NormalMonsterMove가 한다.
public class NormalMonsterKnockbackState : INormalMonsterState
{
    private readonly NormalMonsterAI _ai;

    // 다음 넉백에서 밀려날 수평 방향과 거리(m).
    private Vector3 _direction;
    private float _distance;

    public NormalMonsterKnockbackState(NormalMonsterAI ai)
    {
        _ai = ai;
    }

    // 다음 넉백의 방향과 거리를 정한다. 상태로 들어가거나 Restart를 부르기 전에 호출한다.
    public void Prepare(Vector3 direction, float distance)
    {
        _direction = direction;
        _distance = distance;
    }

    public void Enter()
    {
        Restart();
    }

    public void Tick(float deltaTime)
    {
        if (_ai.Move.IsKnockedBack || _ai.Animation.IsKnockbackPlaying)
            return;

        // 밀려나기와 넉백 모션이 모두 끝나면 잠시 공격하지 않도록 막고, Idle로 돌아가 타깃을 다시 찾는다.
        // 사망 등으로 중간에 끊긴 경우는 여기까지 오지 않으므로 막지 않는다.
        _ai.BlockAttackFor(_ai.Stat.KnockbackAttackRecoveryTime);
        _ai.ChangeState(NormalMonsterStateType.Idle);
    }

    public void Exit()
    {
        // 사망 등으로 중간에 끊기면 남은 밀려나기를 멈춘다.
        _ai.Move.Stop();
    }

    // 넉백을 처음부터 다시 한다. 넉백 중에 또 넉백 공격에 맞았을 때 NormalMonsterAI가 호출한다.
    public void Restart()
    {
        _ai.Animation.PlayKnockback();
        _ai.Move.StartKnockback(_direction, _distance);
        _ai.PlayKnockbackSound();
        _ai.PlayKnockbackEffect(_direction);
    }
}
