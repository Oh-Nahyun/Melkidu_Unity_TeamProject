using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 엘리트 투사체. 날아가며 닿은 대상을 한 번씩 맞힌다. 외형 프리팹이 없으면 EliteSwordWaveVisual 이 검기를 그린다.
// 플레이어의 패링 판정(Update)이 먼저 돌아야 가까이서 날린 검기도 미리 누른 패링으로 막을 수 있어, 실행 순서를 뒤로 미룬다.
[DefaultExecutionOrder(100)]
public class EliteSwordWave : MonoBehaviour
{
    private const float HitVfxLifetime = 2f;

    // 같은 타격의 낫 궤적과 공유할 수 있다. 공유하면 낫에 맞은 대상은 검기에 다시 맞지 않는다.
    private List<IDamageable> _damaged;

    private float _damage;
    private float _speed;
    private float _range;
    private float _radius;
    private LayerMask _targetMask;
    private LayerMask _obstacleMask;
    private Vector3 _direction;
    private GameObject _hitVfx;

    private float _vfxScale = 1f;
    private bool _pierce;
    private bool _ignoresDashInvincibility;
    private KnockbackType _knockback;

    // 빨간 예고(패링 가능) 공격인지. 플레이어가 가드로 막을 때 스태미나를 더 소모한다.
    private bool _isParryable;
    private bool _initialized;

    private EliteSwordWaveVisual _visual;
    private EliteSlashWaveVisual _slashVisual;
    private float _sizeScale = 1f;
    private float _traveled;

    public event Action<EliteSwordWave> Destroyed;

    // 검기는 엘리트의 자식이 아니라서 sizeScale 을 폭·사거리·속도·외형에 직접 곱한다.
    // sharedDamaged 를 넘기면 그 목록에 든 대상은 맞히지 않고, 맞힌 대상을 그 목록에 더한다.
    public static EliteSwordWave Spawn(
        EliteAttackData attack,
        Vector3 position,
        Quaternion rotation,
        LayerMask targetMask,
        float sizeScale,
        List<IDamageable> sharedDamaged = null
    )
    {
        if (attack == null)
        {
            return null;
        }

        var waveObject = new GameObject("EliteSwordWave (Runtime)");
        waveObject.layer = Layers.Enemy;
        waveObject.transform.SetPositionAndRotation(position, rotation);

        EliteSwordWave wave = waveObject.AddComponent<EliteSwordWave>();
        wave.Initialize(attack, targetMask, sizeScale, sharedDamaged);

        return wave;
    }

    private void Initialize(
        EliteAttackData attack,
        LayerMask targetMask,
        float sizeScale,
        List<IDamageable> sharedDamaged
    )
    {
        _damaged = sharedDamaged ?? new List<IDamageable>();
        _sizeScale = sizeScale;
        _damage = attack.Damage;

        // 사거리가 늘어난 만큼 속도도 같이 키워야 끝까지 날아가는 시간이 크기와 상관없이 같다.
        _speed = Mathf.Max(1f, attack.ProjectileSpeed) * sizeScale;
        _range = Mathf.Max(0.5f, attack.ProjectileRange) * sizeScale;
        _radius = Mathf.Max(0.1f, attack.Radius) * sizeScale;
        _targetMask = targetMask;
        _obstacleMask = (1 << Layers.Ground) | (1 << Layers.Environment);
        _direction = transform.forward;
        _hitVfx = attack.ProjectileHitVfx;
        _vfxScale = attack.VfxScale * sizeScale;
        _pierce = attack.ProjectilePierce;
        _ignoresDashInvincibility = attack.IsHeavy;
        _knockback = attack.Knockback;
        _isParryable = attack.Parryable;

        if (attack.ProjectileVisual != null)
        {
            AttachVisualPrefab(attack.ProjectileVisual);
        }
        else
        {
            _visual = EliteSwordWaveVisual.Attach(gameObject, attack, _radius, sizeScale);
        }

        _initialized = true;
    }

    private void OnDestroy()
    {
        Destroyed?.Invoke(this);
        _visual?.Destroy();
    }

    private void Update()
    {
        if (!_initialized)
        {
            return;
        }

        float step = _speed * Time.deltaTime;
        Vector3 previous = transform.position;

        transform.position += _direction * step;
        _traveled += step;

        if (Physics.Linecast(previous, transform.position, _obstacleMask, QueryTriggerInteraction.Ignore))
        {
            Finish(true);
            return;
        }

        if (TryDamage() && !_pierce)
        {
            Finish(true);
            return;
        }

        _visual?.UpdateFade(_traveled, _range);

        if (_slashVisual != null)
        {
            _slashVisual.UpdateTravel(_traveled, _range);
        }

        if (_traveled >= _range)
        {
            Finish(false);
        }
    }

    private void AttachVisualPrefab(GameObject prefab)
    {
        GameObject visual = Instantiate(prefab, transform);

        // 프리팹에 저장된 위치 오프셋을 지워 외형을 판정 위치에 맞춘다(StonebulletProjectile 은 2.8m 어긋나 있다).
        visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

        // 초승달 검기는 판정 반지름(폭)에 맞춰 스스로 크기를 정하므로 VfxScale 로 키우지 않는다.
        if (visual.TryGetComponent(out _slashVisual))
        {
            EliteVfx.Activate(visual);
            _slashVisual.Setup(_radius, _sizeScale);
            return;
        }

        EliteVfx.ApplyScale(visual, _vfxScale);

        // 꺼진 채로 저장된 프리팹이라 켜지 않으면 외형 없이 판정만 날아간다.
        EliteVfx.Activate(visual);

        // 꼬리(TrailRenderer)는 납작한 띠라서 그림자가 사각형으로 진다. 꼬리 그림자는 끄고 돌 모양 그림자를 대신 드리운다.
        foreach (TrailRenderer trail in visual.GetComponentsInChildren<TrailRenderer>(true))
        {
            trail.shadowCastingMode = ShadowCastingMode.Off;
        }

        EliteParticleShadow.AttachToSolidParticles(visual);
    }

    // 패링 등으로 엘리트가 검기를 지울 때 부른다. 판정은 이번 프레임부터 바로 멈추고, 외형은 터지며 사라진다.
    public void Dismiss()
    {
        ReleaseVisual(true);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    // isImpact: 벽·대상에 막혀 멈췄는지. 아니면 사거리 끝에 닿은 것이다.
    private void Finish(bool isImpact)
    {
        EliteVfx.SpawnParticle(
            _hitVfx, transform.position, Quaternion.LookRotation(-_direction), HitVfxLifetime, _vfxScale);
        ReleaseVisual(isImpact);
        Destroy(gameObject);
    }

    // 초승달 검기 외형은 판정과 함께 지우지 않고 떼어 내 사라지는 연출을 마저 하게 한다.
    private void ReleaseVisual(bool isImpact)
    {
        if (_slashVisual == null)
        {
            return;
        }

        _slashVisual.Release(_direction * _speed, isImpact);
        _slashVisual = null;
    }

    private bool TryDamage()
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position, _radius, _targetMask, QueryTriggerInteraction.Ignore);
        bool hitAny = false;

        foreach (Collider hit in hits)
        {
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null || _damaged.Contains(damageable))
            {
                continue;
            }

            _damaged.Add(damageable);
            damageable.TakeDamage(new DamageInfo(
                _damage, hit.bounds.center, _direction, false, _ignoresDashInvincibility, _knockback, _isParryable));
            hitAny = true;
        }

        return hitAny;
    }
}
