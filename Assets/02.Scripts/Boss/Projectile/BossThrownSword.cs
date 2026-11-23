using System;
using System.Collections;
using UnityEngine;

public readonly struct BossThrownSwordSettings
{
    public readonly float Damage;
    public readonly float Speed;
    public readonly float Range;
    public readonly float HitRadius;
    public readonly float SpinSpeed;
    public readonly Vector3 FlatRotationEuler;
    public readonly bool IgnoresDashInvincibility;

    // 플레이어가 패링할 수 있는 검인지. 패링하면 보스 쪽으로 튕겨 나간다
    public readonly bool IsParryable;

    public BossThrownSwordSettings(
        float damage,
        float speed,
        float range,
        float hitRadius,
        float spinSpeed,
        Vector3 flatRotationEuler,
        bool ignoresDashInvincibility,
        bool isParryable = true
    )
    {
        Damage = damage;
        Speed = speed;
        Range = range;
        HitRadius = hitRadius;
        SpinSpeed = spinSpeed;
        FlatRotationEuler = flatRotationEuler;
        IgnoresDashInvincibility = ignoresDashInvincibility;
        IsParryable = isParryable;
    }
}

// 던진 검에 붙이는 VFX. 비어 있는 항목은 붙이지 않는다
public readonly struct BossThrownSwordVfx
{
    public readonly Material TipTrailMaterial;
    public readonly float TipTrailTime;
    public readonly float TipTrailWidth;
    public readonly ParticleSystem SmokeTrailPrefab;

    // 검이 사라질 때 쓰는 디졸브 머티리얼(Elite/DissolveLit)과 사라지는 시간. 머티리얼이 없으면 바로 사라진다
    public readonly Material DissolveMaterial;
    public readonly float DissolveDuration;

    public BossThrownSwordVfx(
        Material tipTrailMaterial,
        float tipTrailTime,
        float tipTrailWidth,
        ParticleSystem smokeTrailPrefab,
        Material dissolveMaterial = null,
        float dissolveDuration = 0f
    )
    {
        TipTrailMaterial = tipTrailMaterial;
        TipTrailTime = tipTrailTime;
        TipTrailWidth = tipTrailWidth;
        SmokeTrailPrefab = smokeTrailPrefab;
        DissolveMaterial = dissolveMaterial;
        DissolveDuration = dissolveDuration;
    }
}

// 보스가 던진 검. 돌면서 날아가다 플레이어에게 닿으면 사라진다. 부서지는 소품은 부수고 계속 날아간다.
// 플레이어에게 닿은 순간 패링하면 보스 쪽으로 튕겨 나가며, 그 뒤로는 아무도 맞히지 않는다 (BossProjectileHits).
[DefaultExecutionOrder(BossProjectileExecutionOrder)]
public class BossThrownSword : MonoBehaviour, IParryable
{
    /// <summary>
    /// 플레이어의 패링 판정보다 늦게 돌도록 미룬 실행 순서
    /// </summary>
    private const int BossProjectileExecutionOrder = 100;

    /// <summary>
    /// 플레이어 패링 판정 콜라이더 반지름 (m)
    /// </summary>
    private const float ParryTargetRadius = 0.3f;

    /// <summary>
    /// 튕겨 나간 검이 날아온 거리의 몇 배까지 되돌아갈지 (지금까지 날아간 거리 기준)
    /// </summary>
    private const float DeflectTravelMultiplier = 2f;

    /// <summary>
    /// 닿으면 사라지는 장애물 레이어
    /// </summary>
    private static readonly int ObstacleLayerMask =
        (1 << Layers.Ground) | (1 << Layers.Environment) | (1 << Layers.Barrier);

    /// <summary>
    /// 피격 판정 결과를 담는 버퍼 크기
    /// </summary>
    private const int HitBufferSize = 8;

    /// <summary>
    /// 런타임에 만드는 투사체 오브젝트 이름
    /// </summary>
    private const string ObjectName = "BossThrownSword (Runtime)";

    /// <summary>
    /// 칼끝 빛 꼬리 오브젝트 이름
    /// </summary>
    private const string TipTrailObjectName = "TipTrail";

    /// <summary>
    /// 칼끝 빛 꼬리의 점을 새로 찍는 최소 거리 (m). 빠르게 돌아도 곡선이 매끄럽도록 작게 둔다
    /// </summary>
    private const float TipTrailMinVertexDistance = 0.03f;

    /// <summary>
    /// 피격 판정 결과 콜라이더
    /// </summary>
    private readonly Collider[] _hitColliders = new Collider[HitBufferSize];

    /// <summary>
    /// 맞힌 대상과 패링 받을 동안 보류한 피해
    /// </summary>
    private readonly BossProjectileHits _hits = new BossProjectileHits();

