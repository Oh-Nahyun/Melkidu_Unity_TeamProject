using System;
using UnityEngine;

public readonly struct BossSwordWaveSettings
{
    public readonly float Damage;
    public readonly float Speed;
    public readonly float Range;
    public readonly float Radius;
    public readonly float Thickness;
    public readonly float ArcAngle;
    public readonly float HitRadius;
    public readonly float GrowScale;
    public readonly float FadeOutDuration;
    public readonly bool IgnoresDashInvincibility;

    // 땅을 긋는 검기인지와 그 바닥 높이. 땅을 그으면 호를 세워서 아래 끝이 바닥에 닿은 채로 날아간다
    public readonly bool IsGroundSlash;
    public readonly float GroundY;

    // 플레이어가 패링할 수 있는 검기인지. 패링하면 보스 쪽으로 튕겨 나가 부서지며 사라진다
    public readonly bool IsParryable;

    // 받아쳐진 뒤 부서지며 사라지기 시작할 때까지의 시간 (초). 0이면 날아온 만큼 되돌아간 뒤 사라진다
    public readonly float DeflectedLifetime;

    public BossSwordWaveSettings(
        float damage,
        float speed,
        float range,
        float radius,
        float thickness,
        float arcAngle,
        float hitRadius,
        float growScale,
        float fadeOutDuration,
        bool ignoresDashInvincibility,
        bool isGroundSlash,
        float groundY,
        bool isParryable = true,
        float deflectedLifetime = 0f
    )
    {
        IsGroundSlash = isGroundSlash;
        GroundY = groundY;
        IsParryable = isParryable;
        DeflectedLifetime = deflectedLifetime;
        Damage = damage;
        Speed = speed;
        Range = range;
        Radius = radius;
        Thickness = thickness;
        ArcAngle = arcAngle;
        HitRadius = hitRadius;
        GrowScale = growScale;
        FadeOutDuration = fadeOutDuration;
        IgnoresDashInvincibility = ignoresDashInvincibility;
    }
}

// 보스가 휘두른 검에서 날아가는 초승달 모양 검기.
// 진행 방향으로 볼록한 납작한 호 메시를 만들어 앞으로 날리고, 호의 앞쪽 가장자리를 따라 플레이어를 맞힌다.
// 땅을 긋는 검기는 호를 세워 아래 끝을 바닥에 붙인 채 날아가며, 닿은 자리에서 흙먼지를 일으킨다.
// 장애물에 닿거나 사거리 끝에 닿으면 짧게 흐려지며 사라진다.
// 패링할 수 있는 검기는 플레이어에게 닿은 순간 패링하면 보스 쪽으로 튕겨 나가며, 그 뒤로는 아무도 맞히지 않는다 (BossProjectileHits).
[DefaultExecutionOrder(BossProjectileExecutionOrder)]
public class BossSwordWave : MonoBehaviour, IParryable
{
    /// <summary>
    /// 플레이어의 패링 판정보다 늦게 돌도록 미룬 실행 순서
    /// </summary>
    private const int BossProjectileExecutionOrder = 100;

    /// <summary>
    /// 플레이어 패링 판정 콜라이더 반지름 (m). 검기 폭 전체로 잡으면 너무 먼 곳에서도 패링되어 작게 둔다
    /// </summary>
    private const float ParryTargetRadius = 0.3f;

    /// <summary>
    /// 튕겨 나간 검기가 날아온 거리의 몇 배까지 되돌아갈지 (지금까지 날아간 거리 기준)
    /// </summary>
    private const float DeflectTravelMultiplier = 2f;

    /// <summary>
    /// 튕겨 낼 때 진행 방향을 뒤집는 회전 각도
    /// </summary>
    private const float DeflectTurnAngle = 180f;

    /// <summary>
    /// 닿으면 사라지는 장애물 레이어
    /// </summary>
    private static readonly int ObstacleLayerMask =
        (1 << Layers.Ground) | (1 << Layers.Environment) | (1 << Layers.Barrier);

