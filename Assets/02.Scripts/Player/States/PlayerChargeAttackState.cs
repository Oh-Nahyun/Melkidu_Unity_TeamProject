// 강공격: 공격 애니메이션의 종료 이벤트가 올 때까지 제자리에서 공격한다
public class PlayerChargeAttackState : PlayerStateBase
{
    public PlayerChargeAttackState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.StartChargeAttack();
        _context.PlayerMovement.BeginAttackRotation();
        _context.PlayerParry.BeginAttackParry();
    }

    public override void Exit()
    {
        _context.PlayerCombat.EndAttack();
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();

        int parriedCount = _context.PlayerParry.TryParryDuringAttack();
        if (parriedCount > 0 && !_context.PlayerParry.IsAttackParrySucceeded)
        {
            _context.PlayerParry.MarkAttackParrySucceeded();
            _context.PlayerHealth.ApplyAttackParryReward();
            _context.PlayerDualBlade.ApplyParryReward(_context.PlayerParry.SucceededTier);
        }
    }

    // 타격이 들어간 뒤에는 대시·패링·가드로 공격을 끊을 수 있다
    public override bool CanCancelTo(PlayerState nextState)
    {
        return _context.PlayerCombat.IsHitTimingPassed
            && nextState is PlayerState.Dash or PlayerState.Parry or PlayerState.Guard;
    }
}
