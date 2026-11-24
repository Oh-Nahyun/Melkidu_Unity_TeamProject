// 패링: 판정 시간 동안 주변의 패링 가능한 공격을 받아치고, 판정이 끝나면 가드나 이동 상태로 넘어간다
public class PlayerParryState : PlayerStateBase
{
    public PlayerParryState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.EndAttackPress();
        _context.PlayerParry.BeginParry();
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

        int parriedCount = _context.PlayerParry.TryParry();
        if (parriedCount > 0)
        {
            if (!_context.PlayerParry.IsParrySucceeded) _context.PlayerParry.PlayParrySuccess();

            for (int i = 0; i < parriedCount; i++)
            {
                _context.PlayerHealth.ApplyParryReward();
                _context.PlayerDualBlade.ApplyParryReward();
            }
        }

        // 패링 성공 후에는 무적이 끝나는 순간부터 다음 행동을 할 수 있다
        if (_context.PlayerParry.IsParrySucceeded)
        {
            if (_context.PlayerParry.ParrySuccessElapsed >= _context.PlayerHealth.ParryInvincibleDuration) EndParrySuccess();
            return;
        }

        if (_context.PlayerParry.IsParryWindowOver) _context.StateMachine.TryChangeState(GetGuardOrLocomotion());
    }

    // 패링 성공 후 무적이 끝났을 때. 가드 키를 누르고 있으면 가드로, 아니면 이동 상태로 돌아간다
    private void EndParrySuccess()
    {
        PlayerState nextState = _context.PlayerInputReader.IsGuardHeld ? GetGuardOrLocomotion() : PlayerState.Locomotion;
        _context.StateMachine.TryChangeState(nextState);
    }

    // 패링이 끝난 뒤 가드 키를 누르고 있을 때 갈 상태. 스태미나가 0이면 가드로 버틸 수 없어 이동 상태로 돌아간다.
    // 이때는 키를 다시 눌러야 패링·가드에 들어가게 해, 회복되자마자 다시 들어가는 것을 막는다
    private PlayerState GetGuardOrLocomotion()
    {
        if (!_context.PlayerStamina.IsEmpty) return PlayerState.Guard;

        _context.IsGuardHoldBlocked = true;
        return PlayerState.Locomotion;
    }
}
