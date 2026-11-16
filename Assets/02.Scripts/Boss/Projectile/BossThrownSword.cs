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

    public static BossThrownSword Spawn(GameObject visualSource, Vector3 position, Vector3 direction,
        in BossThrownSwordSettings settings)
    {
        var swordObject = new GameObject(ObjectName);
        swordObject.layer = Layers.EnemyAttack;
        swordObject.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));

        BossThrownSword sword = swordObject.AddComponent<BossThrownSword>();
        sword.Initialize(visualSource, direction, settings);

        return sword;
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