    /// <summary>
    /// 셰이더의 전체 투명도 값
    /// </summary>
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    /// <summary>
    /// 셰이더의 부서짐 정도 (0 = 온전함, 1 = 다 흩어짐)
    /// </summary>
    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

    /// <summary>
    /// 사거리 끝까지 날아갔을 때의 부서짐 정도. 날아가는 동안 조금씩 부서지고, 사라질 때 끝까지 부서진다
    /// </summary>
    private const float FlightDissolve = 0.35f;

    /// <summary>
    /// 받아쳐진 검기가 사라지기 시작할 때까지 부서지는 정도. 이만큼 부서진 뒤 흐려지며 끝까지 흩어진다
    /// </summary>
    private const float DeflectedDissolve = 0.85f;

    /// <summary>
    /// 호를 나누는 조각 수
    /// </summary>
    private const int ArcSegments = 48;

    /// <summary>
    /// 초승달 두께가 가운데에서 끝으로 줄어드는 정도. 작을수록 가운데가 통통하고 끝에서 급하게 뾰족해진다
    /// </summary>
    private const float CrescentFullness = 0.4f;

    /// <summary>
    /// 검기가 사라질 때 연기 꼬리에서 한 번에 뿜는 연기 수
    /// </summary>
    private const int DissipateSmokeCount = 14;

    /// <summary>
    /// 호 앞쪽 가장자리에서 피격을 확인하는 지점 수
    /// </summary>
    private const int HitProbeCount = 7;

    /// <summary>
    /// 피격 판정 결과를 담는 버퍼 크기
    /// </summary>
    private const int HitBufferSize = 8;

    /// <summary>
    /// 런타임에 만드는 투사체 오브젝트 이름
    /// </summary>
    private const string ObjectName = "BossSwordWave (Runtime)";

    private readonly Collider[] _hitColliders = new Collider[HitBufferSize];
    private readonly BossProjectileHits _hits = new BossProjectileHits();

    private BossSwordWaveSettings _settings;
    private Vector3 _direction;
    private float _traveledDistance;

    // 이 거리까지 날아가면 사라진다. 처음엔 사거리, 튕겨 나가면 되돌아갈 거리까지 늘어난다
    private float _maxTravelDistance;

    // 패링으로 튕겨 나갔는지. 튕겨 나간 검기는 아무도 맞히지 않는다
    private bool _isDeflected;

    // 튕겨 나간 뒤 지난 시간과, 튕겨 나간 순간의 부서진 정도
    private float _deflectedElapsed;
    private float _deflectStartDissolve;

    // 플레이어에게 닿은 순간에만 패링할 수 있다
    public bool IsParryableAttackActive => _settings.IsParryable && !_isDeflected && _hits.HasPending;

    /// <summary>
    /// 패링으로 튕겨 나간 순간을 알린다 (받아친 연출 등)
    /// </summary>
    public event Action<BossSwordWave> Deflected;

    /// <summary>
    /// 사라지기 시작한 순간을 알린다. 흐려지지 않고 바로 없어질 때도 한 번 알린다
    /// </summary>
    public event Action<BossSwordWave> FadeOutStarted;

    private Mesh _mesh;
    private MeshRenderer _renderer;
    private MaterialPropertyBlock _propertyBlock;

    // 사라지는 중인지와 사라지기 시작한 시각
    private bool _isFadingOut;
    private float _fadeOutStartTime;

    // 지금 부서진 정도와, 사라지기 시작할 때의 부서진 정도
    private float _dissolve;
    private float _fadeOutStartDissolve;
    private bool _hasFadeOutStartDissolve;

    // 뒤에 남는 검은 연기 꼬리와 땅을 긋는 자리의 흙먼지. 검기가 사라져도 남은 입자는 마저 흩어지도록 떼어 낸다
    private ParticleSystem _smokeTrail;
    private ParticleSystem _groundScrape;

