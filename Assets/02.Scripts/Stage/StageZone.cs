using System;
using System.Collections.Generic;
using UnityEngine;

// 스테이지 구역 하나 (연습장·스테이지 1·2·보스·이동 길).
// 씬 뷰에서 꼭짓점을 찍어 다각형 경계를 만들고, 플레이가 시작되면 경계를 따라 투명 벽과 진입 감지 영역을 만든다.
// - 변마다 벽 / 출입구 / 뚫림 중 하나를 고른다. 출입구는 CloseGates·OpenGates로 닫고 연다 (결계)
// - 플레이어가 구역에 들어오거나 나가면 이벤트를 보낸다
// - 구역마다 스폰 지점을 하나 둔다 (게임 시작·구역 재시작 위치)
// - 이동 길은 양옆만 벽으로 막고 양 끝은 "뚫림"으로 두어 구역의 출입구와 잇는다. 들어와도 출입구를 닫지 않는다
// 벽은 Barrier 레이어(플레이어·적과 충돌), 진입 감지 영역은 Trigger 레이어(플레이어와만 충돌)에 만든다.
[RequireComponent(typeof(Rigidbody))]
public class StageZone : MonoBehaviour
{
    private const int MinPointCount = 3;

    [SerializeField] private StageZoneId _zoneId = StageZoneId.Stage1;

    // 게임 시작·구역 재시작 때 플레이어를 놓을 위치. 비어 있으면 구역 오브젝트 위치를 쓴다
    [SerializeField] private Transform _spawnPoint;

    [Header("투명 벽")]
    // 지면에서 위로 세우는 높이 (m)
    [SerializeField] private float _wallHeight = 8f;

    // 지면 아래로 묻는 깊이 (m). 경사에서 벽 아래로 빠져나가지 못하게 한다
    [SerializeField] private float _wallDepth = 3f;

    [SerializeField] private float _wallThickness = 1f;

    [Header("출입구 (결계)")]
    // 시작할 때 출입구를 닫아 둘지
    [SerializeField] private bool _gatesClosedOnStart;

    // 플레이어가 구역에 들어오면 출입구를 바로 닫을지 (기획: 들어서면 결계가 닫힌다). 이동 길에서는 무시한다
    [SerializeField] private bool _closeGatesOnPlayerEnter = true;

    // 경계 꼭짓점 (이 오브젝트 기준 로컬 좌표). 순서대로 이어지고 마지막 점은 첫 점과 이어진다
    [SerializeField] private List<Vector3> _points = new List<Vector3>();

    // 변 i는 점 i에서 점 i+1로 가는 변이다. _points와 개수를 맞춘다
    [SerializeField] private List<ZoneEdgeMode> _edgeModes = new List<ZoneEdgeMode>();

    private readonly List<Collider> _gateColliders = new List<Collider>();
    private int _playerOverlapCount;
    private bool _areGatesClosed;

    public StageZoneId ZoneId => _zoneId;
    public Transform SpawnPoint => _spawnPoint != null ? _spawnPoint : transform;
    public bool IsPath => _zoneId == StageZoneId.Path;
    public bool IsPlayerInside => _playerOverlapCount > 0;
    public bool AreGatesClosed => _areGatesClosed;
    public int PointCount => _points.Count;
    public float WallHeight => _wallHeight;

    // 플레이어가 구역 안으로 들어왔다
    public event Action<StageZone> PlayerEntered;

    // 플레이어가 구역 밖으로 나갔다
    public event Action<StageZone> PlayerExited;

    // 출입구가 닫힘(true) / 열림(false)으로 바뀌었다. 결계 연출에서 구독한다
    public event Action<StageZone, bool> GatesChanged;

    private void Reset()
    {
        SetupRigidbody();
    }

    private void Awake()
    {
        SetupRigidbody();
        BuildColliders();
        SetGatesClosed(_gatesClosedOnStart);
    }

    private void OnValidate()
    {
        while (_edgeModes.Count < _points.Count)
            _edgeModes.Add(ZoneEdgeMode.Wall);

        while (_edgeModes.Count > _points.Count)
            _edgeModes.RemoveAt(_edgeModes.Count - 1);
    }

