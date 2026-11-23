using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 쌍검 스킬 일괄 절단 때 화면을 조각내 떨어뜨린다.
// 절단 순간 메인 카메라를 후처리 없이 한 번 더 렌더링해 HDR 스냅샷을 찍는다 (화면 UI는 찍히지 않아 그대로 남는다).
// 절단선으로 화면 사각형을 볼록 다각형 조각들로 자르고, 카메라 앞에 화면과 픽셀 단위로 겹치게 세운 뒤
// 틈이 벌어졌다가 → 바깥으로 밀리며 기울고 떨어져 사라지게 한다. 그 아래로 실제 게임 화면이 드러난다.
// 시간은 히트스톱과 무관하게 실제 시간으로 흐른다
public class PlayerScreenShatter : MonoBehaviour
{
    [SerializeField] private Material _material;              // PlayerScreenShatter 셰이더 머티리얼 (실행 중에는 사본을 쓴다)
    [SerializeField] private float _pieceDistance = 1f;       // 조각을 세울 카메라 앞 거리 (기울어도 근평면에 잘리지 않게 여유를 둔다)
    [SerializeField] private float _crackSeparation = 0.004f; // 틈이 벌어질 때 조각이 각 절단선에서 멀어지는 거리 (화면 높이 비율)
    [SerializeField] private float _minSpreadSpeed = 0.15f;   // 화면 바깥으로 밀리는 속도 (화면 높이/초)
    [SerializeField] private float _maxSpreadSpeed = 0.45f;
    [SerializeField] private float _gravity = 1.5f;           // 떨어지는 가속도 (화면 높이/초²)
    [SerializeField] private float _maxTiltSpeed = 70f;       // 화면 안쪽으로 기우는 회전 속도 (도/초)
    [SerializeField] private float _maxSpinSpeed = 30f;       // 화면 위에서 도는 회전 속도 (도/초)
    [SerializeField] private float _minRecedeSpeed = 0.05f;   // 카메라에서 멀어지는 속도 (화면 높이/초). 원근으로 작아진다
    [SerializeField] private float _maxRecedeSpeed = 0.3f;

    // PlayerScreenCutLines·셰이더의 선 배열 크기와 같아야 한다
    private const int MaxLines = 8;
    private const float MinPieceArea = 0.00001f;
    private const int SnapshotDepthBits = 24;

    private static readonly int SnapshotId = Shader.PropertyToID("_SnapshotTex");
    private static readonly int LinesId = Shader.PropertyToID("_Lines");
    private static readonly int LineCountId = Shader.PropertyToID("_LineCount");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int HeatId = Shader.PropertyToID("_Heat");

    // 조각 하나: 메시와 움직임 값 (위치·속도는 화면 높이 단위, 회전은 도)
    private sealed class Piece
    {
        public GameObject Root;
        public Transform Transform;
        public Mesh Mesh;
        public Vector3 BasePosition;
        public Vector3 CrackOffset;
        public Vector3 Velocity;
        public Vector3 AngularVelocity;
    }

    private readonly List<Piece> _pieces = new List<Piece>();
    private readonly List<List<Vector2>> _polygons = new List<List<Vector2>>();
    private readonly List<List<Vector2>> _splitPolygons = new List<List<Vector2>>();
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector2> _uvs = new List<Vector2>();
    private readonly List<int> _triangles = new List<int>();
    private readonly Vector4[] _lines = new Vector4[MaxLines];

    private Camera _camera;
    private Transform _root;
    private Material _materialInstance;
    private RenderTexture _snapshot;
    private int _activePieceCount;
    private float _startTime;
    private float _crackTime;
    private float _fallTime;
    private bool _hasSnapshot;
    private bool _isPlaying;

    private void OnDestroy()
    {
        foreach (Piece piece in _pieces)
        {
            if (piece.Mesh != null) Destroy(piece.Mesh);
        }

        if (_root != null) Destroy(_root.gameObject);
        if (_materialInstance != null) Destroy(_materialInstance);

        if (_snapshot != null)
        {
            _snapshot.Release();
            Destroy(_snapshot);
        }
    }

    // 지금 화면을 스냅샷으로 찍는다. 후처리 전 HDR 이미지라 조각이 다시 후처리를 거쳐도 색이 두 번 보정되지 않는다
    public void Capture()
    {
        Stop();
        _hasSnapshot = false;
        if (!EnsureResources()) return;

        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = _snapshot };
        if (!RenderPipeline.SupportsRenderRequest(_camera, request)) return;

        UniversalAdditionalCameraData cameraData = _camera.GetUniversalAdditionalCameraData();
        bool renderPostProcessing = cameraData.renderPostProcessing;
        cameraData.renderPostProcessing = false;
        RenderPipeline.SubmitRenderRequest(_camera, request);
        cameraData.renderPostProcessing = renderPostProcessing;

