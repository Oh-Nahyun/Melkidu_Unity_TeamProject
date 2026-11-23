using UnityEngine;

// 보스 공격 예고(무기 번쩍임·바닥 표시)가 함께 쓰는 1m 사각형 메시와 표시용 오브젝트 생성 도우미
public static class BossTelegraphQuad
{
    /// <summary>
    /// 사각형 꼭짓점 위치. 가운데가 원점이고 XY 평면에 놓인다 (UV.y 가 +Y 방향)
    /// </summary>
    private const float HalfSize = 0.5f;

    private static Mesh _mesh;

    // 모든 예고 표시가 함께 쓰는 사각형 메시. 처음 쓸 때 한 번만 만든다
    private static Mesh Mesh
    {
        get
        {
            if (_mesh != null) return _mesh;

            _mesh = new Mesh
            {
                name = "BossTelegraphQuad",
                vertices = new[]
                {
                    new Vector3(-HalfSize, -HalfSize, 0f),
                    new Vector3(HalfSize, -HalfSize, 0f),
                    new Vector3(-HalfSize, HalfSize, 0f),
                    new Vector3(HalfSize, HalfSize, 0f)
                },
                uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(1f, 0f),
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f)
                },
                triangles = new[] { 0, 2, 1, 2, 3, 1 },
                hideFlags = HideFlags.DontSave
            };
            _mesh.RecalculateBounds();

            return _mesh;
        }
    }

    // 사각형 메시를 그리는 숨긴 오브젝트를 만든다. 그림자를 드리우거나 받지 않는다
    public static MeshRenderer Create(string objectName, Material material)
    {
        var quadObject = new GameObject(objectName);
        quadObject.SetActive(false);

        MeshFilter meshFilter = quadObject.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = Mesh;

        MeshRenderer meshRenderer = quadObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        return meshRenderer;
    }
}