    public void CloseGates()
    {
        SetGatesClosed(true);
    }

    public void OpenGates()
    {
        SetGatesClosed(false);
    }

    public Vector3 GetWorldPoint(int index)
    {
        return transform.TransformPoint(_points[index]);
    }

    public ZoneEdgeMode GetEdgeMode(int index)
    {
        return index < _edgeModes.Count ? _edgeModes[index] : ZoneEdgeMode.Wall;
    }

    // 위에서 내려다봤을 때 위치가 구역 경계 안에 있는지
    public bool Contains(Vector3 worldPosition)
    {
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        bool inside = false;

        for (int i = 0, j = _points.Count - 1; i < _points.Count; j = i++)
        {
            Vector3 a = _points[i];
            Vector3 b = _points[j];
            bool crosses = (a.z > local.z) != (b.z > local.z);
            if (crosses && local.x < (b.x - a.x) * (local.z - a.z) / (b.z - a.z) + a.x)
                inside = !inside;
        }

        return inside;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.layer != Layers.Player)
            return;

        _playerOverlapCount++;
        if (_playerOverlapCount != 1)
            return;

        if (_closeGatesOnPlayerEnter && !IsPath)
            CloseGates();

        PlayerEntered?.Invoke(this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.layer != Layers.Player || _playerOverlapCount == 0)
            return;

