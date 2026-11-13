using UnityEngine;

public struct DamageInfo
{
    public float Damage;
    public Vector3 HitPoint;
    public Vector3 HitDirection;
    public bool IsDualBlade;

    // 강 공격처럼 대시 무적으로 피할 수 없는 공격인지. 맞는 쪽(플레이어)이 대시 무적 중에도 데미지를 받을지 정한다.
    public bool IgnoresDashInvincibility;

    public DamageInfo(
        float damage,
        Vector3 hitPoint,
        Vector3 hitDirection,
        bool isDualBlade,
        bool ignoresDashInvincibility = false
    )
    {
        Damage = damage;
        HitPoint = hitPoint;
        HitDirection = hitDirection;
        IsDualBlade = isDualBlade;
        IgnoresDashInvincibility = ignoresDashInvincibility;
    }
}