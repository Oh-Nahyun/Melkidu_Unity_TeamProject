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

    // 타격이 들어간 뒤에는 대시·패링·가드로 공격을 끊을 수 있다
    public override bool CanCancelTo(PlayerState nextState)
    {
        return _context.PlayerCombat.IsHitTimingPassed
            && nextState is PlayerState.Dash or PlayerState.Parry or PlayerState.Guard;
    }
}
