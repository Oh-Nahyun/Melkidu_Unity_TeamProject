// 부활 후 일어나기: 일어나는 동안은 이동·행동 입력을 받지 않고, 클립이 끝나면 이동 상태로 돌아간다
public class PlayerReviveState : PlayerStateBase
{
    public PlayerReviveState(PlayerStateContext context) : base(context)
    {
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();

        if (_context.PlayerHit.CheckReviveFinished()) _context.StateMachine.TryChangeState(PlayerState.Locomotion);
    }
}
