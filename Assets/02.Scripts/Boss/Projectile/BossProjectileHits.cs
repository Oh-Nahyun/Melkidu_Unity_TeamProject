using System.Collections.Generic;
using UnityEngine;

// 보스 투사체(검기·던진 검)를 패링할 수 있게 해 주는 도우미.
// 투사체가 플레이어에게 닿은 프레임의 피해를 한 프레임 보류하고, 그동안만 패링을 받는다.
// 투사체는 [DefaultExecutionOrder] 로 플레이어보다 늦게 돌아서, 다음 프레임에 플레이어의 패링 판정이 먼저 이 보류를 본다.
// 플레이어 패링은 주변 Enemy 레이어 콜라이더에서 대상을 찾으므로, 투사체에 Enemy 레이어의 작은 판정 콜라이더를 붙인다.
// 원거리 공격이라 패링해도 보스의 패링 누적은 오르지 않는다.
public class BossProjectileHits
{
    /// <summary>
    /// 투사체가 맞히는 레이어. 부서지는 소품도 맞으면 힘을 받아 부서진다
    /// </summary>
    public static readonly int TargetLayerMask = (1 << Layers.Player) | (1 << Layers.Destructible);

    /// <summary>
    /// 플레이어 패링 판정 콜라이더 오브젝트 이름
    /// </summary>
    private const string ParryTargetName = "ParryTarget";

    // 닿아서 보류 중인 플레이어 피해
    private readonly List<IDamageable> _pendingTargets = new List<IDamageable>();
    private readonly List<DamageInfo> _pendingInfos = new List<DamageInfo>();

    // 이미 맞힌 대상. 한 투사체는 같은 대상을 한 번만 맞힌다
    private readonly List<IDamageable> _damagedTargets = new List<IDamageable>();

    public bool HasPending => _pendingTargets.Count > 0;

    // 맞힌 대상에 피해를 준다. 플레이어는 한 프레임 보류해 패링할 틈을 주고, 소품은 바로 부순다.
    // 플레이어를 새로 맞혔으면 true
    public bool Hit(Collider hit, in DamageInfo damageInfo)
    {
        IDamageable damageable = hit.GetComponentInParent<IDamageable>();

        if (damageable == null || _damagedTargets.Contains(damageable)) return false;

        _damagedTargets.Add(damageable);

        if (hit.gameObject.layer != Layers.Player)
        {
            damageable.TakeDamage(damageInfo);
            return false;
        }

        _pendingTargets.Add(damageable);
        _pendingInfos.Add(damageInfo);
        return true;
    }

    // 패링되지 않은 보류 피해를 준다
    public void ApplyPending()
    {
        for (int i = 0; i < _pendingTargets.Count; i++)
        {
            _pendingTargets[i].TakeDamage(_pendingInfos[i]);
        }

        ClearPending();
    }

    // 패링으로 막힌 보류 피해를 버린다
    public void ClearPending()
    {
        _pendingTargets.Clear();
        _pendingInfos.Clear();
    }

    // 플레이어 패링 검사에만 걸리는 작은 콜라이더를 투사체에 붙이고 그 오브젝트를 돌려준다. 물리 접촉은 하지 않는다 (excludeLayers)
    public static GameObject AttachParryTarget(Transform projectile, float radius)
    {
        var parryTarget = new GameObject(ParryTargetName) { layer = Layers.Enemy };
        parryTarget.transform.SetParent(projectile, false);

        // 움직이는 콜라이더라 키네마틱 리지드바디를 단다
        Rigidbody body = parryTarget.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        SphereCollider parryCollider = parryTarget.AddComponent<SphereCollider>();
        parryCollider.radius = radius;
        parryCollider.excludeLayers = ~0;

        return parryTarget;
    }
}
