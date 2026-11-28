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

    // 플레이어가 패링할 수 있는 검인지. 패링하면 보스 쪽을 피한 옆 방향으로 튕겨 나가 사라진다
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
    /// 패링으로 튕겨 낸 검이 보스 쪽에서 최소 몇 도 벗어나 날아가는지 (도). 보스 쪽 60도(좌우 30도씩)로는 날아가지 않는다
    /// </summary>
    private const float DeflectMinAngleFromBoss = 30f;

    /// <summary>
    /// 패링으로 튕겨 낸 검이 보스 쪽에서 최대 몇 도 벗어나 날아가는지 (도). 플레이어를 정면으로 다시 지나가지 않게 180도보다 작게 둔다
    /// </summary>
    private const float DeflectMaxAngleFromBoss = 150f;

    /// <summary>
    /// 튕겨 나간 검이 사라지기 전까지 날아가는 거리 (m)
    /// </summary>
    private const float DeflectTravelDistance = 6f;

    /// <summary>
    /// 플레이어·장애물에 닿아 멈춘 검이 사라지는 시간 (초). 멈춰 있는 모습이 보이지 않게 아주 짧게 둔다
    /// </summary>
    private const float StoppedVanishDuration = 0.08f;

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
    /// 칼끝 위치 표시 오브젝트 이름
    /// </summary>
    private const string TipObjectName = "TipPoint";

    /// <summary>
    /// 칼끝 빛 원호 오브젝트 이름
    /// </summary>
    private const string TipArcObjectName = "TipArc";

    /// <summary>
    /// 칼끝 빛 원호를 이루는 점 사이 각도 (도). 작을수록 원이 매끄럽다
    /// </summary>
    private const float TipArcStepAngle = 4f;

    /// <summary>
    /// 칼끝 빛 원호의 최대 각도 (도). 한 바퀴를 다 채우면 꼬리 끝이 머리와 겹쳐 보여 조금 남긴다
    /// </summary>
    private const float TipArcMaxAngle = 330f;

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

    // 사라지는 동안에도 계속 날아가며 도는지. 사거리 끝에서만 그렇고, 플레이어·장애물에 닿은 검은 그 자리에서 바로 사라진다
    private bool _keepsFlyingWhileVanishing;

    // 칼끝을 따라 검 중심 둘레에 그리는 빛 원호. 날아가는 투사체 기준으로 그려서 앞으로 이동해도 원 모양을 유지한다
    private LineRenderer _tipArc;
    private Transform _tip;
    private Vector3[] _tipArcPoints;
    private float _tipArcAngle;
    private float _tipArcFadeDuration;
    private float _tipArcAlpha = 1f;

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

    // 회전하는 칼끝 뒤로 빛 원호를 그리고, 검 뒤로 검은 연기 꼬리를 남긴다
    private void AttachVfx(in BossThrownSwordVfx vfx)
    {
        if (vfx.TipTrailMaterial != null && _visual != null)
            CreateTipArc(vfx);

        if (vfx.SmokeTrailPrefab != null)
            _smokeTrail = Instantiate(vfx.SmokeTrailPrefab, transform.position, transform.rotation, transform);

        _dissolveMaterial = vfx.DissolveMaterial;
        _dissolveDuration = vfx.DissolveDuration;
    }

    // 검 메시의 가장 긴 축 끝(칼끝)을 표시하고, 투사체(돌지 않는 부모) 아래에 LineRenderer 원호를 만든다.
    // 월드 공간 꼬리는 검이 앞으로 날아가며 늘어난 나선이 되므로, 투사체 기준 좌표로 검 중심 둘레의 원호를 그린다
    private void CreateTipArc(in BossThrownSwordVfx vfx)
    {
        MeshFilter meshFilter = _visual.GetComponentInChildren<MeshFilter>();

        if (meshFilter == null || meshFilter.sharedMesh == null) return;

        Bounds bounds = meshFilter.sharedMesh.bounds;
        Vector3 extents = bounds.extents;
        Vector3 axis = Vector3.forward * extents.z;

        if (extents.x >= extents.y && extents.x >= extents.z) axis = Vector3.right * extents.x;
        else if (extents.y >= extents.z) axis = Vector3.up * extents.y;

        var tipObject = new GameObject(TipObjectName);
        tipObject.transform.SetParent(meshFilter.transform, false);
        tipObject.transform.localPosition = bounds.center + axis;
        _tip = tipObject.transform;

        var arcObject = new GameObject(TipArcObjectName);
        arcObject.transform.SetParent(transform, false);

        _tipArc = arcObject.AddComponent<LineRenderer>();
        _tipArc.useWorldSpace = false;
        _tipArc.sharedMaterial = vfx.TipTrailMaterial;
        _tipArc.widthMultiplier = vfx.TipTrailWidth;
        _tipArc.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        _tipArc.textureMode = LineTextureMode.Stretch;
        _tipArc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _tipArc.receiveShadows = false;

        // 꼬리가 남는 시간 동안 칼끝이 도는 각도만큼 원호를 그린다
        _tipArcAngle = Mathf.Min(Mathf.Abs(_settings.SpinSpeed) * vfx.TipTrailTime, TipArcMaxAngle);
        _tipArcFadeDuration = vfx.TipTrailTime;

        int pointCount = Mathf.Max(2, Mathf.CeilToInt(_tipArcAngle / TipArcStepAngle) + 1);
        _tipArcPoints = new Vector3[pointCount];
        _tipArc.positionCount = pointCount;

        UpdateTipArc();
    }

    // 지금 칼끝 위치에서 도는 반대 방향으로 원호 점을 놓는다. 회전축은 월드 위쪽, 중심은 투사체 위치(검 가운데)다
    private void UpdateTipArc()
    {
        if (_tipArc == null || _tip == null) return;

        Vector3 spinAxis = transform.InverseTransformDirection(Vector3.up);
        Vector3 tipPosition = transform.InverseTransformPoint(_tip.position);
        float trailingSign = -Mathf.Sign(_settings.SpinSpeed);
        float stepAngle = _tipArcAngle / (_tipArcPoints.Length - 1);

        for (int i = 0; i < _tipArcPoints.Length; i++)
        {
            _tipArcPoints[i] = Quaternion.AngleAxis(trailingSign * stepAngle * i, spinAxis) * tipPosition;
        }

        _tipArc.SetPositions(_tipArcPoints);
    }

    // 사라지는 동안 원호를 꼬리가 남는 시간에 걸쳐 흐리게 지운다
    private void FadeTipArc()
    {
        if (_tipArc == null || !_tipArc.enabled) return;

        _tipArcAlpha = (_tipArcFadeDuration > 0f) ? _tipArcAlpha - Time.deltaTime / _tipArcFadeDuration : 0f;

        if (_tipArcAlpha <= 0f)
        {
            _tipArc.enabled = false;
            return;
        }

        var color = new Color(1f, 1f, 1f, _tipArcAlpha);
        _tipArc.startColor = color;
        _tipArc.endColor = color;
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
        RemoveEffects(visual);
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

    // 손에 든 검 밑에 붙은 연출(다른 패턴의 파티클 등)은 복제본에서 끈다. 함께 날아가거나 디졸브되지 않게 한다
    private static void RemoveEffects(GameObject visual)
    {
        foreach (ParticleSystem effect in visual.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (effect.gameObject == visual) continue;

            effect.gameObject.SetActive(false);
            Destroy(effect.gameObject);
        }
    }

    // 검 메시의 중심을 투사체 위치에 맞춰, 검 가운데를 축으로 돌게 한다.
    // 파티클·트레일은 범위가 원점에 잡히기도 해서 중심 계산에서 뺀다
    private void CenterVisual(GameObject visual)
    {
        bool hasBounds = false;
        Bounds bounds = default;

        foreach (Renderer meshRenderer in visual.GetComponentsInChildren<Renderer>())
        {
            if (!(meshRenderer is MeshRenderer) && !(meshRenderer is SkinnedMeshRenderer)) continue;

            if (hasBounds)
            {
                bounds.Encapsulate(meshRenderer.bounds);
            }
            else
            {
                bounds = meshRenderer.bounds;
                hasBounds = true;
            }
        }

        if (!hasBounds) return;

        visual.transform.position += transform.position - bounds.center;
    }

    private void Update()
    {
        // 사라지는 중에는 아무도 맞히지 않는다. 사거리 끝에서 사라질 때만 멈추지 않고 계속 날아가며 돈다
        if (_isVanishing)
        {
            if (_keepsFlyingWhileVanishing)
            {
                // 날아가다 장애물에 닿으면 남은 디졸브 없이 바로 없앤다
                if (!TryMove())
                {
                    Destroy(gameObject);
                    return;
                }

                Spin();
            }

            FadeTipArc();
            return;
        }

        // 지난 프레임에 플레이어에게 닿았고 그 사이 패링되지 않았으면, 피해를 주고(가드·회피 포함) 그 자리에서 바로 사라진다
        if (_hits.HasPending)
        {
            _hits.ApplyPending();
            Vanish(false);
            return;
        }

        // 장애물에 막히면 그 자리에서 바로 사라진다
        if (!TryMove())
        {
            Vanish(false);
            return;
        }

        Spin();

        // 플레이어에게 닿았으면 그 자리에 멈춰 한 프레임 패링을 기다린다
        if (!_isDeflected && TryDamage()) return;

        if (_traveledDistance >= _maxTravelDistance)
        {
            Vanish(true);
        }
    }

    // 이번 프레임만큼 앞으로 날아간다. 장애물에 막히면 움직이지 않고 false
    private bool TryMove()
    {
        float step = _settings.Speed * Time.deltaTime;
        Vector3 previousPosition = transform.position;
        Vector3 nextPosition = previousPosition + _direction * step;

        if (Physics.Linecast(previousPosition, nextPosition, ObstacleLayerMask, QueryTriggerInteraction.Ignore))
            return false;

        transform.position = nextPosition;
        _traveledDistance += step;
        return true;
    }

    // 사라진 자리를 알리고 검을 없앤다. 디졸브 머티리얼이 있으면 가장자리부터 타들어 가며 사라진 뒤 없앤다.
    // keepsFlying 이 true 면 (사거리 끝) 멈추지 않고 계속 날아가며 천천히 사라지고,
    // false 면 (플레이어·장애물에 닿아 멈춘 경우) 멈춰 있는 모습이 보이지 않게 아주 짧게 사라진다
    private void Vanish(bool keepsFlying)
    {
        if (_isVanishing) return;

        _isVanishing = true;
        _keepsFlyingWhileVanishing = keepsFlying;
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

        float duration = keepsFlying ? _dissolveDuration : Mathf.Min(_dissolveDuration, StoppedVanishDuration);
        StartCoroutine(DissolveAndDestroy(duration));
    }

    private IEnumerator DissolveAndDestroy(float duration)
    {
        _dissolver = new BossSwordDissolver(_visual.gameObject, _dissolveMaterial);

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            _dissolver.SetVisibility(1f - elapsed / duration);
            yield return null;
        }

        Destroy(gameObject);
    }

    // 플레이어가 닿은 순간 패링하면, 보류한 피해를 버리고 보스 쪽을 피한 옆 방향으로 튕겨 내 잠시 날아간 뒤 사라지게 한다.
    // 원거리 공격이라 패링 누적은 오르지 않는다
    public ParryResult OnParried(in ParryContext context)
    {
        if (!IsParryableAttackActive) return ParryResult.Blocked;

        _hits.ClearPending();
        _isDeflected = true;
        _direction = GetDeflectDirection();
        _maxTravelDistance = _traveledDistance + DeflectTravelDistance;

        return ParryResult.Staggered;
    }

    // 날아온 쪽(보스 쪽)을 기준으로 왼쪽이나 오른쪽으로 30~150도 벗어난 수평 방향
    private Vector3 GetDeflectDirection()
    {
        Vector3 toBoss = -_direction;
        toBoss.y = 0f;

        if (toBoss.sqrMagnitude < Mathf.Epsilon)
            toBoss = -transform.forward;

        float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        float angle = UnityEngine.Random.Range(DeflectMinAngleFromBoss, DeflectMaxAngleFromBoss) * side;

        return Quaternion.AngleAxis(angle, Vector3.up) * toBoss.normalized;
    }

    private void Spin()
    {
        if (_visual == null) return;

        _visual.RotateAround(transform.position, Vector3.up, _settings.SpinSpeed * Time.deltaTime);
        UpdateTipArc();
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