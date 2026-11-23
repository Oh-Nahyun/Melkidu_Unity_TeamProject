using System.Collections.Generic;
using UnityEngine;

// 부서진 조각의 잘린 면을 막는 단면 메시를 만든다 (에디터에서 조각을 만들 때 쓴다).
// 소품을 격자로 나눈 칸의 경계면마다, 그 면을 지나는 원래 삼각형의 변과 면이 만나는 점을 모아 소품 전체의 단면 다각형을 만든다.
// 단면을 경계면 위 칸마다 잘라, 경계 양쪽 조각에 하나씩 서로 반대쪽을 보게 붙인다.
// 그래서 여러 조각을 겹쳐 만든 둥근 건초더미처럼 속이 빈 모델도, 잘린 쪽에서 보면 꽉 찬 단면이 보인다.
// 다각형은 가운데에서 방향별로 가장 먼 점을 이어 만든다. 볼록 껍질과 달리 잘록한 허리(건초더미 등) 밖으로 삐져나오지 않는다.
// 막대 묶음처럼 서로 떨어진 덩어리는 덩어리마다 따로 단면을 만들어, 막대 사이가 판으로 이어지지 않게 한다.
// 단면은 그 자리에 가장 많이 걸친 재질로 칠한다. 오크통·상자처럼 원래 속이 빈 소품에는 쓰지 않는다
public static class SolidChunkFiller
{
    // 들쭉날쭉한 조각 가장자리 밖으로 삐져나오지 않게 단면을 가운데 쪽으로 줄이는 비율
    private const float CapShrink = 0.95f;

    // 단면 UV를 한 점 쪽으로 모으는 비율. 여러 소품이 한 장에 그려진 텍스처에서 다른 그림으로 넘어가지 않게 좁힌다
    private const float CapUvSpread = 0.25f;

    // 다각형을 만들 수 있는 최소 점 수
    private const int MinCapPoints = 3;

    // 단면 둘레를 나누는 방향 수
    private const int RingDirections = 24;

    // 위치가 이 거리(m) 안이면 같은 점으로 본다. UV 이음매 때문에 갈라진 꼭짓점을 이어 덩어리를 찾기 위해서다
    private const float WeldDistance = 0.001f;

    // 이보다 넓이가 작은 단면 조각은 버린다 (m²)
    private const float MinPieceArea = 1e-6f;

    private const int AxisCount = 3;

    // 삼각형 꼭짓점 수
    private const int CornerCount = 3;

    // 소품 루트 기준으로 옮긴 원래 삼각형 하나
    public readonly struct SourceTriangle
    {
        public readonly Vector3 A;
        public readonly Vector3 B;
        public readonly Vector3 C;
        public readonly Vector2 UvA;
        public readonly Vector2 UvB;
        public readonly Vector2 UvC;
        public readonly Material Material;

        public SourceTriangle(
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector2 uvA,
            Vector2 uvB,
            Vector2 uvC,
            Material material
        )
        {
            A = a;
            B = b;
            C = c;
            UvA = uvA;
            UvB = uvB;
            UvC = uvC;
            Material = material;
        }
    }

    // 조각 하나에 붙일 단면. 정점·삼각형은 소품 루트 기준이며 삼각형은 Normal 쪽이 앞면이다
    public class Cap
    {
        public Vector3Int Cell;
        public Vector3 Normal;
        public Material Material;
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();
    }

    // 경계면 위의 교차점 하나
    private readonly struct PlanePoint
    {
        public readonly Vector2 Position;
        public readonly Vector2 Uv;
        public readonly Material Material;

        public PlanePoint(Vector2 position, Vector2 uv, Material material)
        {
            Position = position;
            Uv = uv;
            Material = material;
        }
    }

    // 경계면 위 평면 좌표와 UV를 함께 가진 점 (칸 경계로 자를 때 UV도 같이 나눈다)
    private readonly struct FlatVertex
    {
        public readonly Vector2 Position;
        public readonly Vector2 Uv;

        public FlatVertex(Vector2 position, Vector2 uv)
        {
            Position = position;
            Uv = uv;
        }
    }

