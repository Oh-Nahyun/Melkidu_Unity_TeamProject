// 대기·걷기·달리기: 이동 입력으로 움직이고, 다른 행동이 끝나면 돌아오는 기본 상태
public class PlayerLocomotionState : PlayerStateBase
{
    public PlayerLocomotionState(PlayerStateContext context) : base(context)
    {
    }

    public override void Exit()
    {
        _context.PlayerTurn.StopTurn();
    }

    public override void Tick()
    {
        if (_context.PlayerCombat.IsComboTime)
        {
            _context.PlayerMovement.HoldPosition();
        }
        else
        {
            _context.PlayerMovement.Move(_context.PlayerInputReader.MoveInput, _context.PlayerInputReader.IsRunHeld);
        }

        _context.PlayerTurn.UpdateTurn(_context.PlayerMovement.IsMoving);

        if (_context.PlayerDualBlade.IsDualBladeTimeOver) _context.StateMachine.TryChangeState(PlayerState.WeaponSwitch);

        // 가드 키를 누른 채 다른 행동에서 돌아왔으면 새로 누른 것처럼 패링(재패링 잠금 중이면 가드)으로 들어간다
        if (_context.PlayerInputReader.IsGuardHeld && !_context.PlayerStamina.IsEmpty && !_context.IsGuardHoldBlocked)
        {
            PlayerState guardState = _context.PlayerParry.IsReparryLocked ? PlayerState.Guard : PlayerState.Parry;
            _context.StateMachine.TryChangeState(guardState);
        }
    }
}
