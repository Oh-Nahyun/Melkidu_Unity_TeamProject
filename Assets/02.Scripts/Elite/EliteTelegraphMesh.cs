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
