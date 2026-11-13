using System.Collections.Generic;
using UnityEngine;

// EliteAttack 의 물리 충돌 판정 및 데미지 전달, 기즈모 시각화를 담당하는 헬퍼 클래스.
public static class EliteAttackHitbox
{
    // 공격 판정 범위 내 대상들에게 데미지를 입힌다.
    // 투사체(EliteSwordWave)와 낫 궤적(EliteWeaponTrace)은 닿는 순간 각자 데미지를 주므로 여기서는 다루지 않는다.
    public static void DealDamage(Transform origin, EliteAttackData attack, LayerMask targetMask)
    {
        if (attack == null
            || attack.Shape == EliteAttack.AttackShape.Projectile
            || attack.Shape == EliteAttack.AttackShape.WeaponTrace)
        {
            return;
        }

        Collider[] hits = Overlap(origin, attack, targetMask);
        var damaged = new List<IDamageable>(hits.Length);

        foreach (Collider hit in hits)
        {
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null || damaged.Contains(damageable))
            {
                continue;
            }

            damaged.Add(damageable);
            damageable.TakeDamage(new DamageInfo(attack.Damage, hit.bounds.center, origin.forward, false, attack.IsHeavy));
        }
    }

    // 빔(Line)은 레인 전체를 캡슐로, 나머지는 판정 중심의 구로 검사한다.
    private static Collider[] Overlap(Transform origin, EliteAttackData attack, LayerMask targetMask)
    {
        if (attack.Shape == EliteAttack.AttackShape.Line)
        {
            Vector3 start = GetProjectileOrigin(origin, attack);
            Vector3 end = GetAttackEnd(origin, attack);
            return Physics.OverlapCapsule(start, end, attack.Radius, targetMask, QueryTriggerInteraction.Ignore);
        }

        return Physics.OverlapSphere(GetHitCenter(origin, attack), attack.Radius, targetMask, QueryTriggerInteraction.Ignore);
    }

    // 공격이 향하는 끝점. 투사체·빔은 레인 끝, 나머지는 판정 중심에서 정면으로 조금 나간 점(효과 방향용)이다.
    public static Vector3 GetAttackEnd(Transform origin, EliteAttackData attack)
    {
        if (IsLane(attack))
        {
            return GetProjectileOrigin(origin, attack) + origin.forward * attack.ProjectileRange;
        }

        return GetHitCenter(origin, attack) + origin.forward;
    }

    // 정면으로 뻗는 레인 모양 공격(투사체, 빔)인지. 예고 표시와 기즈모를 레인으로 그린다.
    public static bool IsLane(EliteAttackData attack)
    {
        return attack.Shape == EliteAttack.AttackShape.Projectile || attack.Shape == EliteAttack.AttackShape.Line;
    }

    public static Vector3 GetHitCenter(Transform origin, EliteAttackData attack)
    {
        Vector3 center = origin.position + Vector3.up * attack.Height;

        if (attack.Shape == EliteAttack.AttackShape.AroundSelf)
        {
            return center;
        }

        return center + origin.forward * attack.Distance;
    }

    public static Vector3 GetProjectileOrigin(Transform origin, EliteAttackData attack)
    {
        return origin.position + Vector3.up * attack.Height + origin.forward * attack.Distance;
    }

    public static void DrawGizmos(Transform origin, EliteAttackData attack)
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
            case EliteAttack.AttackShape.Line:
                DrawProjectileGizmo(origin, attack);
                break;

            // 낫 궤적은 고정된 범위가 없다. 기준점은 DrawTraceGizmos 가 그린다.
            case EliteAttack.AttackShape.WeaponTrace:
                break;

            default:
                Gizmos.DrawWireSphere(GetHitCenter(origin, attack), attack.Radius);
                break;
        }
    }

    // 낫 궤적 기준점과 판정 두께를 그린다. 기준점을 낫 모양에 맞게 놓았는지 확인하는 용도다.
    public static void DrawTraceGizmos(Transform[] points, float radius)
    {
        if (points == null)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        Transform previous = null;

        foreach (Transform point in points)
        {
            if (point == null)
            {
                continue;
            }

            Gizmos.DrawWireSphere(point.position, radius);

            if (previous != null)
            {
                Gizmos.DrawLine(previous.position, point.position);
            }

            previous = point;
        }
    }

    private static void DrawProjectileGizmo(Transform origin, EliteAttackData attack)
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
