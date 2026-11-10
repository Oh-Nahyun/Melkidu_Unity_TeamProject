using System.Collections.Generic;
using UnityEngine;

// 예고 표시용 절차 메시.
// XZ 평면에 만들기 때문에 회전 없이 지면에 눕는다. (반지름 1 기준)
public static class EliteTelegraphMesh
{
    // 가운데가 채워진 원판. 스케일을 0 → 1 로 키우면 "차오르는" 연출이 된다.
    public static Mesh CreateDisc(int segments)
    {
        segments = Mathf.Max(3, segments);

        var vertices = new List<Vector3>(segments + 1);
        var uv = new List<Vector2>(segments + 1);
        var triangles = new List<int>(segments * 3);

        vertices.Add(Vector3.zero);
        uv.Add(new Vector2(0.5f, 0.5f));

        for (int i = 0; i < segments; i++)
        {
            float angle = Mathf.PI * 2f * i / segments;
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);

            vertices.Add(new Vector3(x, 0f, z));
            uv.Add(new Vector2(x * 0.5f + 0.5f, z * 0.5f + 0.5f));
        }

        for (int i = 0; i < segments; i++)
        {
            int current = i + 1;
            int next = (i + 1) % segments + 1;

            triangles.Add(0);
            triangles.Add(next);
            triangles.Add(current);
        }

        return Build("EliteTelegraphDisc", vertices, uv, triangles);
    }

    // innerRadius ~ outerRadius 링. 테두리와 타격 펄스에 쓴다.
    public static Mesh CreateRing(int segments, float innerRadius, float outerRadius)
    {
        segments = Mathf.Max(3, segments);

        var vertices = new List<Vector3>(segments * 2);
        var uv = new List<Vector2>(segments * 2);
        var triangles = new List<int>(segments * 6);

        for (int i = 0; i < segments; i++)
        {
            float angle = Mathf.PI * 2f * i / segments;
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);
            float u = (float)i / segments;

            vertices.Add(new Vector3(x * innerRadius, 0f, z * innerRadius));
            uv.Add(new Vector2(u, 0f));

            vertices.Add(new Vector3(x * outerRadius, 0f, z * outerRadius));
            uv.Add(new Vector2(u, 1f));
        }

        for (int i = 0; i < segments; i++)
        {
            int inner = i * 2;
            int outer = inner + 1;
            int nextInner = ((i + 1) % segments) * 2;
            int nextOuter = nextInner + 1;

            triangles.Add(inner);
            triangles.Add(nextInner);
            triangles.Add(outer);

            triangles.Add(outer);
            triangles.Add(nextInner);
            triangles.Add(nextOuter);
        }

        return Build("EliteTelegraphRing", vertices, uv, triangles);
    }

    // 원점에서 +Z 로 뻗는 직사각형 띠. 폭 1 / 길이 1 기준.
    // 원형 공격 대신 직선으로 날아가는 검기의 위험 범위를 표시할 때 쓴다.
    public static Mesh CreateLane()
    {
        var vertices = new List<Vector3>(4);
        var uv = new List<Vector2>(4);
        var triangles = new List<int>(6);

        AddQuad(
            vertices,
            uv,
            triangles,
            new Vector3(-0.5f, 0f, 0f),
            new Vector3(0.5f, 0f, 0f),
            new Vector3(-0.5f, 0f, 1f),
            new Vector3(0.5f, 0f, 1f));

        return Build("EliteTelegraphLane", vertices, uv, triangles);
    }

    // 같은 띠의 테두리. thickness 는 폭/길이 1 기준 두께.
    public static Mesh CreateLaneFrame(float thickness)
    {
        thickness = Mathf.Clamp(thickness, 0.005f, 0.25f);

        var vertices = new List<Vector3>(16);
        var uv = new List<Vector2>(16);
        var triangles = new List<int>(24);

        // 뒤쪽 변
        AddQuad(
            vertices,
            uv,
            triangles,
            new Vector3(-0.5f, 0f, 0f),
            new Vector3(0.5f, 0f, 0f),
            new Vector3(-0.5f, 0f, thickness),
            new Vector3(0.5f, 0f, thickness));

        // 앞쪽 변
        AddQuad(
            vertices,
            uv,
            triangles,
            new Vector3(-0.5f, 0f, 1f - thickness),
            new Vector3(0.5f, 0f, 1f - thickness),
            new Vector3(-0.5f, 0f, 1f),
            new Vector3(0.5f, 0f, 1f));

        // 왼쪽 변
        AddQuad(
            vertices,
            uv,
            triangles,
            new Vector3(-0.5f, 0f, 0f),
            new Vector3(-0.5f + thickness, 0f, 0f),
            new Vector3(-0.5f, 0f, 1f),
            new Vector3(-0.5f + thickness, 0f, 1f));

        // 오른쪽 변
        AddQuad(
            vertices,
            uv,
            triangles,
            new Vector3(0.5f - thickness, 0f, 0f),
            new Vector3(0.5f, 0f, 0f),
            new Vector3(0.5f - thickness, 0f, 1f),
            new Vector3(0.5f, 0f, 1f));

        return Build("EliteTelegraphLaneFrame", vertices, uv, triangles);
    }

    private static void AddQuad(
        List<Vector3> vertices,
        List<Vector2> uv,
        List<int> triangles,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d)
    {
        int start = vertices.Count;

        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);

        uv.Add(new Vector2(0f, 0f));
        uv.Add(new Vector2(1f, 0f));
        uv.Add(new Vector2(0f, 1f));
        uv.Add(new Vector2(1f, 1f));

        triangles.Add(start);
        triangles.Add(start + 2);
        triangles.Add(start + 1);

        triangles.Add(start + 1);
        triangles.Add(start + 2);
        triangles.Add(start + 3);
    }

    private static Mesh Build(string name, List<Vector3> vertices, List<Vector2> uv, List<int> triangles)
    {
        var mesh = new Mesh
        {
            name = name,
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
