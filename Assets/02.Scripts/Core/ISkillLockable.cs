// 플레이어 스킬 종류. 보스가 모방해 잠그는 단위다.
public enum PlayerSkillSlot
{
    // 한손검 스킬 (회전 베기 → 도약 내려찍기)
    OneHand,

    // 쌍검 스킬 (분신 돌진 → 일괄 절단)
    DualBlade
}

// 보스가 플레이어 스킬을 모방해 잠그고 푸는 대상(플레이어)이 구현한다.
// 언제 잠그고 풀지는 보스(패턴 9)가 정하고, 잠긴 동안 스킬 입력을 막는 처리는 구현하는 쪽이 맡는다.
public interface ISkillLockable
{
    // slot 스킬을 쓰지 못하게 잠근다
    void LockSkill(PlayerSkillSlot slot);

    // slot 스킬 잠금을 푼다
    void UnlockSkill(PlayerSkillSlot slot);
}
