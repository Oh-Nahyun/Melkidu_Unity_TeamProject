using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 엘리트 투사체. 날아가며 닿은 대상을 한 번씩 맞힌다. 외형 프리팹이 없으면 EliteSwordWaveVisual 이 검기를 그린다.
// 플레이어의 패링 판정(Update)이 먼저 돌아야 가까이서 날린 검기도 미리 누른 패링으로 막을 수 있어, 실행 순서를 뒤로 미룬다.
// 투사체 자체를 패링할 수 있다(IParryable). 플레이어 패링은 주변 Enemy 레이어 콜라이더에서 대상을 찾으므로 작은 콜라이더를 단다.
// 엘리트가 멀리 있어도 날아온 투사체만 맞받아치며, 패링 누적은 오르지 않는다(체력·쌍검 보상은 플레이어 쪽에서 받는다).
// 기획: 맞는 순간이 패링을 누른 뒤 0.2초 안이면 패링이다. 그래서 대상에 닿은 프레임의 피해를 한 프레임 보류하고 그동안만 패링을 받는다.
// 전조: 대상에 닿기 직전(0.15초 전)에 투사체가 번쩍인다. 번쩍이는 동안 누르면 패링된다.
[DefaultExecutionOrder(100)]
public class EliteSwordWave : MonoBehaviour, IParryable
{
    private const float HitVfxLifetime = 2f;

    // 패링 판정 콜라이더 반지름 (m, 엘리트 크기 1 기준). 검기 폭 전체로 잡으면 너무 먼 곳에서도 패링되어 작게 둔다.
    private const float ParryColliderRadius = 0.25f;

    // 대상에 닿기 몇 초 전에 번쩍일지. 플레이어가 패링을 받는 시간(누른 뒤 0.2초)보다 조금 짧게 둔다.
    // 맞는 순간은 닿은 다음 프레임에 판정되므로, 0.2초로 두면 번쩍임 첫 프레임에 누를 때 경계에 걸려 가드가 된다.
    // 낫 끝 번쩍임 길이(EliteWeaponGlow.FlashDuration)와 같게 맞춘다.
    private const float WarningLeadTime = 0.15f;

    private const int MaxHits = 8;

    // 외형 크기는 이만큼(배율) 커질 때마다 한 번에 키운다. 매 프레임 조금씩 곱하지 않기 위해서다.
    private const float GrowthApplyStep = 1.01f;

    // 이보다 짧은 방향은 무시한다 (제곱 길이).
    private const float MinDirectionSqr = 0.0001f;

    private readonly Collider[] _hits = new Collider[MaxHits];

    // 대상에 닿아 한 프레임 보류한 피해.
    private readonly List<IDamageable> _pendingTargets = new List<IDamageable>();
    private readonly List<DamageInfo> _pendingInfos = new List<DamageInfo>();
    private int _pendingFrame;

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
    private SoundCue _hitCue;

    private float _vfxScale = 1f;
    private bool _pierce;
    private bool _ignoresDashInvincibility;
    private KnockbackType _knockback;

    // 빨간 예고(패링 가능) 공격인지. 플레이어가 가드로 막을 때 스태미나를 더 소모한다.
    private bool _isParryable;
    private bool _initialized;

    // 이 투사체를 날린 공격과 엘리트. 패링 결과(그로기·저항 중이면 막기만 함)는 엘리트가 정한다.
    private EliteAttackData _attack;
    private EliteParryable _owner;
    private bool _isParried;

    // 닿기 전 번쩍임. 검기는 외형이 번쩍이고, 그 밖의 투사체(돌)는 이 효과를 붙인다.
    private ParticleSystem _warningVfx;
    private bool _hasWarned;

    private EliteSwordWaveVisual _visual;
    private EliteSlashWaveVisual _slashVisual;
    private float _sizeScale = 1f;
    private float _traveled;

    // 날아가며 커지기. _growth 는 지금 크기 배율이고, 외형에는 _visualGrowth 까지 적용해 두었다.
    private float _baseRadius;
    private float _endScale = 1f;
    private float _growth = 1f;
    private float _visualGrowth = 1f;
    private GameObject _growingVisual;

    // 플레이어 쪽으로 살짝 유도. 남은 각도를 다 쓰거나 대상을 지나치면 더 돌지 않는다.
    private Transform _homingTarget;
    private float _homingSpeed;
    private float _homingBudget;

    public event Action<EliteSwordWave> Destroyed;

    // 맞는 순간(대상에 닿아 피해를 보류한 한 프레임)에만 패링할 수 있다.
    public bool IsParryableAttackActive => _initialized
        && _isParryable
        && !_isParried
        && _pendingTargets.Count > 0
        && isActiveAndEnabled;

    public bool IsHeavyAttackActive => IsParryableAttackActive && _ignoresDashInvincibility;

