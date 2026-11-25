// 연격: 공격 애니메이션의 종료 이벤트가 올 때까지 제자리에서 공격한다
public class PlayerComboAttackState : PlayerStateBase
{
    public PlayerComboAttackState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.StartComboAttack(_context.PlayerDualBlade.IsDualBladeMode);
        _context.PlayerMovement.BeginAttackRotation();
    }

    public override void Exit()
    {
        _context.PlayerCombat.EndAttack();
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();
    }
}
