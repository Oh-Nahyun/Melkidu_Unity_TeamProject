using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 외형 프리팹이 없는 투사체에 붙이는 런타임 검기. 메시·재질을 만들고 사거리 끝에서 흐려지게 한다.
public class EliteSwordWaveVisual
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly Color NormalColor = new Color(0.36f, 1f, 0.34f, 1f);
    private static readonly Color DangerColor = new Color(1f, 0.24f, 0.18f, 1f);

    private const int Segments = 10;
    private const float MinHeight = 0.3f;
    private const float FadeRangeRatio = 0.2f;
    private const float MinFadeRange = 0.1f;

    private readonly Mesh _mesh;
    private readonly Material _material;
    private readonly Color _color;

    private EliteSwordWaveVisual(Mesh mesh, Material material, Color color)
    {
        _mesh = mesh;
        _material = material;
        _color = color;
    }

    // 셰이더를 찾지 못하면 null 을 돌려주고, 투사체는 외형 없이 판정만 날아간다.
    public static EliteSwordWaveVisual Attach(GameObject owner, EliteAttackData attack, float radius, float sizeScale)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogWarning("[EliteSwordWave] URP Unlit 셰이더를 찾지 못해 검기를 그릴 수 없습니다. 판정만 날아간다.", owner);
            return null;
        }

        Mesh mesh = CreateWaveMesh(Segments);
        owner.AddComponent<MeshFilter>().sharedMesh = mesh;

        MeshRenderer meshRenderer = owner.AddComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        Material material = EliteEffectMaterial.CreateTransparent(shader, "EliteSwordWave (Runtime)", true);
        meshRenderer.sharedMaterial = material;

        // 메시는 폭 2 / 높이 1 / 길이(곡률) 1 기준이라 반지름과 높이만 곱한다.
        owner.transform.localScale = new Vector3(radius, Mathf.Max(MinHeight, attack.Height) * sizeScale, radius);

        Color color = attack.UsesDangerWarning ? DangerColor : EliteTheme.Darken(NormalColor);
        return new EliteSwordWaveVisual(mesh, material, color);
    }

    // 사거리 끝부분에서 서서히 사라진다.
    public void UpdateFade(float traveled, float range)
    {
        float fadeRange = Mathf.Max(MinFadeRange, range * FadeRangeRatio);

        Color color = _color;
        color.a = Mathf.Clamp01((range - traveled) / fadeRange);
        _material.SetColor(BaseColorId, color);
    }

    public void Destroy()
    {
        Object.Destroy(_mesh);
        Object.Destroy(_material);
    }

    // 세로로 세운 [^] 모양 띠. 플레이어 쪽에서는 뒷면을 보므로 양면으로 그린다.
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