    // 검기는 엘리트의 자식이 아니라서 sizeScale 을 폭·사거리·속도·외형에 직접 곱한다.
    // sharedDamaged 를 넘기면 그 목록에 든 대상은 맞히지 않고, 맞힌 대상을 그 목록에 더한다.
    // homingTarget 을 넘기면 공격 데이터의 유도 설정대로 그 대상 쪽으로 살짝 돈다.
    public static EliteSwordWave Spawn(
        EliteAttackData attack,
        Vector3 position,
        Quaternion rotation,
        LayerMask targetMask,
        float sizeScale,
        EliteParryable owner,
        ParticleSystem warningVfx,
        List<IDamageable> sharedDamaged = null,
        Transform homingTarget = null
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
        wave._warningVfx = warningVfx;
        wave.Initialize(attack, targetMask, sizeScale, owner, sharedDamaged, homingTarget);

        return wave;
    }

    private void Initialize(
        EliteAttackData attack,
        LayerMask targetMask,
        float sizeScale,
        EliteParryable owner,
        List<IDamageable> sharedDamaged,
        Transform homingTarget
    )
    {
        _attack = attack;
        _owner = owner;
        _damaged = sharedDamaged ?? new List<IDamageable>();
        _sizeScale = sizeScale;
        _damage = attack.Damage;

        // 사거리가 늘어난 만큼 속도도 같이 키워야 끝까지 날아가는 시간이 크기와 상관없이 같다.
        _speed = Mathf.Max(1f, attack.ProjectileSpeed) * sizeScale;
        _range = Mathf.Max(0.5f, attack.ProjectileRange) * sizeScale;
        _radius = Mathf.Max(0.1f, attack.Radius) * sizeScale;
        _baseRadius = _radius;
        _endScale = attack.ProjectileEndScale;
        _homingTarget = homingTarget;
        _homingSpeed = attack.ProjectileHomingSpeed;
        _homingBudget = homingTarget != null ? attack.ProjectileHomingMaxAngle : 0f;
        _targetMask = targetMask;
        _obstacleMask = (1 << Layers.Ground) | (1 << Layers.Environment);
        _direction = transform.forward;
        _hitVfx = attack.ProjectileHitVfx;
        _hitCue = attack.ProjectileHitCue;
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

        // 기본 검기 외형은 이 오브젝트의 스케일을 바꾸므로 외형을 붙인 뒤에 콜라이더 크기를 정한다.
        if (_isParryable)
        {
            AddParryCollider();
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

        // 지난 프레임에 닿아 보류한 피해를 넣는다. 그 사이 패링됐으면 이 투사체는 이미 지워졌다.
        if (_pendingTargets.Count > 0 && _pendingFrame < Time.frameCount)
        {
            DeliverPendingHits();

            if (!_pierce)
            {
                Finish(true);
                return;
            }
        }

        Home();

        float step = _speed * Time.deltaTime;
        Vector3 previous = transform.position;

        transform.position += _direction * step;
        _traveled += step;
        Grow();

        if (Physics.Linecast(previous, transform.position, _obstacleMask, QueryTriggerInteraction.Ignore))
        {
            Finish(true);
            return;
        }

        // 패링할 수 없는 투사체는 닿는 즉시 피해가 들어가므로 관통하지 않으면 여기서 멈춘다.
        if (QueueContacts() && !_pierce)
        {
            Finish(true);
            return;
        }

        TryWarn();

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
        _growingVisual = visual;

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
    // 검기가 아닌 투사체(돌 등)는 명중 효과를 남기고 바로 사라진다.
    public void Dismiss()
    {
        if (_slashVisual == null)
        {
            EliteVfx.SpawnParticle(
                _hitVfx, transform.position, Quaternion.LookRotation(-_direction), HitVfxLifetime, _vfxScale * _growth);
        }

        PlayHitSound();
        ReleaseVisual(true);
        EliteVfxTrailRelease.ReleaseFrom(gameObject);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    // 투사체를 패링하면 엘리트가 결과를 정하고, 막아 낸 투사체는 바로 터지며 사라진다.
    public ParryResult OnParried(in ParryContext context)
    {
        if (_owner == null)
        {
            return ParryResult.Blocked;
        }

        ParryResult result = _owner.OnProjectileParried(_attack, transform.position);
        if (result == ParryResult.Blocked)
        {
            return result;
        }

        _isParried = true;
        Dismiss();
        return result;
    }

    // 물리 접촉 없이(excludeLayers) 플레이어 패링 검사에만 걸리는 작은 콜라이더. 움직이는 콜라이더라 키네마틱 리지드바디를 단다.
    private void AddParryCollider()
    {
        Rigidbody body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        Vector3 scale = transform.lossyScale;
        float maxScale = Mathf.Max(0.01f, Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)));

        SphereCollider parryCollider = gameObject.AddComponent<SphereCollider>();
        parryCollider.radius = ParryColliderRadius * _sizeScale / maxScale;
        parryCollider.excludeLayers = ~0;
    }

    // isImpact: 벽·대상에 막혀 멈췄는지. 아니면 사거리 끝에 닿은 것이다.
    private void Finish(bool isImpact)
    {
        EliteVfx.SpawnParticle(
            _hitVfx, transform.position, Quaternion.LookRotation(-_direction), HitVfxLifetime, _vfxScale * _growth);
        PlayHitSound();
        ReleaseVisual(isImpact);
        EliteVfxTrailRelease.ReleaseFrom(gameObject);
        Destroy(gameObject);
    }

    // 투사체가 사라지는 자리에서 명중음을 낸다.
    private void PlayHitSound()
    {
        if (_hitCue != null && SoundManager.Instance != null)
        {
            SoundManager.Instance.Play(_hitCue, transform.position);
        }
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

    // 대상에 닿으면 피해를 바로 넣지 않고 한 프레임 보류한다. 패링할 수 없는 투사체는 바로 넣고 true 를 돌려준다.
    private bool QueueContacts()
    {
        bool deliveredNow = false;

        int count = Physics.OverlapSphereNonAlloc(
            transform.position, _radius, _hits, _targetMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider hit = _hits[i];
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable == null || _damaged.Contains(damageable))
            {
                continue;
            }

            _damaged.Add(damageable);
            var info = new DamageInfo(
                _damage, hit.bounds.center, _direction, false, _ignoresDashInvincibility, _knockback, _isParryable);

            // 소품처럼 패링할 수 없는 대상은 보류하지 않고 바로 부순다.
            if (!_isParryable || !EliteAttackHitbox.IsParryTarget(damageable))
            {
                damageable.TakeDamage(info);
                deliveredNow = true;
                continue;
            }

            _pendingTargets.Add(damageable);
            _pendingInfos.Add(info);
            _pendingFrame = Time.frameCount;
        }

        return deliveredNow;
    }

    private void DeliverPendingHits()
    {
        for (int i = 0; i < _pendingTargets.Count; i++)
        {
            IDamageable target = _pendingTargets[i];
            if (target is UnityEngine.Object targetObject && targetObject == null)
            {
                continue;
            }

            target.TakeDamage(_pendingInfos[i]);
        }

        _pendingTargets.Clear();
        _pendingInfos.Clear();
    }

    // 수평 방향만 대상 쪽으로 돈다. 대상을 지나쳤으면(대상이 뒤에 있으면) 남은 각도를 버린다.
    private void Home()
    {
        if (_homingTarget == null || _homingBudget <= 0f || _homingSpeed <= 0f)
        {
            return;
        }

        Vector3 toTarget = _homingTarget.position - transform.position;
        toTarget.y = 0f;
        Vector3 flat = _direction;
        flat.y = 0f;
        if (toTarget.sqrMagnitude < MinDirectionSqr || flat.sqrMagnitude < MinDirectionSqr)
        {
            return;
        }

        if (Vector3.Dot(flat, toTarget) <= 0f)
        {
            _homingBudget = 0f;
            return;
        }

        float maxStep = Mathf.Min(_homingSpeed * Time.deltaTime, _homingBudget);
        float step = Mathf.Clamp(Vector3.SignedAngle(flat, toTarget, Vector3.up), -maxStep, maxStep);
        var turn = Quaternion.AngleAxis(step, Vector3.up);
        _direction = turn * _direction;
        transform.rotation = turn * transform.rotation;
        _homingBudget -= Mathf.Abs(step);
    }

    // 날아간 거리에 따라 피격 범위와 외형을 키운다. 초승달 검기·기본 검기 외형은 판정 폭에 맞춰 스스로 크기를 정하므로 외형은 키우지 않는다.
    private void Grow()
    {
        if (_endScale <= 1f)
        {
            return;
        }

        _growth = Mathf.Lerp(1f, _endScale, Mathf.Clamp01(_traveled / _range));
        _radius = _baseRadius * _growth;

        if (_growingVisual != null && _growth / _visualGrowth >= GrowthApplyStep)
        {
            EliteVfx.ApplyScale(_growingVisual, _growth / _visualGrowth);
            _visualGrowth = _growth;
        }
    }

    // 날아가는 앞쪽에서 대상에 닿기까지 남은 시간이 WarningLeadTime 이하가 되면 한 번 번쩍인다. 번쩍임은 닿는 순간에 끝난다.
    private void TryWarn()
    {
        if (_hasWarned || !_isParryable)
        {
            return;
        }

        // 패링 예고는 플레이어에게만 띄운다. 앞에 소품이 있어도 번쩍이지 않는다.
        float lookAhead = _speed * WarningLeadTime;
        int parryTargetMask = _targetMask & (1 << Layers.Player);
        if (!Physics.SphereCast(
                transform.position, _radius, _direction, out RaycastHit hit, lookAhead, parryTargetMask,
                QueryTriggerInteraction.Ignore))
        {
            return;
        }

        _hasWarned = true;
        float timeToContact = hit.distance / _speed;

        if (_slashVisual != null)
        {
            _slashVisual.PlayWarning(timeToContact);
            return;
        }

        if (_warningVfx != null)
        {
            ParticleSystem warning = Instantiate(_warningVfx, transform);
            warning.transform.localPosition = Vector3.zero;
            warning.Play(true);
        }
    }
}
