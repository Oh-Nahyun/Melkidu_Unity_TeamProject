using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 엘리트의 투사체 (HorizontalAttack 의 검기, 돌 투사체 등).
// EliteAttack 이 AnimEvent_HitOn 에서 띄우고, 날아가면서 닿은 대상을 한 번씩 공격한다.
// 공격 데이터에 외형 프리팹(ProjectileVisual)이 없으면 검기 메시와 재질을 런타임에 만든다.
public class EliteSwordWave : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private const int Segments = 10;

    // 명중 효과(일반 파티클)를 지우기까지의 시간(초).
    private const float HitVfxLifetime = 2f;

    private readonly List<IDamageable> _damaged = new List<IDamageable>();

    private float _damage;
    private float _speed;
    private float _range;
    private float _radius;
    private LayerMask _targetMask;
    private LayerMask _obstacleMask;
    private Vector3 _direction;
    private GameObject _hitVfx;

    // 외형·명중 효과 프리팹의 크기 배율(EliteAttackData.VfxScale × 엘리트 크기 배율). 판정 반지름과는 별개다.
    private float _vfxScale = 1f;
    private bool _pierce;
    private bool _ignoresDashInvincibility;
    private KnockbackType _knockback;
    private bool _initialized;

    private Mesh _mesh;
    private Material _material;
    private Color _color;
    private float _traveled;

    // 검기가 사라질 때 알린다. EliteRig 가 목록에서 제거하는 데 쓴다.
    public event Action<EliteSwordWave> Destroyed;

    // 공격 데이터를 그대로 받아 검기를 만든다. 호출하는 쪽은 EliteRig 하나뿐이다.
    // sizeScale 은 엘리트 크기 배율(EliteRig.SizeScale)이다. 검기는 엘리트의 자식이 아니라서 폭·사거리·속도·외형에 직접 곱한다.
    public static EliteSwordWave Spawn(
        EliteAttackData attack,
        Vector3 position,
        Quaternion rotation,
        LayerMask targetMask,
        float sizeScale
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
        wave.Initialize(attack, targetMask, sizeScale);

        return wave;
    }

    private void Initialize(EliteAttackData attack, LayerMask targetMask, float sizeScale)
    {
        _damage = attack.Damage;

        // 사거리가 늘어난 만큼 속도도 같이 키워야 끝까지 날아가는 시간이 크기와 상관없이 같다.
        _speed = Mathf.Max(1f, attack.ProjectileSpeed) * sizeScale;
        _range = Mathf.Max(0.5f, attack.ProjectileRange) * sizeScale;
        _radius = Mathf.Max(0.1f, attack.Radius) * sizeScale;
        _targetMask = targetMask;
        _obstacleMask = (1 << Layers.Ground) | (1 << Layers.Environment);
        _color = attack.UsesDangerWarning
            ? new Color(1f, 0.24f, 0.18f, 1f)
            : new Color(1f, 0.78f, 0.3f, 1f);
        _direction = transform.forward;
        _hitVfx = attack.ProjectileHitVfx;
        _vfxScale = attack.VfxScale * sizeScale;
        _pierce = attack.ProjectilePierce;
        _ignoresDashInvincibility = attack.IsHeavy;
        _knockback = attack.Knockback;

        if (attack.ProjectileVisual != null)
        {
            GameObject visual = Instantiate(attack.ProjectileVisual, transform);

            // 프리팹에 저장된 위치 오프셋을 지워 외형을 판정 위치에 맞춘다(StonebulletProjectile 은 2.8m 어긋나 있다).
            visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            EliteVfx.ApplyScale(visual, _vfxScale);

            // 꺼진 채로 저장된 프리팹이라 켜지 않으면 외형 없이 판정만 날아간다.
            EliteVfx.Activate(visual);
        }
        else
        {
            CreateVisual(attack, sizeScale);
        }

        _initialized = true;
    }

    private void OnDestroy()
    {
        Destroyed?.Invoke(this);

        if (_mesh != null)
        {
            Destroy(_mesh);
        }

        if (_material != null)
        {
            Destroy(_material);
        }
    }

    private void Update()
    {
        if (!_initialized)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        float step = _speed * deltaTime;
        Vector3 previous = transform.position;

        transform.position += _direction * step;
        _traveled += step;

        // 벽에 닿으면 사라진다. (바닥/환경 레이어만 검사한다)
        if (Physics.Linecast(previous, transform.position, _obstacleMask, QueryTriggerInteraction.Ignore))
        {
            Finish();
            return;
        }

        if (TryDamage() && !_pierce)
        {
            Finish();
            return;
        }

        UpdateVisual();

        if (_traveled >= _range)
        {
            Finish();
        }
    }

    // 벽·대상에 맞거나 사거리 끝에 닿아 사라진다. 명중 효과가 있으면 그 자리에 띄운다.
    private void Finish()
    {
        EliteVfx.SpawnParticle(
            _hitVfx, transform.position, Quaternion.LookRotation(-_direction), HitVfxLifetime, _vfxScale);
        Destroy(gameObject);
    }

    private void CreateVisual(EliteAttackData attack, float sizeScale)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
        {
            Debug.LogWarning("[EliteSwordWave] URP Unlit 셰이더를 찾지 못해 검기를 그릴 수 없습니다. 판정만 날아간다.", this);
            return;
        }

        MeshFilter filter = gameObject.AddComponent<MeshFilter>();
        _mesh = CreateWaveMesh(Segments);
        filter.sharedMesh = _mesh;

        MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        _material = EliteEffectMaterial.CreateTransparent(shader, "EliteSwordWave (Runtime)", true);
        meshRenderer.sharedMaterial = _material;

        // 메시는 폭 2 / 높이 1 / 길이(곡률) 1 기준이라 반지름과 높이만 곱한다.
        transform.localScale = new Vector3(_radius, Mathf.Max(0.3f, attack.Height) * sizeScale, _radius);
    }

    // 닿은 대상에게 한 번씩 데미지를 준다. 이번 프레임에 새로 맞힌 대상이 있으면 true.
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
                _damage, hit.bounds.center, _direction, false, _ignoresDashInvincibility, _knockback));
            hitAny = true;
        }

        return hitAny;
    }

    private void UpdateVisual()
    {
        if (_material == null)
        {
            return;
        }

        // 날아가는 끝부분에서 서서히 사라진다.
        float fadeRange = Mathf.Max(0.1f, _range * 0.2f);
        float alpha = Mathf.Clamp01((_range - _traveled) / fadeRange);

        Color color = _color;
        color.a = alpha;
        _material.SetColor(BaseColorId, color);
    }

    // 세로로 세운 [^] 모양 띠. 가운데가 앞으로 튀어나와 날아가는 방향이 읽힌다.
    // 로컬 +Z 가 진행 방향이고, 플레이어 쪽에서는 뒷면을 보므로 양면으로 그린다.
    private static Mesh CreateWaveMesh(int segments)
    {
        segments = Mathf.Max(2, segments);

        var vertices = new List<Vector3>((segments + 1) * 2);
        var uv = new List<Vector2>((segments + 1) * 2);
        var triangles = new List<int>(segments * 6);

        for (int i = 0; i <= segments; i++)
        {
            float t = (float)i / segments * 2f - 1f;
            float x = t;
            float z = -0.6f * t * t;
            float u = (t + 1f) * 0.5f;

            vertices.Add(new Vector3(x, -0.5f, z));
            uv.Add(new Vector2(u, 0f));

            vertices.Add(new Vector3(x, 0.5f, z));
            uv.Add(new Vector2(u, 1f));
        }

        for (int i = 0; i < segments; i++)
        {
            int bottom = i * 2;
            int top = bottom + 1;
            int nextBottom = bottom + 2;
            int nextTop = bottom + 3;

            triangles.Add(bottom);
            triangles.Add(top);
            triangles.Add(nextBottom);

            triangles.Add(top);
            triangles.Add(nextTop);
            triangles.Add(nextBottom);
        }

        var mesh = new Mesh
        {
            name = "EliteSwordWave",
            hideFlags = HideFlags.DontSave,
        };

        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }
}
