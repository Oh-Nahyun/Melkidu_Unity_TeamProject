using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 가로로 날아가는 초승달 검기 외형(VFX_EliteSlashWave 프리팹). 날아가는 판정은 EliteSwordWave 가 맡고, 이 컴포넌트는 모양만 그린다.
// 본체 뒤로 같은 모양의 잔상을 몇 장 끌고 다니며, 사거리 끝에서 흐려진다.
public class EliteSlashWaveVisual : MonoBehaviour
{
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int GhostId = Shader.PropertyToID("_Ghost");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    private const int ArcSegments = 24;
    private const int DepthSegments = 4;
    private const float MinFadeRange = 0.1f;
    private const float SeedRange = 100f;

    [Tooltip("검기 재질 (M_EliteSlashWave, Elite/SlashWave 셰이더)")]
    [SerializeField] private Material _material;

    [Header("모양 (폭 1 기준)")]
    [Tooltip("앞쪽 날이 가운데에서 앞으로 휘어 나오는 정도. 판정 반지름(폭의 절반)에 곱한다.")]
    [SerializeField, Range(0f, 1f)] private float _bulge = 0.3f;

    [Tooltip("초승달 가운데 두께(뒤로 남는 꼬리 길이). 판정 반지름에 곱한다.")]
    [SerializeField, Range(0.05f, 2f)] private float _thickness = 0.75f;

    [Tooltip("앞쪽 날을 따라 세운 빛줄기 띠의 높이 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다. 정면에서 [ㅡ] 모양으로 보이는 부분이다.")]
    [SerializeField, Min(0.01f)] private float _edgeHeight = 0.35f;

    [Header("등장")]
    [Tooltip("날아가기 시작할 때 폭의 비율. 이 폭에서 시작해 아래 거리 동안 원래 폭으로 펼쳐진다.")]
    [SerializeField, Range(0.1f, 1f)] private float _startWidthRatio = 0.55f;

