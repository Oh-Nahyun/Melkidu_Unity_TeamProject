using System.Collections.Generic;
using UnityEngine;

// 낫 궤적 효과 하나. EliteWeaponTrail 이 휘두를 때마다 만들고 매 프레임 판정 띠의 양 끝을 넘긴다.
// 지나온 띠를 곡면 메시로 이어 그리고, 바깥 가장자리를 따라 불티·불씨·연기를 뿌린다. 놓아 주면 잔상이 사라진 뒤 스스로 지워진다.
// 메시 UV: x = 나이(0 = 방금, 1 = 사라짐), y = 띠 안쪽 0 → 바깥 1, z = 궤적을 따라 잰 거리(m, 무늬 고정용).
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class EliteScytheSlash : MonoBehaviour
{
    private const int MinKeyCount = 2;
    private const float CatmullRomHalf = 0.5f;

    // 방출 속도 방향의 섞는 비율: 휘두르는 방향으로 끌려가고, 바깥으로 조금 튀고, 무작위로 흩어진다.
    private const float TangentWeight = 0.8f;
    private const float OutwardWeight = 0.35f;
    private const float ScatterWeight = 0.5f;

    // 불티는 바깥 끝 가까이에서만, 연기는 불씨보다 안쪽까지 넓게 나온다.
    private const float SparkSpread = 0.15f;
    private const float SmokeSpreadMultiplier = 1.6f;

    [Header("모양")]
    [Tooltip("잔상이 남는 시간(초). 이 시간이 지난 띠는 지워진다.")]
    [SerializeField] private float _lifetime = 0.26f;

    [Tooltip("곡면을 나누는 간격 (m). 작을수록 매끄럽다.")]
    [SerializeField] private float _segmentLength = 0.18f;

    [Tooltip("두 기록 사이를 최대 몇 조각으로 나눌지")]
    [SerializeField] private int _maxSubdivisions = 12;

    [Header("파티클 (바깥 가장자리를 따라 방출)")]
    [SerializeField] private ParticleSystem _sparks;
    [SerializeField] private float _sparksPerMeter = 7f;
    [SerializeField] private ParticleSystem _embers;
    [SerializeField] private float _embersPerMeter = 3f;
    [SerializeField] private ParticleSystem _smoke;
    [SerializeField] private float _smokePerMeter = 1.2f;

    [Tooltip("방출 위치가 띠 바깥 끝에서 안쪽으로 퍼지는 비율 (0 = 바깥 끝만)")]
    [SerializeField, Range(0f, 1f)] private float _emitSpread = 0.35f;

    // 일반 공격은 머티리얼·파티클에 저장된 색(녹색)에 EliteTheme 색 설정을 적용해 쓰고, 강 공격만 아래 색으로 덮어쓴다.
    [Header("강 공격 색")]
    [Tooltip("궤적 가운데 가장 밝은 심 색 (머티리얼 _CoreColor)")]
    [SerializeField, ColorUsage(false, true)] private Color _heavyCoreColor = new Color(6f, 2.1f, 0.6f, 1f);

    [Tooltip("궤적 본체 색 (머티리얼 _MainColor)")]
    [SerializeField, ColorUsage(false, true)] private Color _heavyMainColor = new Color(1.8f, 0.1f, 0.05f, 1f);

    [Tooltip("궤적 어두운 가장자리 색 (머티리얼 _DarkColor)")]
    [SerializeField, ColorUsage(false, true)] private Color _heavyDarkColor = new Color(0.16f, 0.01f, 0.01f, 1f);

    [SerializeField] private Color _heavySparkColor = new Color(1f, 0.55f, 0.35f, 1f);
    [SerializeField] private Color _heavyEmberColor = new Color(1f, 0.3f, 0.12f, 1f);

    [Tooltip("불티 머티리얼(M_EliteFireballSpark)의 가운데 색. 머티리얼이 녹색이라 강 공격일 때 덮어쓴다")]
    [SerializeField, ColorUsage(false, true)] private Color _heavyParticleCoreColor = new Color(4f, 2.2f, 0.8f, 1f);

    [Tooltip("불티 머티리얼(M_EliteFireballSpark)의 번짐 색 (_GlowColor)")]
    [SerializeField, ColorUsage(false, true)] private Color _heavyParticleGlowColor = new Color(2.5f, 0.5f, 0.05f, 1f);

    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int MainColorId = Shader.PropertyToID("_MainColor");
    private static readonly int DarkColorId = Shader.PropertyToID("_DarkColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int[] SlashColorIds = { CoreColorId, MainColorId, DarkColorId };

    private readonly struct Key
    {
        public readonly Vector3 Inner;
        public readonly Vector3 Outer;
        public readonly float Time;
        public readonly float Distance;

        public Key(Vector3 inner, Vector3 outer, float time, float distance)
        {
            Inner = inner;
            Outer = outer;
            Time = time;
            Distance = distance;
        }
    }

    private readonly List<Key> _keys = new List<Key>();
    private readonly List<Key> _points = new List<Key>();
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector4> _uvs = new List<Vector4>();
    private readonly List<int> _triangles = new List<int>();

    private Mesh _mesh;
    private float _travelled;
    private float _pendingSparks;
    private float _pendingEmbers;
    private float _pendingSmoke;
    private bool _isReleased;

    private void Awake()
    {
        _mesh = new Mesh { name = "EliteScytheSlash" };
        _mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = _mesh;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }

    // 파티클 크기를 엘리트 크기에 맞춘다. 메시는 월드 좌표로 그리므로 루트는 키우지 않는다.
    // 강 공격이면 궤적과 불티·불씨를 빨간색으로 바꾼다.
    public void Begin(float sizeScale, bool isHeavy)
    {
        foreach (ParticleSystem particle in new[] { _sparks, _embers, _smoke })
        {
            if (particle != null)
            {
                particle.transform.localScale = Vector3.one * sizeScale;
            }
        }

        if (isHeavy)
        {
            ApplyHeavyColors();
        }
        else
        {
            ApplyThemeColors();
        }
    }

    // 일반 공격의 녹색 궤적·불티·불씨를 테마 색 설정에 맞춘다. 이 인스턴스에만 적용된다.
    private void ApplyThemeColors()
    {
        EliteTheme.TintRenderer(GetComponent<MeshRenderer>(), SlashColorIds);

        foreach (ParticleSystem particle in new[] { _sparks, _embers, _smoke })
        {
            EliteTheme.TintParticle(particle);
        }
    }

    // 효과마다 새로 만드는 인스턴스라 공유 머티리얼 대신 프로퍼티 블록과 이 인스턴스의 파티클 설정만 바꾼다.
    private void ApplyHeavyColors()
    {
        var block = new MaterialPropertyBlock();
        block.SetColor(CoreColorId, _heavyCoreColor);
        block.SetColor(MainColorId, _heavyMainColor);
        block.SetColor(DarkColorId, _heavyDarkColor);
        GetComponent<MeshRenderer>().SetPropertyBlock(block);

        Recolor(_sparks, _heavySparkColor);
        Recolor(_embers, _heavyEmberColor);

        // 파티클 시작 색은 머티리얼 색에 곱해지므로, 녹색 머티리얼 색도 이 인스턴스에서만 빨갛게 덮어쓴다.
        var particleBlock = new MaterialPropertyBlock();
        particleBlock.SetColor(CoreColorId, _heavyParticleCoreColor);
        particleBlock.SetColor(GlowColorId, _heavyParticleGlowColor);
        SetParticleBlock(_sparks, particleBlock);
        SetParticleBlock(_embers, particleBlock);
    }

    private static void SetParticleBlock(ParticleSystem particle, MaterialPropertyBlock block)
    {
        if (particle != null && particle.TryGetComponent(out ParticleSystemRenderer particleRenderer))
        {
            particleRenderer.SetPropertyBlock(block);
        }
    }

    // 시작 색을 바꾸고, 수명 색 변화는 밝기·투명도만 남기도록 흰색으로 바꿔 시작 색이 그대로 보이게 한다.
    private static void Recolor(ParticleSystem particle, Color color)
    {
        if (particle == null)
            return;

        ParticleSystem.MainModule main = particle.main;
        main.startColor = color;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particle.colorOverLifetime;
        if (!colorOverLifetime.enabled || colorOverLifetime.color.mode != ParticleSystemGradientMode.Gradient)
            return;

        Gradient source = colorOverLifetime.color.gradient;
        GradientColorKey[] keys = source.colorKeys;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i].color = Color.white;
        }

        var whiteGradient = new Gradient();
        whiteGradient.SetKeys(keys, source.alphaKeys);
        colorOverLifetime.color = whiteGradient;
    }

    public void AddSample(Vector3 inner, Vector3 outer)
    {
        if (_isReleased)
            return;

        float now = Time.time;
        if (_keys.Count > 0)
        {
            Key last = _keys[_keys.Count - 1];
            float step = Vector3.Distance(last.Outer, outer);
            _travelled += step;
            EmitAlongEdge(last, inner, outer, step);
        }

        _keys.Add(new Key(inner, outer, now, _travelled));
    }

    // 더 그리지 않고 남은 잔상이 사라지게 둔다.
    public void Release()
    {
        _isReleased = true;
    }

    private void LateUpdate()
    {
        float now = Time.time;
        RemoveExpiredKeys(now);

        if (_keys.Count < MinKeyCount || (_isReleased && now - _keys[_keys.Count - 1].Time > _lifetime))
        {
            _mesh.Clear();
            if (_isReleased && !HasAliveParticles())
            {
                Destroy(gameObject);
            }

            return;
        }

        BuildMesh(now);
    }

    private void EmitAlongEdge(Key from, Vector3 inner, Vector3 outer, float step)
    {
        Vector3 tangent = step > Mathf.Epsilon ? (outer - from.Outer) / step : Vector3.zero;
        Emit(_sparks, ref _pendingSparks, _sparksPerMeter * step, from, inner, outer, tangent, SparkSpread);
        Emit(_embers, ref _pendingEmbers, _embersPerMeter * step, from, inner, outer, tangent, _emitSpread);
        Emit(_smoke, ref _pendingSmoke, _smokePerMeter * step, from, inner, outer, tangent, _emitSpread * SmokeSpreadMultiplier);
    }

    // tangent 방향(휘두르는 방향)으로 조금 끌려가게 방출한다. 속도·수명·크기는 각 파티클 설정을 따른다.
    private static void Emit(
        ParticleSystem particle,
        ref float pending,
        float amount,
        Key from,
        Vector3 inner,
        Vector3 outer,
        Vector3 tangent,
        float spread
    )
    {
        if (particle == null)
            return;

        pending += amount;
        int count = Mathf.FloorToInt(pending);
        if (count <= 0)
            return;

        pending -= count;
        var emitParams = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        float speed = particle.main.startSpeedMultiplier;

        for (int i = 0; i < count; i++)
        {
            float along = Random.value;
            float across = 1f - Random.value * spread;
            var edgeInner = Vector3.Lerp(from.Inner, inner, along);
            var edgeOuter = Vector3.Lerp(from.Outer, outer, along);
            Vector3 outward = (edgeOuter - edgeInner).normalized;

            emitParams.position = Vector3.Lerp(edgeInner, edgeOuter, across);
            emitParams.velocity = (tangent * TangentWeight + outward * OutwardWeight + Random.insideUnitSphere * ScatterWeight) * speed;
            particle.Emit(emitParams, 1);
        }
    }

    private bool HasAliveParticles()
    {
        return (_sparks != null && _sparks.particleCount > 0)
            || (_embers != null && _embers.particleCount > 0)
            || (_smoke != null && _smoke.particleCount > 0);
    }

    private void RemoveExpiredKeys(float now)
    {
        int expired = 0;
        while (expired < _keys.Count - 1 && now - _keys[expired + 1].Time > _lifetime)
        {
            expired++;
        }

        if (expired > 0) _keys.RemoveRange(0, expired);
    }

    private void BuildMesh(float now)
    {
        BuildSmoothPoints();

        _vertices.Clear();
        _uvs.Clear();
        _triangles.Clear();

        foreach (Key point in _points)
        {
            float age = Mathf.Clamp01((now - point.Time) / _lifetime);
            _vertices.Add(point.Inner);
            _vertices.Add(point.Outer);
            _uvs.Add(new Vector4(age, 0f, point.Distance, 0f));
            _uvs.Add(new Vector4(age, 1f, point.Distance, 0f));
        }

        for (int i = 0; i < _points.Count - 1; i++)
        {
            int a = i * 2;
            _triangles.Add(a);
            _triangles.Add(a + 1);
            _triangles.Add(a + 2);
            _triangles.Add(a + 2);
            _triangles.Add(a + 1);
            _triangles.Add(a + 3);
        }

        _mesh.Clear();
        _mesh.SetVertices(_vertices);
        _mesh.SetUVs(0, _uvs);
        _mesh.SetTriangles(_triangles, 0);
        _mesh.RecalculateBounds();
    }

    // 프레임마다 띄엄띄엄 찍힌 기록 사이를 캣멀롬 곡선으로 메워 빠른 휘두르기도 둥근 호로 그린다.
    private void BuildSmoothPoints()
    {
        _points.Clear();
        int last = _keys.Count - 1;

        for (int i = last; i > 0; i--)
        {
            Key k0 = _keys[Mathf.Min(i + 1, last)];
            Key k1 = _keys[i];
            Key k2 = _keys[i - 1];
            Key k3 = _keys[Mathf.Max(i - 2, 0)];

            float length = Mathf.Max(Vector3.Distance(k1.Outer, k2.Outer), Vector3.Distance(k1.Inner, k2.Inner));
            int subdivisions = Mathf.Clamp(Mathf.CeilToInt(length / _segmentLength), 1, _maxSubdivisions);

            for (int step = 0; step < subdivisions; step++)
            {
                float t = (float)step / subdivisions;
                _points.Add(new Key(
                    CatmullRom(k0.Inner, k1.Inner, k2.Inner, k3.Inner, t),
                    CatmullRom(k0.Outer, k1.Outer, k2.Outer, k3.Outer, t),
                    Mathf.Lerp(k1.Time, k2.Time, t),
                    Mathf.Lerp(k1.Distance, k2.Distance, t)
                ));
            }
        }

        _points.Add(_keys[0]);
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return CatmullRomHalf * (
            2f * p1
            + (p2 - p0) * t
            + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
            + (3f * p1 - p0 - 3f * p2 + p3) * t3
        );
    }
}