    // 지금 단면을 만드는 경계면
    private readonly struct CutPlane
    {
        public readonly int Axis;
        public readonly int First;
        public readonly int Second;
        public readonly int Step;
        public readonly float Offset;

        public CutPlane(int axis, int step, float offset)
        {
            Axis = axis;
            First = (axis + 1) % AxisCount;
            Second = (axis + 2) % AxisCount;
            Step = step;
            Offset = offset;
        }

        // 평면 좌표를 소품 루트 기준 3D 좌표로 바꾼다
        public Vector3 ToPoint(Vector2 flat)
        {
            Vector3 point = Vector3.zero;
            point[Axis] = Offset;
            point[First] = flat.x;
            point[Second] = flat.y;
            return point;
        }
    }

    // filledCells: 조각이 있는 칸. 양쪽 중 조각이 있는 쪽에만 단면을 붙인다
    // separateLumps: 서로 떨어진 덩어리마다 따로 단면을 만든다 (막대 묶음 등)
    public static List<Cap> Build(
        List<SourceTriangle> triangles,
        Bounds bounds,
        Vector3Int cells,
        HashSet<Vector3Int> filledCells,
        bool separateLumps
    )
    {
        var caps = new List<Cap>();
        int[] lumps = separateLumps ? FindLumps(triangles) : new int[triangles.Count];
        var buckets = new Dictionary<int, List<PlanePoint>>();
        for (int axis = 0; axis < AxisCount; axis++)
        {
            for (int step = 1; step < cells[axis]; step++)
            {
                var plane = new CutPlane(axis, step, bounds.min[axis] + bounds.size[axis] * step / cells[axis]);
                buckets.Clear();
                for (int i = 0; i < triangles.Count; i++)
                {
                    SourceTriangle triangle = triangles[i];
                    if (!buckets.TryGetValue(lumps[i], out List<PlanePoint> points))
                    {
                        points = new List<PlanePoint>();
                        buckets.Add(lumps[i], points);
                    }

                    AddCrossing(triangle.A, triangle.UvA, triangle.B, triangle.UvB, triangle.Material, plane, points);
                    AddCrossing(triangle.B, triangle.UvB, triangle.C, triangle.UvC, triangle.Material, plane, points);
                    AddCrossing(triangle.C, triangle.UvC, triangle.A, triangle.UvA, triangle.Material, plane, points);
                }

                foreach (List<PlanePoint> points in buckets.Values)
                    AddPlaneCaps(points, plane, bounds, cells, filledCells, caps);
            }
        }

        return caps;
    }

    // 변이 경계면을 지나면 만나는 점을 평면 좌표로 모은다
    private static void AddCrossing(
        Vector3 from,
        Vector2 fromUv,
        Vector3 to,
        Vector2 toUv,
        Material material,
        in CutPlane plane,
        List<PlanePoint> points
    )
    {
        float fromDistance = from[plane.Axis] - plane.Offset;
        float toDistance = to[plane.Axis] - plane.Offset;
        if (fromDistance > 0f == toDistance > 0f)
            return;

        float t = fromDistance / (fromDistance - toDistance);
        var position = Vector3.Lerp(from, to, t);
        var flat = new Vector2(position[plane.First], position[plane.Second]);
        points.Add(new PlanePoint(flat, Vector2.Lerp(fromUv, toUv, t), material));
    }

