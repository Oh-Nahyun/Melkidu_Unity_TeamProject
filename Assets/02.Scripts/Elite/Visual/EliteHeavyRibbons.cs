using System.Collections.Generic;
using UnityEngine;

// 강 공격 기운의 3D 띠. 몸 둘레를 감는 휘어진 띠 메시를 몇 개씩 피워 올렸다가 흩어지게 한다.
// 띠마다 감는 각도(한 바퀴보다 짧게)·반지름·기울기·높이·도는 방향이 달라, 완전한 나선이 아니라 제각각 감기는 기운으로 보인다.
// 메시는 띠가 생길 때 한 번 만들고, 움직임은 Transform과 셰이더(_Age)로만 준다. 기준 위치는 부모(엘리트 발밑)다.
public class EliteHeavyRibbons : MonoBehaviour
{
    private static readonly int AgeId = Shader.PropertyToID("_Age");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    // 시드 범위. 셰이더 노이즈 위치를 띠마다 다르게 한다.
    private const float MaxSeed = 100f;

    // 반지름이 띠를 따라 출렁이는 횟수
    private const float WobbleCycles = 1.3f;

    [SerializeField] private Material _material;

    [Tooltip("동시에 보일 수 있는 띠 수")]
    [SerializeField, Min(1)] private int _maxRibbons = 12;

    [Tooltip("강도 1일 때 초당 생기는 띠 수")]
    [SerializeField, Min(0f)] private float _spawnRate = 10f;

    [Tooltip("띠 하나가 사는 시간(초)")]
    [SerializeField] private Vector2 _lifetime = new Vector2(1.1f, 1.8f);

    [Tooltip("감는 각도(도). 한 바퀴보다 짧게 둬야 나선처럼 보이지 않는다")]
    [SerializeField] private Vector2 _arcDegrees = new Vector2(70f, 200f);

    [Tooltip("몸 중심에서 띠까지 거리(m)")]
    [SerializeField] private Vector2 _radius = new Vector2(0.5f, 0.85f);

    [Tooltip("띠가 생기는 높이(m)")]
    [SerializeField] private Vector2 _baseHeight = new Vector2(0.1f, 1.6f);

    [Tooltip("띠 한쪽 끝에서 반대쪽 끝까지 오르는 높이(m). 음수면 내려가며 감긴다")]
    [SerializeField] private Vector2 _slope = new Vector2(-0.3f, 0.7f);

    [Tooltip("띠 폭(m)")]
    [SerializeField] private Vector2 _width = new Vector2(0.3f, 0.6f);

    [Tooltip("띠가 기울어지는 각도(도)")]
    [SerializeField] private Vector2 _tiltDegrees = new Vector2(-22f, 22f);

    [Tooltip("사는 동안 떠오르는 높이(m)")]
    [SerializeField] private Vector2 _rise = new Vector2(0.4f, 0.9f);

    [Tooltip("사는 동안 도는 속도(도/초). 방향은 띠마다 무작위다")]
    [SerializeField] private Vector2 _spinDegrees = new Vector2(25f, 70f);

    [Tooltip("반지름이 띠를 따라 출렁이는 비율")]
    [SerializeField, Range(0f, 0.5f)] private float _radiusWobble = 0.18f;

    [Tooltip("띠 폭 가운데가 바깥으로 부푸는 정도(m)")]
    [SerializeField, Min(0f)] private float _bulge = 0.06f;

    [Tooltip("띠를 따라 나누는 조각 수")]
    [SerializeField, Min(2)] private int _segments = 28;

    [Tooltip("띠 폭을 나누는 줄 수")]
    [SerializeField, Min(2)] private int _rows = 4;

    private sealed class Ribbon
    {
        public Transform Transform;
        public MeshRenderer Renderer;
        public Mesh Mesh;
        public bool IsAlive;
        public float Age;
        public float Lifetime;
        public float Rise;
        public float Spin;
        public float Yaw;
        public float Seed;
        public Quaternion Tilt;
    }

