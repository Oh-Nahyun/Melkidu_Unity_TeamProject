using System.Collections.Generic;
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

    public BossThrownSwordSettings(
        float damage,
        float speed,
        float range,
        float hitRadius,
        float spinSpeed,
        Vector3 flatRotationEuler,
        bool ignoresDashInvincibility
    )
    {
        Damage = damage;
        Speed = speed;
        Range = range;
        HitRadius = hitRadius;
        SpinSpeed = spinSpeed;
        FlatRotationEuler = flatRotationEuler;
        IgnoresDashInvincibility = ignoresDashInvincibility;
    }
}

// 던진 검에 붙이는 VFX. 비어 있는 항목은 붙이지 않는다
public readonly struct BossThrownSwordVfx
{
    public readonly Material TipTrailMaterial;
    public readonly float TipTrailTime;
    public readonly float TipTrailWidth;
    public readonly ParticleSystem SmokeTrailPrefab;

    public BossThrownSwordVfx(
        Material tipTrailMaterial,
        float tipTrailTime,
        float tipTrailWidth,
        ParticleSystem smokeTrailPrefab
    )
    {
        TipTrailMaterial = tipTrailMaterial;
        TipTrailTime = tipTrailTime;
        TipTrailWidth = tipTrailWidth;
        SmokeTrailPrefab = smokeTrailPrefab;
    }
}

public class BossThrownSword : MonoBehaviour
{
    /// <summary>
    /// 피격 판정 대상 레이어
    /// </summary>
    private static readonly int TargetLayerMask = 1 << Layers.Player;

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
    /// 이미 피해를 준 대상
    /// </summary>
    private readonly List<IDamageable> _damagedTargets = new List<IDamageable>();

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
    }

    private void Initialize(GameObject visualSource, Vector3 direction, in BossThrownSwordSettings settings)
    {
        _settings = settings;
        _direction = direction;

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
        float step = _settings.Speed * Time.deltaTime;
        Vector3 previousPosition = transform.position;
        Vector3 nextPosition = previousPosition + _direction * step;

        if (Physics.Linecast(previousPosition, nextPosition, ObstacleLayerMask, QueryTriggerInteraction.Ignore))
        {
            Destroy(gameObject);
            return;
        }

        transform.position = nextPosition;
        _traveledDistance += step;

        Spin();

        if (TryDamage() || _traveledDistance >= _settings.Range)
        {
            Destroy(gameObject);
        }
    }

    private void Spin()
    {
        if (_visual == null) return;

        _visual.RotateAround(transform.position, Vector3.up, _settings.SpinSpeed * Time.deltaTime);
    }

    private bool TryDamage()
    {
        int hitCount = Physics.OverlapSphereNonAlloc(
            transform.position,
            _settings.HitRadius,
            _hitColliders,
            TargetLayerMask,
            QueryTriggerInteraction.Ignore
        );

        bool hasHit = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _hitColliders[i];
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();

            if (damageable == null || _damagedTargets.Contains(damageable)) continue;

            _damagedTargets.Add(damageable);
            damageable.TakeDamage(new DamageInfo(
                _settings.Damage,
                hit.bounds.center,
                _direction,
                false,
                _settings.IgnoresDashInvincibility
            ));

            hasHit = true;
        }

        return hasHit;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _settings.HitRadius);
    }
}