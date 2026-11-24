// 피격: 맞은 방향의 피격 애니메이션이 끝날 때까지 행동하지 않는다
public class PlayerHitState : PlayerStateBase
{
    public PlayerHitState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.EndAttackPress();
        _context.PlayerHit.StartHit(_context.LastHitDirection);
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();

        if (_context.PlayerHit.CheckHitFinished()) _context.StateMachine.TryChangeState(PlayerState.Locomotion);
    }
}
