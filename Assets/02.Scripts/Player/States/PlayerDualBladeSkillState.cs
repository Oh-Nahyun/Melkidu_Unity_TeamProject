// 쌍검 스킬 (분신 연속 돌진): 이동은 쌍검 스킬이 정한 경로를 따르고, 입력으로는 움직이지 않는다
public class PlayerDualBladeSkillState : PlayerStateBase
{
    public PlayerDualBladeSkillState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.EndAttackPress();
        _context.PlayerDualBladeSkill.StartSkill(_context.PlayerCamera.Forward);
        _context.PlayerHealth.BeginSkillInvincible();
        _context.PlayerCamera.DisableLockOn();
    }

    public override void Exit()
    {
        _context.PlayerDualBladeSkill.EndSkill();
        _context.PlayerGameFeel.EndDualBladeSkill();
        _context.PlayerHealth.EndSkillInvincible();
        _context.PlayerCamera.EnableLockOn();
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();
        _context.PlayerDualBladeSkill.UpdateSkill();

        if (_context.PlayerDualBladeSkill.CheckSkillFinished()) _context.StateMachine.TryChangeState(PlayerState.Locomotion);
    }
}