    // rotation 의 앞쪽(+Z)은 진행 방향, 오른쪽(+X)은 호가 펼쳐지는 방향이다.
    // 땅을 긋는 검기는 rotation 을 무시하고 호를 세워서(오른쪽 = 위) 아래 끝을 바닥에 붙인다
    public static BossSwordWave Spawn(Material material, ParticleSystem smokeTrailPrefab,
        ParticleSystem groundScrapePrefab, Vector3 position, Vector3 direction, Quaternion rotation,
        in BossSwordWaveSettings settings)
    {
        var waveObject = new GameObject(ObjectName);
        waveObject.layer = Layers.EnemyAttack;

        if (settings.IsGroundSlash)
        {
            // LookRotation 의 오른쪽은 Cross(위, 앞)이므로, 위를 Cross(앞, 하늘)로 주면 오른쪽이 하늘을 향한다
            rotation = Quaternion.LookRotation(direction, Vector3.Cross(direction, Vector3.up));
        }

        waveObject.transform.SetPositionAndRotation(position, rotation);

        BossSwordWave wave = waveObject.AddComponent<BossSwordWave>();
        wave.Initialize(material, smokeTrailPrefab, groundScrapePrefab, direction, settings);

        return wave;
    }

    private void Initialize(Material material, ParticleSystem smokeTrailPrefab, ParticleSystem groundScrapePrefab,
        Vector3 direction, in BossSwordWaveSettings settings)
    {
        _settings = settings;
        _direction = direction.normalized;
        _maxTravelDistance = settings.Range;

        if (settings.IsGroundSlash)
            SnapToGround();

        if (settings.IsParryable)
            BossProjectileHits.AttachParryTarget(transform, ParryTargetRadius);

        // 호를 따라 검은 연기 꼬리를 남긴다. 검기와 같이 기울고 커지도록 자식으로 붙인다
        if (smokeTrailPrefab != null)
            _smokeTrail = AttachParticle(smokeTrailPrefab, new Vector3(0f, 0f, -settings.Thickness * 0.5f));

        // 호의 가장 낮은 점(원의 중심에서 오른쪽 반대 방향 = 바닥)이 땅을 긋는 자리다
        if (settings.IsGroundSlash && groundScrapePrefab != null)
            _groundScrape = AttachParticle(groundScrapePrefab, new Vector3(-settings.Radius, 0f, -settings.Radius));

        _mesh = CreateArcMesh(settings.Radius, settings.Thickness, settings.ArcAngle);
        gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;

        _renderer = gameObject.AddComponent<MeshRenderer>();
        _renderer.sharedMaterial = material;
        _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _renderer.receiveShadows = false;

        _propertyBlock = new MaterialPropertyBlock();
        ApplyFade(1f);
    }

    private ParticleSystem AttachParticle(ParticleSystem prefab, Vector3 localPosition)
    {
        ParticleSystem particle = Instantiate(prefab, transform);
        particle.transform.localPosition = localPosition;
        particle.transform.localRotation = Quaternion.identity;

        return particle;
    }

    // 세운 호의 가장 낮은 점이 바닥에 닿도록 높이를 맞춘다. 커질수록 중심도 함께 올라간다
    private void SnapToGround()
    {
        Vector3 position = transform.position;
        position.y = _settings.GroundY + _settings.Radius * transform.localScale.x;
        transform.position = position;
    }

