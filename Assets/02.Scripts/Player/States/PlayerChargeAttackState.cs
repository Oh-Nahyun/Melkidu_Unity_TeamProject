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
