using System.Collections.Generic;
using UnityEngine;

// EliteAttack 의 물리 충돌 판정 및 데미지 전달, 기즈모 시각화를 담당하는 헬퍼 클래스.
// 공격 데이터의 거리·반지름·높이·사거리는 엘리트 크기 1 기준이다. sizeScale(EliteRig.SizeScale)을 곱해 실제 크기로 바꾼다.
public static class EliteAttackHitbox
{
    // 부채꼴 기즈모의 호를 나누는 선분 수.
    private const int FanGizmoSegments = 16;

    // 이보다 짧은 방향 벡터는 방향을 정할 수 없는 것으로 본다(대상이 엘리트 중심에 겹쳐 있을 때).
    private const float MinDirectionSqr = 0.0001f;

    // 공격 판정 범위 내 대상들에게 데미지를 입힌다.
    // 투사체(EliteSwordWave)와 낫 궤적(EliteWeaponTrace)은 닿는 순간 각자 데미지를 주므로 여기서는 다루지 않는다.
    // damaged 를 넘기면 그 목록에 이미 있는 대상은 건너뛰고, 새로 맞힌 대상을 목록에 더한다.
    // 같은 타격의 다른 판정(낫 궤적)과 맞힌 대상을 공유해 한 대상이 두 번 맞지 않게 할 때 쓴다.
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
                attack.Knockback
            ));
        }
    }

    // 맞은 쪽이 밀려나고 피격 모션을 고르는 방향(공격자 → 맞은 쪽, 수평).
    // 엘리트 둘레 범위 공격(AroundSelf)은 엘리트 중심에서 바깥으로, 나머지는 엘리트 정면이다.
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

    // 빔(Line)은 레인 전체를 캡슐로, 나머지는 판정 중심의 구로 검사한다.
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

    // 대상 콜라이더가 부채꼴 안에 걸치는지. 지면(XZ)에서 꼭짓점 기준 방향 각도로 판단하고,
    // 대상의 두께만큼 각도에 여유를 줘서 몸 일부만 걸쳐도 맞게 한다. 거리는 앞선 구 검사가 거른다.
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

    // 공격이 향하는 끝점. 투사체·빔은 레인 끝, 나머지는 판정 중심에서 정면으로 조금 나간 점(효과 방향용)이다.
    public static Vector3 GetAttackEnd(Transform origin, EliteAttackData attack, float sizeScale)
    {
        if (IsLane(attack))
        {
            return GetProjectileOrigin(origin, attack, sizeScale) + origin.forward * (attack.ProjectileRange * sizeScale);
        }

        return GetHitCenter(origin, attack, sizeScale) + origin.forward;
    }

    // 정면으로 뻗는 레인 모양 공격(투사체, 빔)인지. 예고 표시와 기즈모를 레인으로 그린다.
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

    public static void DrawGizmos(Transform origin, EliteAttackData attack, float sizeScale)
    {
        if (attack == null)
        {
            return;
        }

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);

        switch (attack.Shape)
        {
            case EliteAttack.AttackShape.AroundSelf:
                Gizmos.DrawWireSphere(GetHitCenter(origin, attack, sizeScale), attack.Radius * sizeScale);
                break;

            case EliteAttack.AttackShape.Projectile:
            case EliteAttack.AttackShape.Line:
                DrawProjectileGizmo(origin, attack, sizeScale);
                break;

            case EliteAttack.AttackShape.Fan:
                DrawFanGizmo(origin, attack, sizeScale);
                break;

            // 낫 궤적은 고정된 범위가 없다. 기준점은 DrawTraceGizmos 가 그린다.
            case EliteAttack.AttackShape.WeaponTrace:
                break;

            default:
                Gizmos.DrawWireSphere(GetHitCenter(origin, attack, sizeScale), attack.Radius * sizeScale);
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

    // 부채꼴을 꼭짓점 높이의 평면에 그린다. 양 옆 변과 호를 선분으로 잇는다.
    private static void DrawFanGizmo(Transform origin, EliteAttackData attack, float sizeScale)
    {
        Vector3 apex = GetHitCenter(origin, attack, sizeScale);
        float radius = attack.Radius * sizeScale;
        float halfAngle = attack.FanAngle * 0.5f;
        Vector3 previous = apex;

        for (int i = 0; i <= FanGizmoSegments; i++)
        {
            float angle = Mathf.Lerp(-halfAngle, halfAngle, (float)i / FanGizmoSegments);
            Vector3 point = apex + Quaternion.AngleAxis(angle, Vector3.up) * origin.forward * radius;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }

        Gizmos.DrawLine(previous, apex);
    }

    private static void DrawProjectileGizmo(Transform origin, EliteAttackData attack, float sizeScale)
    {
        Vector3 start = GetProjectileOrigin(origin, attack, sizeScale);
        Vector3 end = GetAttackEnd(origin, attack, sizeScale);
        Vector3 right = origin.right * (attack.Radius * sizeScale);

        Gizmos.DrawLine(start - right, end - right);
        Gizmos.DrawLine(start + right, end + right);
        Gizmos.DrawLine(start - right, start + right);
        Gizmos.DrawLine(end - right, end + right);
    }
}
