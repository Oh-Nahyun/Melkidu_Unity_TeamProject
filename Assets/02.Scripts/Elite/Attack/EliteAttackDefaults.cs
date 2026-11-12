using UnityEngine;

// EliteAttack 의 7개 공격 형태 기획 기본값을 생성하고 관리하는 유틸리티 클래스.
public static class EliteAttackDefaults
{
    // 기획서 기준 공격 범위 기본값.
    // Attack1~7 순서: TwoCombo / RightSpin / Down / Horizontal / Up / ThreeCombo / LeftSpin.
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
        };
    }

    // 프리팹에 공격 범위가 저장되어 있지 않은 경우(Shape == Unset) 실행 시 기본값을 채운다.
    public static void ApplyMissingDefaults(EliteAttack.AttackData[] attacks, Object context = null)
    {
        if (attacks == null || attacks.Length == 0)
        {
            return;
        }

        EliteAttack.AttackData[] defaults = CreateDefaults();
        bool applied = false;

        for (int i = 0; i < attacks.Length && i < defaults.Length; i++)
        {
            if (attacks[i] == null || attacks[i].Shape != EliteAttack.AttackShape.Unset)
            {
                continue;
            }

            attacks[i] = defaults[i];
            applied = true;
        }

        if (applied)
        {
            Debug.LogWarning(
                "[EliteAttack] 공격 범위가 기획 기본값으로 저장되어 있지 않아 실행 중 기본값을 적용했습니다. " +
                "EliteAttack 우클릭 → '기획 기본값 적용 (공격 범위)' 실행 후 프리팹을 저장하세요.", context);
        }
    }
}