    // 보스 쪽(뒤)에 원의 중심을 두고, 앞으로 볼록한 초승달을 만든다.
    // 가운데가 가장 두껍고 양 끝으로 갈수록 가늘어져 뾰족하게 모인다. 호 각도를 크게 하면 양 끝이 뒤로 오므라든다.
    // UV.x = 호를 따라 0~1, UV.y = 안쪽 0 ~ 앞쪽 가장자리 1
    private static Mesh CreateArcMesh(float radius, float thickness, float arcAngle)
    {
        var mesh = new Mesh { name = ObjectName };

        int vertexCount = (ArcSegments + 1) * 2;
        var vertices = new Vector3[vertexCount];
        var uvs = new Vector2[vertexCount];
        int[] triangles = new int[ArcSegments * 6];

        float halfAngle = arcAngle * 0.5f * Mathf.Deg2Rad;

        // 원의 중심을 뒤로 빼서 호의 꼭대기가 오브젝트 위치에 오게 한다
        var offset = new Vector3(0f, 0f, -radius);

        for (int i = 0; i <= ArcSegments; i++)
        {
            float u = (float)i / ArcSegments;
            float angle = Mathf.Lerp(-halfAngle, halfAngle, u);
            var dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

            // 가운데(u = 0.5)에서 가장 두껍고 양 끝(u = 0, 1)에서 0이 되는 두께
            float fromCenter = u * 2f - 1f;
            float localThickness = thickness * Mathf.Pow(1f - fromCenter * fromCenter, CrescentFullness);
            float innerRadius = Mathf.Max(0f, radius - localThickness);

            vertices[i * 2] = offset + dir * innerRadius;
            vertices[i * 2 + 1] = offset + dir * radius;
            uvs[i * 2] = new Vector2(u, 0f);
            uvs[i * 2 + 1] = new Vector2(u, 1f);
        }

        for (int i = 0; i < ArcSegments; i++)
        {
            int current = i * 2;
            int next = current + 2;
            int t = i * 6;

            triangles[t] = current;
            triangles[t + 1] = current + 1;
            triangles[t + 2] = next;
            triangles[t + 3] = next;
            triangles[t + 4] = current + 1;
            triangles[t + 5] = next + 1;
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        return mesh;
    }

    private void Update()
    {
        // 지난 프레임에 닿은 플레이어 피해. 그 사이 패링되지 않았으면 그대로 들어간다
        if (_hits.HasPending)
            _hits.ApplyPending();

        if (_isFadingOut)
        {
            UpdateFadeOut();
            return;
        }

        float step = _settings.Speed * Time.deltaTime;
        Vector3 previousPosition = transform.position;
        Vector3 nextPosition = previousPosition + _direction * step;

        if (Physics.Linecast(previousPosition, nextPosition, ObstacleLayerMask, QueryTriggerInteraction.Ignore))
        {
            StartFadeOut();
            return;
        }

        transform.position = nextPosition;
        _traveledDistance += step;

        // 날아가면서 조금씩 커진다
        float progress = Mathf.Clamp01(_traveledDistance / _settings.Range);
        transform.localScale = Vector3.one * Mathf.Lerp(1f, _settings.GrowScale, progress);

        if (_settings.IsGroundSlash)
            SnapToGround();

        if (_isDeflected && _settings.DeflectedLifetime > 0f)
        {
            UpdateDeflectedBreak();
            return;
        }

        _dissolve = progress * FlightDissolve;
        ApplyFade(1f);

        if (!_isDeflected)
            TryDamage();

        if (_traveledDistance >= _maxTravelDistance)
            StartFadeOut();
    }

    // 받아쳐진 검기는 되날아가면서 빠르게 부서지고, 정해진 시간이 지나면 흐려지며 흩어진다
    private void UpdateDeflectedBreak()
    {
        _deflectedElapsed += Time.deltaTime;
        float breakProgress = Mathf.Clamp01(_deflectedElapsed / _settings.DeflectedLifetime);

        _dissolve = Mathf.Lerp(_deflectStartDissolve, DeflectedDissolve, breakProgress);
        ApplyFade(1f);

        if (breakProgress >= 1f || _traveledDistance >= _maxTravelDistance)
            StartFadeOut();
    }

    // 플레이어가 닿은 순간 패링하면, 보류한 피해를 버리고 보스 쪽으로 튕겨 낸다. 원거리 공격이라 패링 누적은 오르지 않는다
    public ParryResult OnParried(in ParryContext context)
    {
        if (!IsParryableAttackActive) return ParryResult.Blocked;

        _hits.ClearPending();
        Deflect();

        return ParryResult.Staggered;
    }

    // 왔던 길을 따라 되돌아가며, 날아온 만큼 더 날아간 뒤 사라진다
    private void Deflect()
    {
        _isDeflected = true;
        _deflectedElapsed = 0f;
        _deflectStartDissolve = _dissolve;
        _direction = -_direction;
        transform.rotation = Quaternion.AngleAxis(DeflectTurnAngle, Vector3.up) * transform.rotation;
        _maxTravelDistance = _traveledDistance * DeflectTravelMultiplier;

        Deflected?.Invoke(this);
    }

    private void StartFadeOut()
    {
        _isFadingOut = true;
        _fadeOutStartTime = Time.time;

        ReleaseSmokeTrail();
        FadeOutStarted?.Invoke(this);
    }

    // 연기 꼬리·흙먼지를 검기에서 떼어 내고 새 입자만 멈춘다. 프리팹의 Stop Action(Destroy)으로 다 흩어지면 지워진다.
    // 검기가 사라지는 자리에서는 연기를 한 번 더 뿜어, 검기가 연기로 흩어지는 것처럼 보이게 한다
    private void ReleaseSmokeTrail()
    {
        if (_smokeTrail != null)
            _smokeTrail.Emit(DissipateSmokeCount);

        ReleaseParticle(ref _smokeTrail);
        ReleaseParticle(ref _groundScrape);
    }

    private static void ReleaseParticle(ref ParticleSystem particle)
    {
        if (particle == null) return;

        particle.transform.SetParent(null, true);
        particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        particle = null;
    }

    // 사라질 때는 흐려지면서 남은 면도 끝까지 부서진다
    private void UpdateFadeOut()
    {
        float elapsed = Time.time - _fadeOutStartTime;
        float fade = 1f - elapsed / Mathf.Max(_settings.FadeOutDuration, Mathf.Epsilon);

        if (fade <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        if (!_hasFadeOutStartDissolve)
        {
            _fadeOutStartDissolve = _dissolve;
            _hasFadeOutStartDissolve = true;
        }

        _dissolve = Mathf.Lerp(1f, _fadeOutStartDissolve, fade);
        ApplyFade(fade);
    }

    private void ApplyFade(float fade)
    {
        _propertyBlock.SetFloat(FadeId, fade);
        _propertyBlock.SetFloat(DissolveId, _dissolve);
        _renderer.SetPropertyBlock(_propertyBlock);
    }

    // 호의 앞쪽 가장자리를 따라 여러 지점에서 플레이어를 확인한다
    private void TryDamage()
    {
        float scale = transform.localScale.x;
        float radius = _settings.Radius * scale;
        float halfAngle = _settings.ArcAngle * 0.5f * Mathf.Deg2Rad;
        Vector3 center = transform.position - transform.forward * radius;

        for (int p = 0; p < HitProbeCount; p++)
        {
            float angle = Mathf.Lerp(-halfAngle, halfAngle, (float)p / (HitProbeCount - 1));
            var localDirection = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 probe = center + transform.rotation * localDirection * radius;

            DamageAt(probe);
        }
    }

    private void DamageAt(Vector3 probe)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(
            probe,
            _settings.HitRadius,
            _hitColliders,
            BossProjectileHits.TargetLayerMask,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _hitColliders[i];

            _hits.Hit(hit, new DamageInfo(
                _settings.Damage,
                hit.bounds.center,
                _direction,
                false,
                _settings.IgnoresDashInvincibility,
                isParryable: _settings.IsParryable
            ));
        }
    }

    private void OnDestroy()
    {
        // 흐려지기 전에 없어졌으면(씬 정리 등) 지켜보던 쪽이 기다리지 않도록 알린다
        if (!_isFadingOut)
        {
            _isFadingOut = true;
            FadeOutStarted?.Invoke(this);
        }

        ReleaseSmokeTrail();

        if (_mesh != null)
            Destroy(_mesh);
    }
}
