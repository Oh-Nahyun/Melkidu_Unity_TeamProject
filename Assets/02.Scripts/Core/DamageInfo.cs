using UnityEngine;

public struct DamageInfo
{
    public float Damage;
    public Vector3 HitPoint;
    public Vector3 HitDirection;
    public bool IsDualBlade;

    public DamageInfo(
        float damage,
        Vector3 hitPoint,
        Vector3 hitDirection,
        bool isDualBlade
    )
    {
        Damage = damage;
        HitPoint = hitPoint;
        HitDirection = hitDirection;
        IsDualBlade = isDualBlade;
    }
}