    // 이 거리까지 날아가면 사라진다. 처음엔 사거리, 튕겨 나가면 되돌아갈 거리까지 늘어난다
    private float _maxTravelDistance;

    // 패링으로 튕겨 나갔는지. 튕겨 나간 검은 아무도 맞히지 않는다
    private bool _isDeflected;

    // 플레이어에게 닿은 순간에만 패링할 수 있다
    public bool IsParryableAttackActive => _settings.IsParryable && !_isDeflected && _hits.HasPending;

    /// <summary>
    /// 검이 사라질 때(플레이어·장애물에 닿거나 사거리 끝) 사라진 자리를 알린다. 사라지는 VFX·손에 검 되돌리기 등
    /// </summary>
    public event Action<Vector3> Vanished;

    /// <summary>
    /// 투사체 설정값
    /// </summary>
    private BossThrownSwordSettings _settings;

    /// <summary>
    /// 날아가는 방향
    /// </summary>
    private Vector3 _direction;

    /// <summary>
    /// 지금까지 날아간 거리
    /// </summary>
    private float _traveledDistance;

    /// <summary>
    /// 회전시키는 검 외형
    /// </summary>
    private Transform _visual;

    /// <summary>
    /// 검 뒤에 남는 검은 연기 꼬리
    /// </summary>
    private ParticleSystem _smokeTrail;

    /// <summary>
    /// 플레이어 패링 판정 콜라이더 오브젝트. 사라지는 동안에는 끈다
    /// </summary>
    private GameObject _parryTarget;

    // 사라질 때 쓰는 디졸브 머티리얼과 시간
    private Material _dissolveMaterial;
    private float _dissolveDuration;

    // 사라지는 중인지와, 디졸브로 바꿔 둔 검 외형
    private bool _isVanishing;
    private BossSwordDissolver _dissolver;

    public static BossThrownSword Spawn(GameObject visualSource, Vector3 position, Vector3 direction,
        in BossThrownSwordSettings settings)
    {
        return Spawn(visualSource, position, direction, settings, default);
    }

