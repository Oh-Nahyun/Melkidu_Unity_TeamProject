using UnityEngine;
using UnityEngine.Rendering;

// EliteTelegraph 의 런타임 렌더러 오브젝트 구성, 절차적 메시/재질 생성 및 파괴, 시각적 갱신을 전담하는 렌더러 클래스.
public class EliteTelegraphRenderer
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private Transform _root;
    private Transform _edgeTransform;
    private Transform _fillTransform;
    private Transform _pulseTransform;

    private Material _edgeMaterial;
    private Material _fillMaterial;
    private Material _pulseMaterial;

    private Mesh _ringMesh;
    private Mesh _discMesh;
    private Mesh _laneMesh;
    private Mesh _laneFrameMesh;

    private EliteAttack.AttackShape _shape;
    private float _radius;
    private float _distance;
    private float _length;

    public bool IsCreated => _root != null;

    public void EnsureCreated(Transform parent, Shader customShader, int segments, float edgeWidth)
    {
        if (_root != null)
        {
            return;
        }

        Shader shader = customShader != null ? customShader : Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogWarning("[EliteTelegraphRenderer] URP Unlit 셰이더를 찾지 못했습니다.");
            return;
        }

        var rootObject = new GameObject("EliteTelegraph (Runtime)");
        _root = rootObject.transform;
        _root.SetParent(parent, false);

        _ringMesh = EliteTelegraphMesh.CreateRing(segments, 1f - edgeWidth, 1f);
        _discMesh = EliteTelegraphMesh.CreateDisc(segments);
        _laneMesh = EliteTelegraphMesh.CreateLane();
        _laneFrameMesh = EliteTelegraphMesh.CreateLaneFrame(edgeWidth);

        _edgeTransform = CreateRenderer("Edge", _ringMesh, shader, out _edgeMaterial);
        _fillTransform = CreateRenderer("Fill", _discMesh, shader, out _fillMaterial);
        _pulseTransform = CreateRenderer("Pulse", _ringMesh, shader, out _pulseMaterial);

        // 원판이 테두리 위에 겹쳐 그려지지 않게 살짝 내린다.
        _fillTransform.localPosition = new Vector3(0f, -0.002f, 0f);

        _edgeTransform.GetComponent<MeshRenderer>().sortingOrder = 1;
        _fillTransform.GetComponent<MeshRenderer>().sortingOrder = 0;
        _pulseTransform.GetComponent<MeshRenderer>().sortingOrder = 2;

        _root.gameObject.SetActive(false);
    }

    public void Setup(EliteAttack.AttackShape shape, float radius, float distance, float length)
    {
        _shape = shape;
        _radius = radius;
        _distance = distance;
        _length = length;

        if (_root != null)
        {
            _root.gameObject.SetActive(true);
            SelectMeshes();
        }
    }

    public void SetActive(bool active)
    {
        if (_root != null)
        {
            _root.gameObject.SetActive(active);
        }
    }

    // 예고 루트는 엘리트의 자식이라 반지름·길이는 엘리트 스케일을 그대로 물려받는다.
    // 판정 중심까지의 거리만 월드 좌표로 직접 계산하므로 여기에 크기 배율(sizeScale)을 곱한다.
    public void RefreshTransform(
        Vector3 position,
        Vector3 forward,
        Quaternion rotation,
        float groundOffset,
        float sizeScale
    )
    {
        if (_root == null)
        {
            return;
        }

        _root.position = position + Vector3.up * groundOffset + forward * (_distance * sizeScale);
        _root.rotation = rotation;
    }

    public void ApplyVisuals(Color color, float edgeAlpha, float fillAlpha, float pulseAlpha, float pulseSpread,
        float charge01, float pulse01, float fade01)
    {
        if (_root == null)
        {
            return;
        }

        float fade = Mathf.Clamp01(fade01);

        if (_shape == EliteAttack.AttackShape.Projectile)
        {
            float width = _radius * 2f;
            float fillLength = Mathf.Max(0.01f, _length * Mathf.Clamp01(charge01));
            float pulseWidth = width * Mathf.Lerp(1f, 1f + pulseSpread, 1f - pulse01);

            _edgeTransform.localScale = new Vector3(width, 1f, _length);
            _fillTransform.localScale = new Vector3(width, 1f, fillLength);
            _pulseTransform.localScale = new Vector3(pulseWidth, 1f, _length);
        }
        else
        {
            float fillScale = _radius * Mathf.Clamp01(charge01);
            float pulseScale = _radius * Mathf.Lerp(1f, 1f + pulseSpread, 1f - pulse01);

            _edgeTransform.localScale = new Vector3(_radius, 1f, _radius);
            _fillTransform.localScale = new Vector3(fillScale, 1f, fillScale);
            _pulseTransform.localScale = new Vector3(pulseScale, 1f, pulseScale);
        }

        Color edge = color;
        edge.a = edgeAlpha * fade;
        _edgeMaterial.SetColor(BaseColorId, edge);

        Color fill = color;
        fill.a = fillAlpha * fade;
        _fillMaterial.SetColor(BaseColorId, fill);

        var pulse = Color.Lerp(color, Color.white, 0.55f);
        pulse.a = pulseAlpha * pulse01 * fade;
        _pulseMaterial.SetColor(BaseColorId, pulse);
    }

    public void Destroy()
    {
        if (_ringMesh != null) Object.Destroy(_ringMesh);
        if (_discMesh != null) Object.Destroy(_discMesh);
        if (_laneMesh != null) Object.Destroy(_laneMesh);
        if (_laneFrameMesh != null) Object.Destroy(_laneFrameMesh);

        if (_edgeMaterial != null) Object.Destroy(_edgeMaterial);
        if (_fillMaterial != null) Object.Destroy(_fillMaterial);
        if (_pulseMaterial != null) Object.Destroy(_pulseMaterial);
    }

    private void SelectMeshes()
    {
        bool lane = _shape == EliteAttack.AttackShape.Projectile;
        _edgeTransform.GetComponent<MeshFilter>().sharedMesh = lane ? _laneFrameMesh : _ringMesh;
        _fillTransform.GetComponent<MeshFilter>().sharedMesh = lane ? _laneMesh : _discMesh;
        _pulseTransform.GetComponent<MeshFilter>().sharedMesh = lane ? _laneFrameMesh : _ringMesh;
    }

    private Transform CreateRenderer(string name, Mesh mesh, Shader shader, out Material material)
    {
        var childObject = new GameObject(name);
        Transform child = childObject.transform;
        child.SetParent(_root, false);

        MeshFilter filter = childObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer meshRenderer = childObject.AddComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        material = EliteEffectMaterial.CreateTransparent(shader, "EliteTelegraph (Runtime)", false);
        meshRenderer.sharedMaterial = material;

        return child;
    }
}
