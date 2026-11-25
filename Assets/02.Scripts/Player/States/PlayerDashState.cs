// 대시: 입력 방향으로 정해진 거리를 이동하고, 대시 애니메이션이 끝나면 이동 상태로 돌아간다
public class PlayerDashState : PlayerStateBase
{
    public PlayerDashState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.EndAttackPress();
        _context.PlayerMovement.BeginAttackRotation();
        _context.PlayerDash.StartDash(_context.PlayerInputReader.MoveInput);
        _context.PlayerHealth.ApplyDashInvincible();
        _context.PlayerStamina.ConsumeDash();
        _context.PlayerSound.PlayDash();
    }

    public override void Exit()
    {
        _context.PlayerDash.EndDash();
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();
        _context.PlayerMovement.ApplyDisplacement(_context.PlayerDash.GetDashMotion());

        if (_context.PlayerDash.CheckDashFinished()) _context.StateMachine.TryChangeState(PlayerState.Locomotion);
    }
}