    [Tooltip("다 펼쳐질 때까지 날아가는 거리 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0.01f)] private float _growDistance = 1.2f;

    [Tooltip("사거리 끝에서 흐려지는 구간의 비율")]
    [SerializeField, Range(0.05f, 1f)] private float _fadeRangeRatio = 0.25f;

    [Header("잔상")]
    [Tooltip("본체 뒤로 끌고 다니는 잔상 수")]
    [SerializeField, Range(0, 6)] private int _ghostCount = 3;

    [Tooltip("잔상 사이 간격. 판정 반지름에 곱한다. 날아간 거리보다 뒤로는 가지 않아서, 출발할 때는 겹쳐 있다가 펼쳐진다.")]
    [SerializeField, Min(0f)] private float _ghostSpacing = 0.35f;

    [Tooltip("잔상이 하나 뒤로 갈 때마다 남는 밝기 비율")]
    [SerializeField, Range(0f, 1f)] private float _ghostAlphaFalloff = 0.55f;

    [Tooltip("잔상이 하나 뒤로 갈 때마다 줄어드는 폭 비율")]
    [SerializeField, Range(0f, 0.5f)] private float _ghostShrink = 0.08f;

    private readonly List<Transform> _layers = new List<Transform>();
    private readonly List<Renderer> _renderers = new List<Renderer>();

    private MaterialPropertyBlock _block;
    private Mesh _mesh;

    private float _halfWidth = 1f;
    private float _sizeScale = 1f;
    private float _seed;

    // EliteSwordWave 가 외형을 붙인 직후 부른다. halfWidth 는 크기 배율이 이미 곱해진 판정 반지름이다.
    public void Setup(float halfWidth, float sizeScale)
    {
        _halfWidth = Mathf.Max(0.01f, halfWidth);
        _sizeScale = Mathf.Max(0.01f, sizeScale);
        _seed = Random.Range(0f, SeedRange);

        if (_material == null)
        {
            Debug.LogWarning("[EliteSlashWaveVisual] 검기 재질이 비어 있어 외형을 그리지 않습니다.", this);
            return;
        }

        _block = new MaterialPropertyBlock();
        _mesh = CreateMesh(_bulge, _thickness);

        // 0번이 본체, 1번부터 잔상이다. 잔상을 먼저 그려야 본체가 위에 겹친다.
        for (int i = 0; i <= _ghostCount; i++)
        {
            CreateLayer(i);
        }

        UpdateTravel(0f, float.MaxValue);
    }

    // 날아간 거리에 따라 펼쳐지고, 잔상을 뒤로 벌리고, 사거리 끝에서 흐려진다.
    public void UpdateTravel(float traveled, float range)
    {
        if (_mesh == null)
        {
            return;
        }

        float grow = Mathf.Clamp01(traveled / (_growDistance * _sizeScale));
        float easedGrow = 1f - (1f - grow) * (1f - grow);
        float widthRatio = Mathf.Lerp(_startWidthRatio, 1f, easedGrow);

        float fadeRange = Mathf.Max(MinFadeRange, range * _fadeRangeRatio);
        float fade = Mathf.Clamp01((range - traveled) / fadeRange);

        float height = _edgeHeight * _sizeScale;

        for (int i = 0; i < _layers.Count; i++)
        {
            // 출발점보다 뒤로 가면 엘리트 몸 안에서 잔상이 보이므로 날아간 거리까지만 벌린다.
            float back = Mathf.Min(_ghostSpacing * _halfWidth * i, traveled);
            float shrink = Mathf.Max(0.1f, 1f - _ghostShrink * i);

            Transform layer = _layers[i];
            layer.localPosition = new Vector3(0f, 0f, -back);
            layer.localScale = new Vector3(_halfWidth * widthRatio * shrink, height, _halfWidth * shrink);

            float alpha = fade * Mathf.Pow(_ghostAlphaFalloff, i);

            _block.SetFloat(FadeId, alpha);
            _block.SetFloat(GhostId, i == 0 ? 0f : 1f);
            _block.SetFloat(SeedId, _seed + i);
            _renderers[i].SetPropertyBlock(_block);
        }
    }

    private void OnDestroy()
    {
        if (_mesh != null)
        {
            Destroy(_mesh);
        }
    }

    private void CreateLayer(int index)
    {
        var layer = new GameObject(index == 0 ? "Body" : $"Ghost{index}");
        layer.layer = gameObject.layer;
        layer.transform.SetParent(transform, false);

        layer.AddComponent<MeshFilter>().sharedMesh = _mesh;

        MeshRenderer meshRenderer = layer.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // 같은 투명 큐 안에서 뒤쪽 잔상부터 그린다.
        meshRenderer.sortingOrder = -index;

        _layers.Add(layer.transform);
        _renderers.Add(meshRenderer);
    }

    // 폭 2(x: -1~1) 기준 메시. 수평으로 누운 초승달 면과 앞쪽 날을 따라 세운 높이 1 의 띠로 이뤄진다.
    // 로컬 z+ 가 날아가는 방향이다. 띠는 스케일 y 로 높이가 정해지고, 면은 y = 0 이라 높이의 영향을 받지 않는다.
    private static Mesh CreateMesh(float bulge, float thickness)
    {
        int arcVertexCount = ArcSegments + 1;
        int planeVertexCount = arcVertexCount * (DepthSegments + 1);
        int bandVertexCount = arcVertexCount * 3;

        var vertices = new List<Vector3>(planeVertexCount + bandVertexCount);
        var uv = new List<Vector2>(planeVertexCount + bandVertexCount);
        var uv2 = new List<Vector2>(planeVertexCount + bandVertexCount);
        var triangles = new List<int>((ArcSegments * (DepthSegments + 2)) * 6);

        // 초승달 가운데가 판정 위치 근처에 오도록 앞뒤로 옮긴다.
        float centerOffset = bulge - thickness * 0.5f;

        for (int depthIndex = 0; depthIndex <= DepthSegments; depthIndex++)
        {
            float v = (float)depthIndex / DepthSegments;

            for (int arcIndex = 0; arcIndex <= ArcSegments; arcIndex++)
            {
                float u = (float)arcIndex / ArcSegments;
                float t = u * 2f - 1f;
                float curve = 1f - t * t;

                // 양 끝으로 갈수록 두께가 0 이 되어 뾰족한 초승달이 된다.
                float front = bulge * curve;
                float z = front - (1f - v) * thickness * Mathf.Sqrt(curve) - centerOffset;

                vertices.Add(new Vector3(t, 0f, z));
                uv.Add(new Vector2(u, v));
                uv2.Add(new Vector2(1f, 0f));
            }
        }

        for (int depthIndex = 0; depthIndex < DepthSegments; depthIndex++)
        {
            int row = depthIndex * arcVertexCount;
            int nextRow = row + arcVertexCount;
            AddStrip(triangles, row, nextRow, ArcSegments);
        }

        // 날 띠: 아래(0)·가운데(1)·위(2) 세 줄. 가운데만 밝다.
        int bandStart = vertices.Count;
        for (int level = 0; level < 3; level++)
        {
            float y = (level - 1) * 0.5f;
            float falloff = level == 1 ? 1f : 0f;

            for (int arcIndex = 0; arcIndex <= ArcSegments; arcIndex++)
            {
                float u = (float)arcIndex / ArcSegments;
                float t = u * 2f - 1f;
                float z = bulge * (1f - t * t) - centerOffset;

                vertices.Add(new Vector3(t, y, z));
                uv.Add(new Vector2(u, 1f));
                uv2.Add(new Vector2(falloff, 1f));
            }
        }

        for (int level = 0; level < 2; level++)
        {
            int row = bandStart + level * arcVertexCount;
            AddStrip(triangles, row, row + arcVertexCount, ArcSegments);
        }

        var mesh = new Mesh
        {
            name = "EliteSlashWave",
            hideFlags = HideFlags.DontSave,
        };

        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, uv2);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }

    private static void AddStrip(List<int> triangles, int row, int nextRow, int segments)
    {
        for (int i = 0; i < segments; i++)
        {
            triangles.Add(row + i);
            triangles.Add(nextRow + i);
            triangles.Add(row + i + 1);

            triangles.Add(nextRow + i);
            triangles.Add(nextRow + i + 1);
            triangles.Add(row + i + 1);
        }
    }
}
