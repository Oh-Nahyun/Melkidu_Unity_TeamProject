// 사망: 진행 중이던 연출을 정리하고, 부활하기 전까지 움직이지 않는다
public class PlayerDeadState : PlayerStateBase
{
    public PlayerDeadState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.EndAttackPress();
        _context.PlayerHit.StartDeath();
        _context.PlayerTargeting.ReleaseLockOn();
        _context.PlayerGameFeel.ResetWeaponSwitch();
        _context.PlayerSound.StopWeaponSwitchSound();
        _context.PlayerSound.PlayDeath();
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();
    }
}
