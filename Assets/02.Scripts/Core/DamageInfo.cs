using UnityEngine;

// 맞은 쪽을 밀어내는 공격의 종류. 밀려나는 거리는 맞은 쪽이 종류에 따라 정한다.
public enum KnockbackType
{
    // 밀어내지 않는 공격
    None,

    // 한손검 차지(강) 공격
    Charge,

    // 쌍검 상태 기술인 회전 베기
    Spin,

    // 엘리트의 점프 내려찍기
    EliteSlam
}

public struct DamageInfo
{
    public float Damage;
    public Vector3 HitPoint;
    public Vector3 HitDirection;
    public bool IsDualBlade;

    // 강 공격처럼 대시 무적으로 피할 수 없는 공격인지. 맞는 쪽(플레이어)이 대시 무적 중에도 데미지를 받을지 정한다.
    public bool IgnoresDashInvincibility;

    // 맞은 쪽을 밀어내는 공격인지와 그 종류. 밀어내지 않는 공격은 None이다.
    // 밀려나는 방향은 HitDirection(공격자 → 맞은 쪽)이고, 거리와 넉백 여부는 맞은 쪽이 정한다.
    public KnockbackType Knockback;

    // 빨간 예고(패링 가능) 공격인지. 플레이어가 가드로 막을 때 스태미나를 더 소모한다.
    public bool IsParryable;

    public DamageInfo(
        float damage,
        Vector3 hitPoint,
        Vector3 hitDirection,
        bool isDualBlade,
        bool ignoresDashInvincibility = false,
        KnockbackType knockback = KnockbackType.None,
        bool isParryable = false
    )
    {
        Damage = damage;
        HitPoint = hitPoint;
        HitDirection = hitDirection;
        IsDualBlade = isDualBlade;
        IgnoresDashInvincibility = ignoresDashInvincibility;
        Knockback = knockback;
        IsParryable = isParryable;
    }
}
