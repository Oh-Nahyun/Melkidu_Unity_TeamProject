// 가드 브레이크: 뒤로 밀려난 뒤 경직 시간이 끝날 때까지 행동하지 않는다
public class PlayerGuardBreakState : PlayerStateBase
{
    public PlayerGuardBreakState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerHit.StartGuardBreak(_context.LastHitDirection);
    }

    public override void Exit()
    {
        _context.PlayerHit.EndGuardBreak();
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();
        _context.PlayerMovement.ApplyKnockback(_context.PlayerHit.GetGuardBreakKnockback());

        if (_context.PlayerHit.CheckGuardBreakFinished()) _context.StateMachine.TryChangeState(PlayerState.Locomotion);
    }
}
