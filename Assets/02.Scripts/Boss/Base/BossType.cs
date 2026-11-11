/// <summary>
/// 보스 상태 목록
/// </summary>
public enum BossState
{
    Spawn,
    Combat,
    Groggy,
    PhaseTransition,
    Dead
}

/// <summary>
/// 보스 페이즈 목록
/// </summary>
public enum BossPhase
{
    Phase1,
    Phase2
}

/// <summary>
/// 보스 패턴 목록
/// </summary>
public enum BossPatternType
{
    None,
    ComboAttack, // Phase 1
    DashCombo,
    SlamAttack,
    StealthSlam,
    DodgeSwordThrow,
    StealthDodge,
    Whirlwind, // Phase 2
    JumpAirSlash,
    SkillCopy
}