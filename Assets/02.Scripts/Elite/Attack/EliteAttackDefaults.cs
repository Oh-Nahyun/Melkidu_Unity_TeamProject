// EliteAttackSet 의 공격 기획 기본값(Attack1 ~ Attack10)을 만드는 유틸리티 클래스. 새 EliteAttackSet 에셋의 초기값과 '기획 기본값 적용' 메뉴에서 쓴다.
public static class EliteAttackDefaults
{
    // 기획서 기준 공격 범위 기본값.
    // Attack1~10 순서: TwoCombo / RightSpin / Down / Horizontal / Up / ThreeCombo / LeftSpin / StoneThrow / EarthBeam / JumpSlam.
    // Attack8~10 은 땅 속성 공격으로 격노 풀에만 넣는다. 효과 프리팹은 에셋 참조라 여기서 정하지 않고 EliteAttackSet 에셋에서 지정한다.
    public static EliteAttack.AttackData[] CreateDefaults()
    {
        return new[]
        {
            // Attack1 TwoComboAttack: 바로 앞 2연타.
            new EliteAttack.AttackData
            {
                StateName = "Attack1",
                Shape = EliteAttack.AttackShape.ForwardCircle,
                Distance = 1.5f,
                Radius = 1.35f,
                Height = 1f,
            },

            // Attack2 RightSpinAttack: 자신 주변 한 바퀴.
            new EliteAttack.AttackData
            {
                StateName = "Attack2",
                Shape = EliteAttack.AttackShape.AroundSelf,
                Distance = 0f,
                Radius = 2.5f,
                Height = 1f,
            },

            // Attack3 DownAttack: 바로 앞 내려찍기.
            new EliteAttack.AttackData
            {
                StateName = "Attack3",
                Shape = EliteAttack.AttackShape.ForwardCircle,
                Distance = 1.7f,
                Radius = 1.4f,
                Height = 0.8f,
            },

            // Attack4 HorizontalAttack: 정면으로 날아가는 검기. (피할 수 있는 공격)
            new EliteAttack.AttackData
            {
                StateName = "Attack4",
                Shape = EliteAttack.AttackShape.Projectile,
                Distance = 0.6f,
                Radius = 1.1f,
                Height = 1f,
                ProjectileSpeed = 13f,
                ProjectileRange = 6f,
                Parryable = false,
            },

            // Attack5 UpAttack: 땅에서 솟아나는 원거리 공격.
            // 바로 앞 원(2.6m) 하나를 비워 두고 그 뒤를 친다. 2.6 + 지름(1.25 × 2) = 5.1m.
            new EliteAttack.AttackData
            {
                StateName = "Attack5",
                Shape = EliteAttack.AttackShape.ForwardCircle,
                Distance = 5.1f,
                Radius = 1.25f,
                Height = 1f,

                // 원 안쪽에서만 고른다. 근접 거리에서는 쓰지 않는다.
                MinUseDistance = 4f,
                MaxUseDistance = 6.2f,
            },

            // Attack6 ThreeComboAttack: 바로 앞 3연타.
            new EliteAttack.AttackData
            {
                StateName = "Attack6",
                Shape = EliteAttack.AttackShape.ForwardCircle,
                Distance = 1.6f,
                Radius = 1.5f,
                Height = 1f,
            },

            // Attack7 LeftSpinAttack: 자신 주변 한 바퀴.
            new EliteAttack.AttackData
            {
                StateName = "Attack7",
                Shape = EliteAttack.AttackShape.AroundSelf,
                Distance = 0f,
                Radius = 2.5f,
                Height = 1f,
            },
            // Attack8 StoneThrow: 왼손으로 돌을 던진다. 피해야 하는 원거리 공격.
            new EliteAttack.AttackData
            {
                StateName = "Attack8",
                Shape = EliteAttack.AttackShape.Projectile,
                Distance = 0.6f,
                Radius = 0.6f,
                Height = 1.1f,
                ProjectileSpeed = 16f,
                ProjectileRange = 10f,
                Parryable = false,
                MinUseDistance = 3f,
                MaxUseDistance = 9f,
                UseInNormal = false,
                UseInRage = true,
                VfxSource = EliteAttack.VfxAnchor.LeftHand,
                VfxDuration = 1f,
                ProjectilePierce = false,
            },
            // Attack9 EarthBeam: 무기 끝에서 정면으로 뻗는 땅 속성 광선. 피해야 하는 공격.
            new EliteAttack.AttackData
            {
                StateName = "Attack9",
                Shape = EliteAttack.AttackShape.Line,
                Damage = 30f,
                Distance = 1f,
                Radius = 0.8f,
                Height = 1.1f,
                ProjectileRange = 9f,
                Parryable = false,
                MinUseDistance = 2.5f,
                MaxUseDistance = 8f,
                UseInNormal = false,
                UseInRage = true,
                VfxSource = EliteAttack.VfxAnchor.WeaponTip,
                VfxDuration = 0.8f,
            },
            // Attack10 JumpSlam: 뛰어올라 내려찍으며 주변에 땅 가시를 솟게 한다.
            new EliteAttack.AttackData
            {
                StateName = "Attack10",
                Shape = EliteAttack.AttackShape.AroundSelf,
                Damage = 35f,
                Distance = 0f,
                Radius = 3.5f,
                Height = 1f,
                MaxUseDistance = 3.5f,
                UseInNormal = false,
                UseInRage = true,
                VfxSource = EliteAttack.VfxAnchor.Self,
                VfxDuration = 1.5f,
            },
        };
    }
}
