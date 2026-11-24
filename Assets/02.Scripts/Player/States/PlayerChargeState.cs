// 강공격 준비: 걸으며 힘을 모으고, 준비가 끝난 뒤부터 스태미나를 쓴다
public class PlayerChargeState : PlayerStateBase
{
    public PlayerChargeState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.StartCharge();
        _context.PlayerStamina.BeginHold();
    }

    public override void Exit()
    {
        _context.PlayerCombat.EndCharge();
        _context.PlayerStamina.EndHold();
    }

    public override void Tick()
    {
        _context.PlayerMovement.Move(_context.PlayerInputReader.MoveInput, false);
        _context.PlayerCombat.UpdateCharge();

        // 준비 중에는 회복만 멈추고, 준비가 끝난 뒤부터 스태미나를 쓴다
        if (!_context.PlayerCombat.IsChargeReady) return;

        _context.PlayerStamina.ConsumeCharge();

        if (!_context.PlayerStamina.IsEmpty) return;

        _context.PlayerCombat.EndAttackPress();
        _context.StateMachine.TryChangeState(PlayerState.Locomotion);
    }
}
