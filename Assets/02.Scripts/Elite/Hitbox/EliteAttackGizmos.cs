using UnityEngine;

// 공격 판정 범위와 낫 궤적 기준점을 Scene 뷰 기즈모로 그린다. 위치 계산은 EliteAttackHitbox 와 같은 식을 쓴다.
public static class EliteAttackGizmos
{
    private const int FanSegments = 16;

    private static readonly Color RangeColor = new Color(1f, 0.2f, 0.2f, 0.7f);
    private static readonly Color TraceColor = new Color(1f, 0.6f, 0.1f, 0.9f);

    public static void DrawRange(Transform origin, EliteAttackData attack, float sizeScale)
    {
        if (attack == null)
        {
            return;
        }

        Gizmos.color = RangeColor;

        switch (attack.Shape)
        {
            case EliteAttack.AttackShape.Projectile:
            case EliteAttack.AttackShape.Line:
                DrawLane(origin, attack, sizeScale);
                break;

            case EliteAttack.AttackShape.Fan:
                DrawFan(origin, attack, sizeScale);
                break;

            // 낫 궤적은 고정된 범위가 없다. 기준점은 DrawTrace 가 그린다.
            case EliteAttack.AttackShape.WeaponTrace:
                break;

            default:
                Gizmos.DrawWireSphere(EliteAttackHitbox.GetHitCenter(origin, attack, sizeScale), attack.Radius * sizeScale);
                break;
        }
    }

    public static void DrawTrace(Transform[] points, float radius)
    {
        if (points == null)
        {
            return;
        }

        Gizmos.color = TraceColor;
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

    private static void DrawFan(Transform origin, EliteAttackData attack, float sizeScale)
    {
        Vector3 apex = EliteAttackHitbox.GetHitCenter(origin, attack, sizeScale);
        float radius = attack.Radius * sizeScale;
        float halfAngle = attack.FanAngle * 0.5f;
        Vector3 previous = apex;

        for (int i = 0; i <= FanSegments; i++)
        {
            float angle = Mathf.Lerp(-halfAngle, halfAngle, (float)i / FanSegments);
            Vector3 point = apex + Quaternion.AngleAxis(angle, Vector3.up) * origin.forward * radius;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }

        Gizmos.DrawLine(previous, apex);
    }

    private static void DrawLane(Transform origin, EliteAttackData attack, float sizeScale)
    {
        Vector3 start = EliteAttackHitbox.GetProjectileOrigin(origin, attack, sizeScale);
        Vector3 end = EliteAttackHitbox.GetAttackEnd(origin, attack, sizeScale);
        Vector3 right = origin.right * (attack.Radius * sizeScale);

        Gizmos.DrawLine(start - right, end - right);
        Gizmos.DrawLine(start + right, end + right);
        Gizmos.DrawLine(start - right, start + right);
        Gizmos.DrawLine(end - right, end + right);
    }
}