        _playerOverlapCount--;
        if (_playerOverlapCount == 0)
            PlayerExited?.Invoke(this);
    }

    private void SetGatesClosed(bool closed)
    {
        _areGatesClosed = closed;
        foreach (Collider gate in _gateColliders)
            gate.enabled = closed;

        GatesChanged?.Invoke(this, closed);
    }

    // 트리거 이벤트를 받으려면 리지드바디가 필요하다. 움직이지 않도록 키네마틱으로 둔다
    private void SetupRigidbody()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    private void BuildColliders()
    {
        int count = _points.Count;
        if (count < MinPointCount)
        {
            Debug.LogWarning($"[StageZone] {name}: 꼭짓점이 {MinPointCount}개보다 적어 벽을 만들지 않았습니다.", this);
            return;
        }

        Transform walls = CreateChild("Walls", Layers.Barrier);
        for (int i = 0; i < count; i++)
        {
            ZoneEdgeMode mode = GetEdgeMode(i);
            if (mode == ZoneEdgeMode.Open)
                continue;

            BoxCollider wall = CreateWall(walls, _points[i], _points[(i + 1) % count], i);
            if (mode == ZoneEdgeMode.Gate)
                _gateColliders.Add(wall);
        }

        List<int> triangles = Triangulate(_points);
        if (triangles.Count == 0)
        {
            Debug.LogWarning($"[StageZone] {name}: 경계가 꼬여 있어 진입 감지 영역을 만들지 못했습니다. 변끼리 엇갈리지 않게 점 순서를 확인하세요.", this);
            return;
        }

        GetHeightRange(out float minY, out float maxY);
        Transform volume = CreateChild("Volume", Layers.Trigger);
        for (int i = 0; i < triangles.Count; i += 3)
        {
            var part = new GameObject($"Part_{i / 3}");
            part.layer = Layers.Trigger;
            part.transform.SetParent(volume, false);

            MeshCollider meshCollider = part.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = CreatePrism(
                _points[triangles[i]],
                _points[triangles[i + 1]],
                _points[triangles[i + 2]],
                minY - _wallDepth,
                maxY + _wallHeight
            );
            meshCollider.convex = true;
            meshCollider.isTrigger = true;
        }
    }

    private Transform CreateChild(string childName, int layer)
    {
        var child = new GameObject(childName);
        child.layer = layer;
        child.transform.SetParent(transform, false);
        return child.transform;
    }

    private BoxCollider CreateWall(Transform parent, Vector3 from, Vector3 to, int index)
    {
        var flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
        float length = flat.magnitude;
        float bottom = Mathf.Min(from.y, to.y) - _wallDepth;
        float top = Mathf.Max(from.y, to.y) + _wallHeight;

        var wall = new GameObject($"Edge_{index}");
        wall.layer = parent.gameObject.layer;
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = new Vector3((from.x + to.x) * 0.5f, (bottom + top) * 0.5f, (from.z + to.z) * 0.5f);
        wall.transform.localRotation = length > 0f ? Quaternion.LookRotation(flat) : Quaternion.identity;

        // 모서리끼리 틈이 생기지 않도록 두께만큼 길게 만든다
        BoxCollider box = wall.AddComponent<BoxCollider>();
        box.size = new Vector3(_wallThickness, top - bottom, length + _wallThickness);
        return box;
    }

    private void GetHeightRange(out float minY, out float maxY)
    {
        minY = float.MaxValue;
        maxY = float.MinValue;
        foreach (Vector3 point in _points)
        {
            minY = Mathf.Min(minY, point.y);
            maxY = Mathf.Max(maxY, point.y);
        }
    }

    // 삼각형 하나를 위아래로 늘인 기둥 메시 (볼록 메시 콜라이더용)
    private static Mesh CreatePrism(Vector3 a, Vector3 b, Vector3 c, float bottom, float top)
    {
        var mesh = new Mesh();
        mesh.vertices = new[]
        {
            new Vector3(a.x, bottom, a.z),
            new Vector3(b.x, bottom, b.z),
            new Vector3(c.x, bottom, c.z),
            new Vector3(a.x, top, a.z),
            new Vector3(b.x, top, b.z),
            new Vector3(c.x, top, c.z)
        };
        mesh.triangles = new[]
        {
            0, 2, 1,
            3, 4, 5,
            0, 1, 4, 0, 4, 3,
            1, 2, 5, 1, 5, 4,
            2, 0, 3, 2, 3, 5
        };
        mesh.RecalculateBounds();
        return mesh;
    }

    // 위에서 본 다각형(X·Z)을 삼각형으로 나눈다 (귀 자르기). 꼬인 다각형이면 빈 목록을 돌려준다
    private static List<int> Triangulate(List<Vector3> points)
    {
        var result = new List<int>();
        var remaining = new List<int>();
        for (int i = 0; i < points.Count; i++)
            remaining.Add(i);

        float orientation = Mathf.Sign(SignedArea(points));
        while (remaining.Count > MinPointCount)
        {
            bool clipped = false;
            for (int i = 0; i < remaining.Count; i++)
            {
                int prev = remaining[(i + remaining.Count - 1) % remaining.Count];
                int current = remaining[i];
                int next = remaining[(i + 1) % remaining.Count];
                if (!IsEar(points, remaining, prev, current, next, orientation))
                    continue;

                result.Add(prev);
                result.Add(current);
                result.Add(next);
                remaining.RemoveAt(i);
                clipped = true;
                break;
            }

            if (!clipped)
                return new List<int>();
        }

        result.AddRange(remaining);
        return result;
    }

    private static bool IsEar(List<Vector3> points, List<int> remaining, int prev, int current, int next, float orientation)
    {
        Vector3 a = points[prev];
        Vector3 b = points[current];
        Vector3 c = points[next];
        if (Cross(a, b, c) * orientation <= 0f)
            return false;

        foreach (int index in remaining)
        {
            if (index == prev || index == current || index == next)
                continue;

            Vector3 p = points[index];
            bool inside = Cross(a, b, p) * orientation >= 0f
                && Cross(b, c, p) * orientation >= 0f
                && Cross(c, a, p) * orientation >= 0f;
            if (inside)
                return false;
        }

        return true;
    }

    private static float Cross(Vector3 o, Vector3 a, Vector3 b)
    {
        return (a.x - o.x) * (b.z - o.z) - (a.z - o.z) * (b.x - o.x);
    }

    private static float SignedArea(List<Vector3> points)
    {
        float area = 0f;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
            area += points[j].x * points[i].z - points[i].x * points[j].z;

        return area * 0.5f;
    }
}