    // 한 경계면의 단면 다각형을 만들고, 경계면 위 칸마다 잘라 양쪽 조각에 붙인다
    private static void AddPlaneCaps(
        List<PlanePoint> points,
        in CutPlane plane,
        Bounds bounds,
        Vector3Int cells,
        HashSet<Vector3Int> filledCells,
        List<Cap> caps
    )
    {
        if (points.Count < MinCapPoints)
            return;

        Vector2 center = Vector2.zero;
        foreach (PlanePoint point in points)
            center += point.Position;

        center /= points.Count;
        List<int> ring = GetStarRing(points, center);
        if (ring.Count < MinCapPoints)
            return;

        Vector2 baseUv = points[ring[0]].Uv;
        var outline = new List<FlatVertex>(ring.Count);
        foreach (int index in ring)
        {
            Vector2 position = center + (points[index].Position - center) * CapShrink;
            outline.Add(new FlatVertex(position, Vector2.Lerp(baseUv, points[index].Uv, CapUvSpread)));
        }

        Material material = GetMainMaterial(points);
        float[] firstEdges = GetCellEdges(bounds, cells, plane.First);
        float[] secondEdges = GetCellEdges(bounds, cells, plane.Second);
        var centerVertex = new FlatVertex(center, baseUv);
        var triangle = new List<FlatVertex>(CornerCount);
        for (int i = 0; i < outline.Count; i++)
        {
            triangle.Clear();
            triangle.Add(centerVertex);
            triangle.Add(outline[i]);
            triangle.Add(outline[(i + 1) % outline.Count]);
            for (int first = 0; first < cells[plane.First]; first++)
            {
                for (int second = 0; second < cells[plane.Second]; second++)
                {
                    List<FlatVertex> piece = ClipToRect(triangle, firstEdges[first], firstEdges[first + 1], secondEdges[second], secondEdges[second + 1]);
                    if (piece.Count < MinCapPoints || GetArea(piece) < MinPieceArea)
                        continue;

                    var lowerCell = new Vector3Int();
                    lowerCell[plane.Axis] = plane.Step - 1;
                    lowerCell[plane.First] = first;
                    lowerCell[plane.Second] = second;
                    Vector3Int upperCell = lowerCell;
                    upperCell[plane.Axis] = plane.Step;

                    Vector3 normal = Vector3.zero;
                    normal[plane.Axis] = 1f;
                    if (filledCells.Contains(lowerCell))
                        caps.Add(CreateCap(piece, plane, lowerCell, normal, material));

                    if (filledCells.Contains(upperCell))
                        caps.Add(CreateCap(piece, plane, upperCell, -normal, material));
                }
            }
        }
    }

    // 칸 경계 좌표. 맨 앞과 맨 끝은 끝없이 열어 두어 소품 범위 밖으로 조금 나간 단면도 버리지 않는다
    private static float[] GetCellEdges(Bounds bounds, Vector3Int cells, int axis)
    {
        float[] edges = new float[cells[axis] + 1];
        for (int i = 0; i <= cells[axis]; i++)
            edges[i] = bounds.min[axis] + bounds.size[axis] * i / cells[axis];

        edges[0] = float.NegativeInfinity;
        edges[cells[axis]] = float.PositiveInfinity;
        return edges;
    }

    // 볼록 다각형을 사각형 안쪽만 남기고 자른다
    private static List<FlatVertex> ClipToRect(List<FlatVertex> polygon, float firstMin, float firstMax, float secondMin, float secondMax)
    {
        List<FlatVertex> result = ClipAgainst(polygon, 0, firstMin, true);
        result = ClipAgainst(result, 0, firstMax, false);
        result = ClipAgainst(result, 1, secondMin, true);
        return ClipAgainst(result, 1, secondMax, false);
    }

    // component 좌표가 limit 쪽(keepGreater면 이상, 아니면 이하)인 부분만 남긴다
    private static List<FlatVertex> ClipAgainst(List<FlatVertex> polygon, int component, float limit, bool keepGreater)
    {
        var result = new List<FlatVertex>(polygon.Count + 1);
        if (float.IsInfinity(limit))
        {
            result.AddRange(polygon);
            return result;
        }

        for (int i = 0; i < polygon.Count; i++)
        {
            FlatVertex current = polygon[i];
            FlatVertex next = polygon[(i + 1) % polygon.Count];
            bool currentInside = IsInside(current.Position[component], limit, keepGreater);
            bool nextInside = IsInside(next.Position[component], limit, keepGreater);
            if (currentInside)
                result.Add(current);

            if (currentInside == nextInside)
                continue;

            float t = (limit - current.Position[component]) / (next.Position[component] - current.Position[component]);
            result.Add(new FlatVertex(Vector2.Lerp(current.Position, next.Position, t), Vector2.Lerp(current.Uv, next.Uv, t)));
        }

        return result;
    }

    private static bool IsInside(float value, float limit, bool keepGreater)
    {
        return keepGreater ? value >= limit : value <= limit;
    }

    private static float GetArea(List<FlatVertex> polygon)
    {
        float twiceArea = 0f;
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 a = polygon[i].Position;
            Vector2 b = polygon[(i + 1) % polygon.Count].Position;
            twiceArea += a.x * b.y - b.x * a.y;
        }