    private readonly List<Ribbon> _ribbons = new List<Ribbon>();
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector2> _uvs = new List<Vector2>();
    private readonly List<int> _triangles = new List<int>();
    private MaterialPropertyBlock _block;
    private float _strength;
    private float _spawnBudget;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        for (int i = 0; i < _maxRibbons; i++)
        {
            _ribbons.Add(CreateRibbon(i));
        }
    }

    private void OnDestroy()
    {
        foreach (Ribbon ribbon in _ribbons)
        {
            if (ribbon.Mesh != null)
            {
                Destroy(ribbon.Mesh);
            }
        }
    }

    // 0이면 새 띠를 만들지 않고, 남은 띠는 제 수명대로 흩어진다.
    public void SetStrength(float strength)
    {
        _strength = Mathf.Max(0f, strength);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;

        _spawnBudget += deltaTime * _spawnRate * _strength;
        while (_spawnBudget >= 1f)
        {
            _spawnBudget -= 1f;
            Spawn();
        }

        if (_strength <= 0f)
        {
            _spawnBudget = 0f;
        }

        foreach (Ribbon ribbon in _ribbons)
        {
            if (ribbon.IsAlive)
            {
                Tick(ribbon, deltaTime);
            }
        }
    }

    private Ribbon CreateRibbon(int index)
    {
        var ribbonObject = new GameObject("Ribbon" + index);
        ribbonObject.layer = gameObject.layer;
        ribbonObject.transform.SetParent(transform, false);

        var mesh = new Mesh { name = "EliteHeavyRibbon" };
        mesh.MarkDynamic();
        ribbonObject.AddComponent<MeshFilter>().sharedMesh = mesh;

        MeshRenderer meshRenderer = ribbonObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.enabled = false;

        return new Ribbon { Transform = ribbonObject.transform, Renderer = meshRenderer, Mesh = mesh };
    }

    private void Spawn()
    {
        Ribbon ribbon = _ribbons.Find(candidate => !candidate.IsAlive);
        if (ribbon == null)
            return;

        ribbon.IsAlive = true;
        ribbon.Age = 0f;
        ribbon.Lifetime = Random.Range(_lifetime.x, _lifetime.y);
        ribbon.Rise = Random.Range(_rise.x, _rise.y);
        ribbon.Spin = Random.Range(_spinDegrees.x, _spinDegrees.y) * (Random.value < 0.5f ? -1f : 1f);
        ribbon.Yaw = Random.Range(0f, 360f);
        ribbon.Seed = Random.Range(0f, MaxSeed);
        ribbon.Tilt = Quaternion.Euler(Random.Range(_tiltDegrees.x, _tiltDegrees.y), 0f, Random.Range(_tiltDegrees.x, _tiltDegrees.y));

        BuildMesh(ribbon.Mesh, Random.Range(_baseHeight.x, _baseHeight.y));
        ribbon.Renderer.enabled = true;
        Tick(ribbon, 0f);
    }

    private void Tick(Ribbon ribbon, float deltaTime)
    {
        ribbon.Age += deltaTime;
        float progress = ribbon.Age / ribbon.Lifetime;
        if (progress >= 1f)
        {
            ribbon.IsAlive = false;
            ribbon.Renderer.enabled = false;
            return;
        }

        ribbon.Transform.localPosition = Vector3.up * (ribbon.Rise * progress);
        ribbon.Transform.localRotation = Quaternion.AngleAxis(ribbon.Yaw + ribbon.Spin * ribbon.Age, Vector3.up) * ribbon.Tilt;

        _block.SetFloat(AgeId, progress);
        _block.SetFloat(SeedId, ribbon.Seed);
        ribbon.Renderer.SetPropertyBlock(_block);
    }

    // 원점 둘레로 감는 휘어진 띠. 폭은 세로로 서고, 폭 가운데가 바깥으로 조금 부풀어 납작해 보이지 않는다.
    private void BuildMesh(Mesh mesh, float baseHeight)
    {
        float arc = Random.Range(_arcDegrees.x, _arcDegrees.y) * Mathf.Deg2Rad;
        float radius = Random.Range(_radius.x, _radius.y);
        float slope = Random.Range(_slope.x, _slope.y);
        float width = Random.Range(_width.x, _width.y);
        float wobblePhase = Random.Range(0f, Mathf.PI * 2f);

        _vertices.Clear();
        _uvs.Clear();
        _triangles.Clear();

        for (int i = 0; i <= _segments; i++)
        {
            float along = (float)i / _segments;
            float angle = arc * along;
            var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float wobble = 1f + _radiusWobble * Mathf.Sin(along * Mathf.PI * 2f * WobbleCycles + wobblePhase);
            Vector3 center = outward * (radius * wobble) + Vector3.up * (baseHeight + slope * along);

            for (int j = 0; j < _rows; j++)
            {
                float across = (float)j / (_rows - 1);
                Vector3 offset = Vector3.up * ((across - 0.5f) * width) + outward * (_bulge * Mathf.Sin(across * Mathf.PI));
                _vertices.Add(center + offset);
                _uvs.Add(new Vector2(along, across));
            }
        }

        for (int i = 0; i < _segments; i++)
        {
            for (int j = 0; j < _rows - 1; j++)
            {
                int a = i * _rows + j;
                int b = a + _rows;
                _triangles.Add(a);
                _triangles.Add(b);
                _triangles.Add(a + 1);
                _triangles.Add(a + 1);
                _triangles.Add(b);
                _triangles.Add(b + 1);
            }
        }

        mesh.Clear();
        mesh.SetVertices(_vertices);
        mesh.SetUVs(0, _uvs);
        mesh.SetTriangles(_triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}
