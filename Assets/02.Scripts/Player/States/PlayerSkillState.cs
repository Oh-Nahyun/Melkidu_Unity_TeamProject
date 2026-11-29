// 한손검 스킬: 스킬 애니메이션이 끝날 때까지 무적 상태로 제자리에서 연출한다
public class PlayerSkillState : PlayerStateBase
{
    public PlayerSkillState(PlayerStateContext context) : base(context)
    {
    }

    public override void Enter()
    {
        _context.PlayerCombat.EndAttackPress();
        _context.PlayerMovement.BeginAttackRotation();
        _context.PlayerOneHandSkill.StartSkill();
        _context.PlayerGameFeel.StartSkill();
        _context.PlayerHealth.BeginSkillInvincible();
        _context.PlayerSound.StartSkillSound();
    }

    public override void Exit()
    {
        _context.PlayerGameFeel.EndSkill();
        _context.PlayerHealth.EndSkillInvincible();
        _context.PlayerSound.EndSkillSound();
    }

    public override void Tick()
    {
        _context.PlayerMovement.HoldPosition();

        if (_context.PlayerOneHandSkill.CheckSkillFinished()) _context.StateMachine.TryChangeState(PlayerState.Locomotion);
    }
}
