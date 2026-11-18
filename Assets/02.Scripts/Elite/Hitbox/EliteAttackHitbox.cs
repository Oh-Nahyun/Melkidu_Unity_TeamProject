using System.Collections.Generic;
using UnityEngine;

// EliteAttack 의 범위 판정·데미지와 판정 위치 계산. 공격 데이터 수치는 엘리트 크기 1 기준이라 sizeScale 을 곱한다.
public static class EliteAttackHitbox
{
    // 이보다 짧은 방향 벡터는 방향을 정할 수 없는 것으로 본다(대상이 엘리트 중심에 겹쳐 있을 때).
    private const float MinDirectionSqr = 0.0001f;

    // 범위 안 대상을 매 프레임 찾을 때(원거리 범위 공격 패링) 할당 없이 쓰는 버퍼.
    private const int MaxAreaTargets = 8;
    private static readonly Collider[] AreaTargets = new Collider[MaxAreaTargets];

    // 투사체·낫 궤적은 닿는 순간 각자 데미지를 주므로 여기서 다루지 않는다.
    // damaged 를 넘기면 같은 타격의 다른 판정과 맞힌 대상을 공유해 두 번 맞지 않게 한다.
    public static void DealDamage(
        Transform origin,
        EliteAttackData attack,
        LayerMask targetMask,
        float sizeScale,
        List<IDamageable> damaged = null
    )
    {
        if (attack == null
            || attack.Shape == EliteAttack.AttackShape.Projectile
            || attack.Shape == EliteAttack.AttackShape.WeaponTrace)
        {
            return;
        }

        Collider[] hits = Overlap(origin, attack, targetMask, sizeScale);
        damaged ??= new List<IDamageable>(hits.Length);

        foreach (Collider hit in hits)
        {
            if (attack.Shape == EliteAttack.AttackShape.Fan && !IsInFan(origin, attack, hit.bounds, sizeScale))
            {
                continue;
            }

            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null || damaged.Contains(damageable))
            {
                continue;
            }

            damaged.Add(damageable);
            damageable.TakeDamage(new DamageInfo(
                attack.Damage,
                hit.bounds.center,
                GetHitDirection(origin, attack, hit.bounds.center),
                false,
                attack.IsHeavy,
                attack.Knockback,
                attack.Parryable
            ));
        }
    }

    // AroundSelf 는 엘리트 중심에서 바깥으로, 나머지는 엘리트 정면 방향이다.
    private static Vector3 GetHitDirection(Transform origin, EliteAttackData attack, Vector3 hitPoint)
    {
        if (attack.Shape != EliteAttack.AttackShape.AroundSelf)
        {
            return origin.forward;
        }

        Vector3 outward = hitPoint - origin.position;
        outward.y = 0f;
        return outward.sqrMagnitude > MinDirectionSqr ? outward.normalized : origin.forward;
    }

    // 범위 공격(원·부채꼴·빔)의 판정 범위 안에 있는 첫 대상을 찾는다. 낫 궤적·투사체는 찾지 않는다.
    public static bool TryFindTargetInArea(
        Transform origin,
        EliteAttackData attack,
        LayerMask targetMask,
        float sizeScale,
        out Bounds targetBounds
    )
    {
        targetBounds = default;
        if (attack == null || !UsesArea(attack))
            return false;

        float radius = attack.Radius * sizeScale;
        int count;

        if (attack.Shape == EliteAttack.AttackShape.Line)
        {
            Vector3 start = GetProjectileOrigin(origin, attack, sizeScale);
            Vector3 end = GetAttackEnd(origin, attack, sizeScale);
            count = Physics.OverlapCapsuleNonAlloc(start, end, radius, AreaTargets, targetMask, QueryTriggerInteraction.Ignore);
        }
        else
        {
            Vector3 center = GetHitCenter(origin, attack, sizeScale);
            count = Physics.OverlapSphereNonAlloc(center, radius, AreaTargets, targetMask, QueryTriggerInteraction.Ignore);
        }

        for (int i = 0; i < count; i++)
        {
            Bounds bounds = AreaTargets[i].bounds;
            if (attack.Shape == EliteAttack.AttackShape.Fan && !IsInFan(origin, attack, bounds, sizeScale))
                continue;

            targetBounds = bounds;
            return true;
        }

        return false;
    }

    // 판정 범위로 맞히는 공격인지 (낫 궤적·투사체·형태 없음이 아닌 공격).
    public static bool UsesArea(EliteAttackData attack)
    {
        switch (attack.Shape)
        {
            case EliteAttack.AttackShape.ForwardCircle:
            case EliteAttack.AttackShape.AroundSelf:
            case EliteAttack.AttackShape.Line:
            case EliteAttack.AttackShape.Fan:
                return true;
            default:
                return false;
        }
    }

    private static Collider[] Overlap(Transform origin, EliteAttackData attack, LayerMask targetMask, float sizeScale)
    {
        float radius = attack.Radius * sizeScale;

        if (attack.Shape == EliteAttack.AttackShape.Line)
        {
            Vector3 start = GetProjectileOrigin(origin, attack, sizeScale);
            Vector3 end = GetAttackEnd(origin, attack, sizeScale);
            return Physics.OverlapCapsule(start, end, radius, targetMask, QueryTriggerInteraction.Ignore);
        }

        return Physics.OverlapSphere(GetHitCenter(origin, attack, sizeScale), radius, targetMask, QueryTriggerInteraction.Ignore);
    }

    // 대상 두께만큼 각도에 여유를 준다. 거리는 앞선 구 검사가 거른다.
    private static bool IsInFan(Transform origin, EliteAttackData attack, Bounds bounds, float sizeScale)
    {
        Vector3 toTarget = bounds.center - GetHitCenter(origin, attack, sizeScale);
        toTarget.y = 0f;

        float distance = toTarget.magnitude;
        float extent = Mathf.Max(bounds.extents.x, bounds.extents.z);
        if (distance <= extent)
        {
            return true;
        }

        Vector3 forward = origin.forward;
        forward.y = 0f;

        float angle = Vector3.Angle(forward, toTarget);
        float margin = Mathf.Asin(extent / distance) * Mathf.Rad2Deg;
        return angle <= attack.FanAngle * 0.5f + margin;
    }

    // 투사체·빔은 레인 끝, 나머지는 효과 방향용으로 판정 중심 앞의 점이다.
    public static Vector3 GetAttackEnd(Transform origin, EliteAttackData attack, float sizeScale)
    {
        if (IsLane(attack))
        {
            return GetProjectileOrigin(origin, attack, sizeScale) + origin.forward * (attack.ProjectileRange * sizeScale);
        }

        return GetHitCenter(origin, attack, sizeScale) + origin.forward;
    }

    public static bool IsLane(EliteAttackData attack)
    {
        return attack.Shape == EliteAttack.AttackShape.Projectile || attack.Shape == EliteAttack.AttackShape.Line;
    }

    public static Vector3 GetHitCenter(Transform origin, EliteAttackData attack, float sizeScale)
    {
        Vector3 center = origin.position + Vector3.up * (attack.Height * sizeScale);

        if (attack.Shape == EliteAttack.AttackShape.AroundSelf)
        {
            return center;
        }

        return center + origin.forward * (attack.Distance * sizeScale);
    }

    public static Vector3 GetProjectileOrigin(Transform origin, EliteAttackData attack, float sizeScale)
    {
        return origin.position
            + Vector3.up * (attack.Height * sizeScale)
            + origin.forward * (attack.Distance * sizeScale);
    }
}
