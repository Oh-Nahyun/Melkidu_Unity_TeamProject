// 무기 전환: 쌍검으로 바꿀 때는 제자리에서 전신으로, 한손검으로 돌아올 때는 상체만 연출하며 이동할 수 있다
public class PlayerWeaponSwitchState : PlayerStateBase
{
    public PlayerWeaponSwitchState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.EndAttackPress();
        _context.PlayerDualBlade.StartWeaponSwitch();
        _context.PlayerGameFeel.StartWeaponSwitch(_context.PlayerDualBlade.IsDualBladeMode);
        if (_context.PlayerDualBlade.IsDualBladeMode) _context.PlayerSound.PlayWeaponSwitchEnergy();
        // Todo: 무기 돌아올 때 무적 어떻게 할 지 논의 필요
        _context.PlayerHealth.BeginWeaponSwitchInvincible();
    }

    public override void Exit()
    {
        _context.PlayerHealth.EndWeaponSwitchInvincible();
        _context.PlayerDualBlade.EndWeaponSwitch();
        _context.PlayerGameFeel.EndWeaponSwitch(_context.PlayerDualBlade.IsDualBladeMode);

        // 쌍검 모드에 들어가면 쌍검 스킬 사용권을 채우고, 한손검으로 돌아가면 없앤다
        if (_context.PlayerDualBlade.IsDualBladeMode) _context.PlayerDualBladeSkill.Recharge();
        else _context.PlayerDualBladeSkill.ResetCharge();
    }

    public override void Tick()
    {
        if (_context.PlayerDualBlade.IsDualBladeMode)
        {
            _context.PlayerMovement.HoldPosition();
        }
        else
        {
            _context.PlayerMovement.Move(_context.PlayerInputReader.MoveInput, _context.PlayerInputReader.IsRunHeld);
        }

        if (_context.PlayerDualBlade.CheckWeaponSwitchFinished())
        {
            _context.StateMachine.TryChangeState(PlayerState.Locomotion);
        }
    }
}
