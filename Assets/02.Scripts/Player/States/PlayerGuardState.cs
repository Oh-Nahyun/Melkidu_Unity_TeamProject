// 가드: 가드 키를 떼거나 가드가 깨질 때까지 제자리에서 정면 공격을 막는다
public class PlayerGuardState : PlayerStateBase
{
    public PlayerGuardState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.EndAttackPress();
        _context.PlayerParry.BeginGuard();
        _context.PlayerStamina.BeginHold();
    }

    public override void Exit()
    {
        _context.PlayerParry.EndGuard();
        _context.PlayerStamina.EndHold();
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();
    }
}