    public static BossThrownSword Spawn(GameObject visualSource, Vector3 position, Vector3 direction,
        in BossThrownSwordSettings settings, in BossThrownSwordVfx vfx)
    {
        var swordObject = new GameObject(ObjectName);
        swordObject.layer = Layers.EnemyAttack;
        swordObject.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));

        BossThrownSword sword = swordObject.AddComponent<BossThrownSword>();
        sword.Initialize(visualSource, direction, settings);
        sword.AttachVfx(vfx);

        return sword;
    }

    // 회전하는 칼끝에 빛 꼬리를 달고, 검 뒤로 검은 연기 꼬리를 남긴다
    private void AttachVfx(in BossThrownSwordVfx vfx)
    {
        if (vfx.TipTrailMaterial != null && _visual != null)
            CreateTipTrail(vfx);

        if (vfx.SmokeTrailPrefab != null)
            _smokeTrail = Instantiate(vfx.SmokeTrailPrefab, transform.position, transform.rotation, transform);

        _dissolveMaterial = vfx.DissolveMaterial;
        _dissolveDuration = vfx.DissolveDuration;
    }

    // 검 메시의 가장 긴 축 끝(칼끝)에 TrailRenderer 를 붙인다. 검이 돌기 때문에 꼬리가 나선 고리처럼 남는다
    private void CreateTipTrail(in BossThrownSwordVfx vfx)
    {
        MeshFilter meshFilter = _visual.GetComponentInChildren<MeshFilter>();

        if (meshFilter == null || meshFilter.sharedMesh == null) return;

        Bounds bounds = meshFilter.sharedMesh.bounds;
        Vector3 extents = bounds.extents;
        Vector3 axis = Vector3.forward * extents.z;

        if (extents.x >= extents.y && extents.x >= extents.z) axis = Vector3.right * extents.x;
        else if (extents.y >= extents.z) axis = Vector3.up * extents.y;

        var tipObject = new GameObject(TipTrailObjectName);
        tipObject.transform.SetParent(meshFilter.transform, false);
        tipObject.transform.localPosition = bounds.center + axis;

        TrailRenderer trail = tipObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = vfx.TipTrailMaterial;
        trail.time = vfx.TipTrailTime;
        trail.widthMultiplier = vfx.TipTrailWidth;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.minVertexDistance = TipTrailMinVertexDistance;
        trail.textureMode = LineTextureMode.Stretch;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
    }

    // 연기 꼬리를 검에서 떼어 내고 새 연기만 멈춘다. 프리팹의 Stop Action(Destroy)으로 다 흩어지면 지워진다
    private void ReleaseSmokeTrail()
    {
        if (_smokeTrail == null) return;

        _smokeTrail.transform.SetParent(null, true);
        _smokeTrail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        _smokeTrail = null;
    }

    private void OnDestroy()
    {
        ReleaseSmokeTrail();
        _dissolver?.Restore();
    }

    private void Initialize(GameObject visualSource, Vector3 direction, in BossThrownSwordSettings settings)
    {
        _settings = settings;
        _direction = direction;
        _maxTravelDistance = settings.Range;

        if (settings.IsParryable)
            _parryTarget = BossProjectileHits.AttachParryTarget(transform, ParryTargetRadius);

        if (visualSource == null) return;

        Transform sourceTransform = visualSource.transform;
        GameObject visual = Instantiate(visualSource, transform.position, GetFlatRotation(direction), transform);
        visual.transform.localScale = sourceTransform.lossyScale;
        visual.SetActive(true);
        CenterVisual(visual);

        _visual = visual.transform;
    }

    private Quaternion GetFlatRotation(Vector3 direction)
    {
        var flatDirection = Vector3.ProjectOnPlane(direction, Vector3.up);

        if (flatDirection.sqrMagnitude < Mathf.Epsilon)
        {
            flatDirection = Vector3.forward;
        }

        return Quaternion.LookRotation(flatDirection, Vector3.up) * Quaternion.Euler(_settings.FlatRotationEuler);
    }

    private void CenterVisual(GameObject visual)
    {
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        visual.transform.position += transform.position - bounds.center;
    }

    private void Update()
    {
        // 사라지는 중에는 그 자리에서 돌기만 하고 아무도 맞히지 않는다
        if (_isVanishing)
        {
            Spin();
            return;
        }

        // 지난 프레임에 플레이어에게 닿았고 그 사이 패링되지 않았으면, 피해를 주고 사라진다
        if (_hits.HasPending)
        {
            _hits.ApplyPending();
            Vanish();
            return;
        }

        float step = _settings.Speed * Time.deltaTime;
        Vector3 previousPosition = transform.position;
        Vector3 nextPosition = previousPosition + _direction * step;

        if (Physics.Linecast(previousPosition, nextPosition, ObstacleLayerMask, QueryTriggerInteraction.Ignore))
        {
            Vanish();
            return;
        }

        transform.position = nextPosition;
        _traveledDistance += step;

        Spin();

        // 플레이어에게 닿았으면 그 자리에 멈춰 한 프레임 패링을 기다린다
        if (!_isDeflected && TryDamage()) return;

        if (_traveledDistance >= _maxTravelDistance)
        {
            Vanish();
        }
    }

    // 사라진 자리를 알리고 검을 없앤다. 디졸브 머티리얼이 있으면 그 자리에서 가장자리부터 타들어 가며 사라진 뒤 없앤다
    private void Vanish()
    {
        if (_isVanishing) return;

        _isVanishing = true;
        Vanished?.Invoke(transform.position);
        Vanished = null;

        ReleaseSmokeTrail();

        if (_parryTarget != null)
            _parryTarget.SetActive(false);

        if (_dissolveMaterial == null || _visual == null || _dissolveDuration <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        StartCoroutine(DissolveAndDestroy());
    }

    private IEnumerator DissolveAndDestroy()
    {
        _dissolver = new BossSwordDissolver(_visual.gameObject, _dissolveMaterial);

        float elapsed = 0f;

        while (elapsed < _dissolveDuration)
        {
            elapsed += Time.deltaTime;
            _dissolver.SetVisibility(1f - elapsed / _dissolveDuration);
            yield return null;
        }

        Destroy(gameObject);
    }

    // 플레이어가 닿은 순간 패링하면, 보류한 피해를 버리고 보스 쪽으로 튕겨 낸다. 원거리 공격이라 패링 누적은 오르지 않는다
    public ParryResult OnParried(in ParryContext context)
    {
        if (!IsParryableAttackActive) return ParryResult.Blocked;

        _hits.ClearPending();
        _isDeflected = true;
        _direction = -_direction;
        _maxTravelDistance = _traveledDistance * DeflectTravelMultiplier;

        return ParryResult.Staggered;
    }

    private void Spin()
    {
        if (_visual == null) return;

        _visual.RotateAround(transform.position, Vector3.up, _settings.SpinSpeed * Time.deltaTime);
    }

    // 닿은 대상에 피해를 준다. 플레이어를 맞혔으면 true (피해는 한 프레임 보류한다)
    private bool TryDamage()
    {
        int hitCount = Physics.OverlapSphereNonAlloc(
            transform.position,
            _settings.HitRadius,
            _hitColliders,
            BossProjectileHits.TargetLayerMask,
            QueryTriggerInteraction.Ignore
        );

        bool hasHitPlayer = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _hitColliders[i];

            hasHitPlayer |= _hits.Hit(hit, new DamageInfo(
                _settings.Damage,
                hit.bounds.center,
                _direction,
                false,
                _settings.IgnoresDashInvincibility,
                isParryable: _settings.IsParryable
            ));
        }

        return hasHitPlayer;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _settings.HitRadius);
    }
}