        return Mathf.Abs(twiceArea) * 0.5f;
    }

    // 볼록한 단면 조각을 부채꼴 삼각형으로 나눈다. normal 쪽이 앞면이 되게 감는다
    private static Cap CreateCap(List<FlatVertex> piece, in CutPlane plane, Vector3Int cell, Vector3 normal, Material material)
    {
        var cap = new Cap { Cell = cell, Normal = normal, Material = material };
        foreach (FlatVertex vertex in piece)
        {
            cap.Vertices.Add(plane.ToPoint(vertex.Position));
            cap.Uvs.Add(vertex.Uv);
        }

        Vector3 winding = Vector3.zero;
        for (int i = 1; i + 1 < cap.Vertices.Count; i++)
            winding += Vector3.Cross(cap.Vertices[i] - cap.Vertices[0], cap.Vertices[i + 1] - cap.Vertices[0]);

        bool flip = Vector3.Dot(winding, normal) < 0f;
        for (int i = 1; i + 1 < cap.Vertices.Count; i++)
        {
            cap.Triangles.Add(0);
            cap.Triangles.Add(flip ? i + 1 : i);
            cap.Triangles.Add(flip ? i : i + 1);
        }

        return cap;
    }

    // 가운데에서 방향을 RingDirections개로 나눠, 방향마다 가장 먼 점을 둘레 순서대로 고른다
    private static List<int> GetStarRing(List<PlanePoint> points, Vector2 center)
    {
        int[] farthest = new int[RingDirections];
        float[] distances = new float[RingDirections];
        for (int i = 0; i < RingDirections; i++)
            farthest[i] = -1;

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 offset = points[i].Position - center;
            float angle = Mathf.Atan2(offset.y, offset.x) + Mathf.PI;
            int direction = Mathf.Clamp((int)(angle / (2f * Mathf.PI) * RingDirections), 0, RingDirections - 1);
            float distance = offset.sqrMagnitude;
            if (farthest[direction] >= 0 && distance <= distances[direction])
                continue;

            farthest[direction] = i;
            distances[direction] = distance;
        }

        var ring = new List<int>();
        foreach (int index in farthest)
        {
            if (index >= 0)
                ring.Add(index);
        }

        return ring;
    }

    private static Material GetMainMaterial(List<PlanePoint> points)
    {
        var counts = new Dictionary<Material, int>();
        Material best = points[0].Material;
        int bestCount = 0;
        foreach (PlanePoint point in points)
        {
            if (point.Material == null)
                continue;

            counts.TryGetValue(point.Material, out int count);
            count++;
            counts[point.Material] = count;
            if (count <= bestCount)
                continue;

            best = point.Material;
            bestCount = count;
        }

        return best;
    }

    // 꼭짓점을 함께 쓰는 삼각형끼리 같은 덩어리 번호를 준다
    private static int[] FindLumps(List<SourceTriangle> triangles)
    {
        var lookup = new Dictionary<Vector3Int, int>();
        var parents = new List<int>();
        int[] corners = new int[triangles.Count * CornerCount];
        for (int i = 0; i < triangles.Count; i++)
        {
            corners[i * CornerCount] = GetWeldId(triangles[i].A, lookup, parents);
            corners[i * CornerCount + 1] = GetWeldId(triangles[i].B, lookup, parents);
            corners[i * CornerCount + 2] = GetWeldId(triangles[i].C, lookup, parents);
            Union(parents, corners[i * CornerCount], corners[i * CornerCount + 1]);
            Union(parents, corners[i * CornerCount], corners[i * CornerCount + 2]);
        }

        int[] lumps = new int[triangles.Count];
        for (int i = 0; i < triangles.Count; i++)
            lumps[i] = Find(parents, corners[i * CornerCount]);

        return lumps;
    }

    private static int GetWeldId(Vector3 position, Dictionary<Vector3Int, int> lookup, List<int> parents)
    {
        var key = Vector3Int.RoundToInt(position / WeldDistance);
        if (lookup.TryGetValue(key, out int id))
            return id;

        id = parents.Count;
        lookup.Add(key, id);
        parents.Add(id);
        return id;
    }

    private static int Find(List<int> parents, int id)
    {
        while (parents[id] != id)
        {
            parents[id] = parents[parents[id]];
            id = parents[id];
        }

        return id;
    }

    private static void Union(List<int> parents, int a, int b)
    {
        int rootA = Find(parents, a);
        int rootB = Find(parents, b);
        if (rootA != rootB)
            parents[rootB] = rootA;
    }
}
