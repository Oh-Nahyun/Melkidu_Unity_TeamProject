using System.Collections.Generic;
using UnityEngine;

// EliteAttack 의 물리 충돌 판정 및 데미지 전달, 기즈모 시각화를 담당하는 헬퍼 클래스.
public static class EliteAttackHitbox
{
    // 공격 판정 범위 내 대상들에게 데미지를 입힌다.
    public static void DealDamage(Transform origin, EliteAttack.AttackData attack, LayerMask targetMask)
    {
        if (attack == null || attack.Shape == EliteAttack.AttackShape.Projectile)
        {
            return;
        }

        Vector3 center = GetHitCenter(origin, attack);
        Collider[] hits = Physics.OverlapSphere(center, attack.Radius, targetMask, QueryTriggerInteraction.Ignore);
        var damaged = new List<IDamageable>(hits.Length);

        foreach (Collider hit in hits)
        {
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null || damaged.Contains(damageable))
            {
                continue;
            }

            damaged.Add(damageable);
            damageable.TakeDamage(new DamageInfo(attack.Damage, hit.bounds.center, origin.forward, false));
        }
    }

    public static Vector3 GetHitCenter(Transform origin, EliteAttack.AttackData attack)
    {
        Vector3 center = origin.position + Vector3.up * attack.Height;

        if (attack.Shape == EliteAttack.AttackShape.AroundSelf)
        {
            return center;
        }

        return center + origin.forward * attack.Distance;
    }

    public static Vector3 GetProjectileOrigin(Transform origin, EliteAttack.AttackData attack)
    {
        return origin.position + Vector3.up * attack.Height + origin.forward * attack.Distance;
    }

    public static void DrawGizmos(Transform origin, EliteAttack.AttackData attack)
    {
        if (attack == null)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);

        switch (attack.Shape)
        {
            case EliteAttack.AttackShape.AroundSelf:
                Gizmos.DrawWireSphere(origin.position + Vector3.up * attack.Height, attack.Radius);
                break;

            case EliteAttack.AttackShape.Projectile:
                DrawProjectileGizmo(origin, attack);
                break;

            default:
                Gizmos.DrawWireSphere(GetHitCenter(origin, attack), attack.Radius);
                break;
        }
    }

    private static void DrawProjectileGizmo(Transform origin, EliteAttack.AttackData attack)
    {
        Vector3 start = GetProjectileOrigin(origin, attack);
        Vector3 end = start + origin.forward * attack.ProjectileRange;
        Vector3 right = origin.right * attack.Radius;

        Gizmos.DrawLine(start - right, end - right);
        Gizmos.DrawLine(start + right, end + right);
        Gizmos.DrawLine(start - right, start + right);
        Gizmos.DrawLine(end - right, end + right);
    }
}