        _hasSnapshot = true;
    }

    // 스냅샷을 절단선으로 조각내 화면에 겹쳐 세우고, crackTime 동안 틈을 벌린 뒤 fallTime 동안 떨어뜨린다.
    // lines: x·y 선이 지나는 화면 위치(x는 0~1), z 각도(라디안, 화면 비율 공간)
    public void Play(Vector4[] lines, int lineCount, float crackTime, float fallTime)
    {
        if (!_hasSnapshot || lineCount <= 0) return;

        lineCount = Mathf.Min(lineCount, MaxLines);
        System.Array.Copy(lines, _lines, lineCount);

        float aspect = _camera.aspect;
        BuildPolygons(aspect, lineCount);

        // 조각 공간 1 = 화면 높이. 카메라 앞 _pieceDistance에서 화면 높이만큼 키우면 움직이기 전엔 화면과 정확히 겹친다
        float frustumHeight = 2f * _pieceDistance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        _root.localPosition = new Vector3(0f, 0f, _pieceDistance);
        _root.localRotation = Quaternion.identity;
        _root.localScale = Vector3.one * frustumHeight;

        var center = new Vector2(aspect * 0.5f, 0.5f);
        _activePieceCount = _polygons.Count;

        for (int i = 0; i < _activePieceCount; i++)
        {
            SetupPiece(GetPiece(i), _polygons[i], center, aspect, lineCount);
        }

        for (int i = _activePieceCount; i < _pieces.Count; i++)
        {
            _pieces[i].Root.SetActive(false);
        }

        _materialInstance.SetVectorArray(LinesId, _lines);
        _materialInstance.SetFloat(LineCountId, lineCount);
        _crackTime = crackTime;
        _fallTime = fallTime;
        _startTime = Time.unscaledTime;
        _isPlaying = true;
        _root.gameObject.SetActive(true);
        UpdatePieces(0f);
    }

    // 조각을 바로 치운다 (스킬이 끊기거나 새로 찍을 때)
    public void Stop()
    {
        _isPlaying = false;
        if (_root != null) _root.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!_isPlaying) return;

        float elapsed = Time.unscaledTime - _startTime;
        UpdatePieces(elapsed);

        if (elapsed >= _crackTime + _fallTime) Stop();
    }

    // 틈 벌어짐 → 밀림·기울어짐·낙하. 조각은 떨어지며 흐려지고, 가장자리 빛은 식는다
    private void UpdatePieces(float elapsed)
    {
        float crack = Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(_crackTime, Mathf.Epsilon));
        float fallElapsed = Mathf.Max(elapsed - _crackTime, 0f);
        float fall = Mathf.Clamp01(fallElapsed / Mathf.Max(_fallTime, Mathf.Epsilon));
        Vector3 drop = Vector3.down * (0.5f * _gravity * fallElapsed * fallElapsed);

        _materialInstance.SetFloat(AlphaId, 1f - (fall * fall));
        _materialInstance.SetFloat(HeatId, 1f - fall);

        for (int i = 0; i < _activePieceCount; i++)
        {
            Piece piece = _pieces[i];
            piece.Transform.localPosition = piece.BasePosition + (piece.CrackOffset * crack) + (piece.Velocity * fallElapsed) + drop;
            piece.Transform.localRotation = Quaternion.Euler(piece.AngularVelocity * fallElapsed);
        }
    }

    // 화면 사각형(화면 비율 공간: 너비 aspect, 높이 1)을 절단선마다 두 쪽으로 나눠 볼록 다각형 조각들을 만든다
    private void BuildPolygons(float aspect, int lineCount)
    {
        _polygons.Clear();
        _polygons.Add(new List<Vector2>
        {
            new Vector2(0f, 0f),
            new Vector2(aspect, 0f),
            new Vector2(aspect, 1f),
            new Vector2(0f, 1f)
        });

        for (int i = 0; i < lineCount; i++)
        {
            GetLine(_lines[i], aspect, out Vector2 origin, out Vector2 normal);
            _splitPolygons.Clear();

            foreach (List<Vector2> polygon in _polygons)
            {
                var front = new List<Vector2>();
                var back = new List<Vector2>();
                SplitPolygon(polygon, origin, normal, front, back);

                if (GetArea(front) > MinPieceArea) _splitPolygons.Add(front);
                if (GetArea(back) > MinPieceArea) _splitPolygons.Add(back);
            }

            _polygons.Clear();
            _polygons.AddRange(_splitPolygons);
        }
    }

    // 꼭짓점이 선의 어느 쪽인지(법선과의 내적 부호)로 나누고, 선을 가로지르는 변에는 교점을 양쪽에 넣는다
    private static void SplitPolygon(List<Vector2> polygon, Vector2 origin, Vector2 normal, List<Vector2> front, List<Vector2> back)
    {
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 current = polygon[i];
            Vector2 next = polygon[(i + 1) % polygon.Count];
            float currentSide = Vector2.Dot(current - origin, normal);
            float nextSide = Vector2.Dot(next - origin, normal);

            if (currentSide >= 0f) front.Add(current);
            else back.Add(current);

            if ((currentSide >= 0f) == (nextSide >= 0f)) continue;

            var crossing = Vector2.Lerp(current, next, currentSide / (currentSide - nextSide));
            front.Add(crossing);
            back.Add(crossing);
        }
    }

    // 신발끈 공식으로 구한 다각형 넓이
    private static float GetArea(List<Vector2> polygon)
    {
        float doubleArea = 0f;
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 current = polygon[i];
            Vector2 next = polygon[(i + 1) % polygon.Count];
            doubleArea += (current.x * next.y) - (next.x * current.y);
        }

        return Mathf.Abs(doubleArea) * 0.5f;
    }

    private static void GetLine(Vector4 line, float aspect, out Vector2 origin, out Vector2 normal)
    {
        origin = new Vector2(line.x * aspect, line.y);
        normal = new Vector2(-Mathf.Sin(line.z), Mathf.Cos(line.z));
    }

    // 조각 메시를 만들고 움직임을 정한다. UV는 원래 화면 위치라 스냅샷의 그 자리를 그대로 보여 준다
    private void SetupPiece(Piece piece, List<Vector2> polygon, Vector2 center, float aspect, int lineCount)
    {
        Vector2 centroid = Vector2.zero;
        foreach (Vector2 point in polygon)
        {
            centroid += point;
        }

        centroid /= polygon.Count;

        _vertices.Clear();
        _uvs.Clear();
        _triangles.Clear();

        foreach (Vector2 point in polygon)
        {
            _vertices.Add(point - centroid);
            _uvs.Add(new Vector2(point.x / aspect, point.y));
        }

        for (int i = 1; i < polygon.Count - 1; i++)
        {
            _triangles.Add(0);
            _triangles.Add(i);
            _triangles.Add(i + 1);
        }

        piece.Mesh.Clear();
        piece.Mesh.SetVertices(_vertices);
        piece.Mesh.SetUVs(0, _uvs);
        piece.Mesh.SetTriangles(_triangles, 0);
        piece.Mesh.RecalculateBounds();

        // 모든 절단선에서 멀어지는 방향을 더한다. 선 하나를 사이에 둔 이웃 조각은 그 선의 법선 방향으로만 서로 달라 틈이 정확히 선을 따라 벌어진다
        Vector2 crack = Vector2.zero;
        for (int i = 0; i < lineCount; i++)
        {
            GetLine(_lines[i], aspect, out Vector2 origin, out Vector2 normal);
            crack += normal * (Vector2.Dot(centroid - origin, normal) >= 0f ? 1f : -1f);
        }

        Vector2 spread = (centroid - center).normalized + crack.normalized;
        if (spread.sqrMagnitude <= Mathf.Epsilon) spread = Random.insideUnitCircle;
        spread.Normalize();

        Vector2 tilt = Random.insideUnitCircle.normalized * Random.Range(0f, _maxTiltSpeed);

        piece.BasePosition = new Vector3(centroid.x - center.x, centroid.y - center.y, 0f);
        piece.CrackOffset = crack * _crackSeparation;
        piece.Velocity = ((Vector3)spread * Random.Range(_minSpreadSpeed, _maxSpreadSpeed)) + (Vector3.forward * Random.Range(_minRecedeSpeed, _maxRecedeSpeed));
        piece.AngularVelocity = new Vector3(tilt.x, tilt.y, Random.Range(-_maxSpinSpeed, _maxSpinSpeed));
        piece.Root.SetActive(true);
    }

    private Piece GetPiece(int index)
    {
        while (_pieces.Count <= index)
        {
            var root = new GameObject($"Piece_{_pieces.Count}");
            root.transform.SetParent(_root, false);

            var mesh = new Mesh { name = $"DualBladeSkillScreenPiece_{_pieces.Count}" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer pieceRenderer = root.AddComponent<MeshRenderer>();
            pieceRenderer.sharedMaterial = _materialInstance;
            pieceRenderer.shadowCastingMode = ShadowCastingMode.Off;
            pieceRenderer.receiveShadows = false;

            _pieces.Add(new Piece { Root = root, Transform = root.transform, Mesh = mesh });
        }

        return _pieces[index];
    }

    // 메인 카메라 아래 조각 루트, 머티리얼 사본, 화면 크기의 스냅샷 텍스처를 준비한다 (화면 크기가 바뀌면 다시 만든다)
    private bool EnsureResources()
    {
        if (_material == null) return false;

        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return false;

        if (_materialInstance == null) _materialInstance = new Material(_material);

        if (_root == null)
        {
            _root = new GameObject("DualBladeSkillScreenShatter").transform;
            _root.SetParent(_camera.transform, false);
            _root.gameObject.SetActive(false);
        }

        int width = _camera.pixelWidth;
        int height = _camera.pixelHeight;
        if (_snapshot != null && (_snapshot.width != width || _snapshot.height != height))
        {
            _snapshot.Release();
            Destroy(_snapshot);
            _snapshot = null;
        }

        if (_snapshot == null)
        {
            _snapshot = new RenderTexture(width, height, SnapshotDepthBits, RenderTextureFormat.ARGBHalf) { name = "DualBladeSkillScreenSnapshot" };
            _materialInstance.SetTexture(SnapshotId, _snapshot);
        }

        return true;
    }
}
