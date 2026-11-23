using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 지형 풀 베기(칼 궤적 순서 + 끝에서부터 깎여 사라지기)를 한 번에 설정한다.
// 1. 지형의 Paint Trees 프로토타입 중 풀(낮은 것)만 골라, 같은 메시에 Grass Burn 머티리얼을 쓴 사라지는 풀 프리팹을 새로 만든다.
//    원본 프리팹·메시·머티리얼은 읽기만 하고 바꾸지 않는다 (메시는 참조만, 머티리얼은 텍스처만 복사).
// 2. 열린 씬에 TerrainGrassCutter를 두고 지형·짝을 연결한다. 불씨 파티클은 쓰지 않는다.
// 지형 에셋(TerrainData)은 바꾸지 않는다.
// 이전 방식(그루터기·윗동·불씨 파티클)으로 만들었던 에셋이 남아 있으면 지운다.
// 다시 실행하면 같은 경로의 에셋을 덮어쓴다 (프리팹·머티리얼 GUID 유지).
public static class GrassBurnSetup
{
    private const string PrefabFolder = "Assets/03.Prefabs/Environment/GrassBurn";
    private const string MaterialFolder = "Assets/09.Materials/Environment/GrassBurn";
    private const string CutterName = "GrassCutter";
    private const string PieceName = "Piece";
    private const string BurnShaderName = "Environment/Grass Burn";
    private const string MainTexProperty = "_MainTex";
    private const string BaseMapProperty = "_BaseMap";
    private const string CutoffProperty = "_Cutoff";

    // 이전 방식(그루터기·윗동·불씨 파티클)에서 만든 에셋. 남아 있으면 지운다
    private static readonly string[] ObsoletePaths =
    {
        "Assets/03.Prefabs/Environment/GrassStub",
        "Assets/05.Models/GrassStub",
        "Assets/09.Materials/Environment/Grass/GrassClip.mat",
        PrefabFolder + "/FX_GrassEmber.prefab",
        MaterialFolder + "/GrassEmber.mat"
    };

    // 이 높이(m)보다 높은 프로토타입은 나무로 보고 베지 않는다
    private const float MaxGrassHeight = 2.5f;

    private const int BoxCornerCount = 8;
    private const int CornerMaxX = 1;
    private const int CornerMaxY = 2;
    private const int CornerMaxZ = 4;

    [MenuItem("Tools/Map/풀 베기 설정")]
    private static void Setup()
    {
        Terrain terrain = FindTerrain();

        if (terrain == null || terrain.terrainData == null)
        {
            EditorUtility.DisplayDialog("풀 베기 설정", "씬에서 지형(Terrain)을 찾지 못했습니다.\n지형을 선택하고 다시 실행하세요.", "확인");
            return;
        }

        var report = new StringBuilder();
        DeleteObsoleteAssets(report);

        EnsureFolder(PrefabFolder);
        EnsureFolder(MaterialFolder);

        var pairs = new List<TerrainGrassCutter.BurnPair>();
        var done = new HashSet<GameObject>();
        var burnMaterials = new Dictionary<Material, Material>();

        foreach (TreePrototype prototype in terrain.terrainData.treePrototypes)
        {
            GameObject source = prototype.prefab;
            if (source == null || !done.Add(source)) continue;

            if (!IsGrass(source))
            {
                report.AppendLine($"- {source.name}: 높아서 나무로 보고 건너뜀");
                continue;
            }

            GameObject burn = CreateBurnPrefab(source, burnMaterials);

            if (burn == null)
            {
                report.AppendLine($"- {source.name}: 메시를 찾지 못해 건너뜀");
                continue;
            }

            pairs.Add(new TerrainGrassCutter.BurnPair(source, burn));
            report.AppendLine($"- {source.name} → {burn.name}");
        }

        TerrainGrassCutter cutter = PlaceCutter(terrain, pairs);

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = cutter.gameObject;

        EditorUtility.DisplayDialog(
            "풀 베기 설정",
            $"사라지는 풀 {pairs.Count}종을 만들고 씬에 {CutterName}를 연결했습니다.\n\n{report}\n씬을 저장하세요.",
            "확인"
        );
    }

    private static void DeleteObsoleteAssets(StringBuilder report)
    {
        foreach (string path in ObsoletePaths)
        {
            if (!AssetDatabase.IsValidFolder(path) && AssetDatabase.LoadAssetAtPath<Object>(path) == null) continue;

            AssetDatabase.DeleteAsset(path);
            report.AppendLine($"- 이전 에셋 삭제: {path}");
        }
    }

    private static Terrain FindTerrain()
    {
        if (Selection.activeGameObject != null)
        {
            Terrain selected = Selection.activeGameObject.GetComponentInParent<Terrain>();
            if (selected != null) return selected;
        }

        if (Terrain.activeTerrain != null) return Terrain.activeTerrain;

        return Object.FindAnyObjectByType<Terrain>();
    }

    // 프리팹 루트 기준으로 메시들을 감싸는 높이가 MaxGrassHeight 이하면 풀로 본다
    private static bool IsGrass(GameObject prefab)
    {
        MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>(true);
        if (filters.Length == 0) return false;

        var rootToWorld = Matrix4x4.Scale(prefab.transform.localScale);
        Matrix4x4 worldToRoot = prefab.transform.worldToLocalMatrix;
        float minY = float.MaxValue;
        float maxY = float.MinValue;

        foreach (MeshFilter filter in filters)
        {
            if (filter.sharedMesh == null) continue;

            Matrix4x4 meshToRoot = rootToWorld * worldToRoot * filter.transform.localToWorldMatrix;
            Bounds bounds = filter.sharedMesh.bounds;

            // 상자 꼭짓점 8개: 비트 0·1·2가 x·y·z의 최대 쪽을 뜻한다
            for (int corner = 0; corner < BoxCornerCount; corner++)
            {
                Vector3 local = bounds.min;
                if ((corner & CornerMaxX) != 0) local.x = bounds.max.x;
                if ((corner & CornerMaxY) != 0) local.y = bounds.max.y;
                if ((corner & CornerMaxZ) != 0) local.z = bounds.max.z;

                float y = meshToRoot.MultiplyPoint3x4(local).y;
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
        }

        return maxY > minY && maxY - minY <= MaxGrassHeight;
    }

    // 루트는 풀 뿌리(원본 프리팹과 같은 크기), 첫 자식 Piece가 가장 가까운 LOD 메시를 Grass Burn 머티리얼로 그린다
    private static GameObject CreateBurnPrefab(GameObject source, Dictionary<Material, Material> burnMaterials)
    {
        MeshFilter filter = FindLod0Filter(source);
        if (filter == null) return null;

        MeshRenderer sourceRenderer = filter.GetComponent<MeshRenderer>();
        var root = new GameObject($"{source.name}_Burn");
        root.transform.localScale = source.transform.localScale;

        var piece = new GameObject(PieceName);
        piece.transform.SetParent(root.transform, false);

        Matrix4x4 toSource = source.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        piece.transform.localPosition = toSource.GetPosition();
        piece.transform.localRotation = toSource.rotation;
        piece.transform.localScale = toSource.lossyScale;

        piece.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;

        Material[] sourceMaterials = sourceRenderer.sharedMaterials;
        var materials = new Material[sourceMaterials.Length];

        for (int i = 0; i < sourceMaterials.Length; i++)
        {
            materials[i] = GetBurnMaterial(sourceMaterials[i], burnMaterials);
        }

        MeshRenderer pieceRenderer = piece.AddComponent<MeshRenderer>();
        pieceRenderer.sharedMaterials = materials;
        pieceRenderer.shadowCastingMode = sourceRenderer.shadowCastingMode;
        pieceRenderer.receiveShadows = sourceRenderer.receiveShadows;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{source.name}_Burn.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    // 가장 가까운 LOD 단계의 메시. LODGroup이 없으면 첫 메시
    private static MeshFilter FindLod0Filter(GameObject source)
    {
        LODGroup group = source.GetComponent<LODGroup>();

        if (group != null && group.lodCount > 0)
        {
            foreach (Renderer renderer in group.GetLODs()[0].renderers)
            {
                if (renderer == null || !(renderer is MeshRenderer)) continue;

                MeshFilter lodFilter = renderer.GetComponent<MeshFilter>();
                if (lodFilter != null && lodFilter.sharedMesh != null) return lodFilter;
            }
        }

        foreach (MeshFilter filter in source.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh != null && filter.GetComponent<MeshRenderer>() != null) return filter;
        }

        return null;
    }

    // 원본 머티리얼마다 Grass Burn 머티리얼을 하나씩 만든다. 텍스처·타일링·알파 컷만 옮긴다
    private static Material GetBurnMaterial(Material source, Dictionary<Material, Material> burnMaterials)
    {
        if (source == null) return null;
        if (burnMaterials.TryGetValue(source, out Material cached)) return cached;

        Material material = CreateOrResetMaterial($"{MaterialFolder}/{source.name}_Burn.mat", BurnShaderName);
        string textureProperty = source.HasProperty(MainTexProperty) ? MainTexProperty : BaseMapProperty;

        if (source.HasProperty(textureProperty))
        {
            material.SetTexture(MainTexProperty, source.GetTexture(textureProperty));
            material.SetTextureScale(MainTexProperty, source.GetTextureScale(textureProperty));
            material.SetTextureOffset(MainTexProperty, source.GetTextureOffset(textureProperty));
        }

        if (source.HasProperty(CutoffProperty)) material.SetFloat(CutoffProperty, source.GetFloat(CutoffProperty));

        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        burnMaterials.Add(source, material);
        return material;
    }

    // 이전에 바꾼 값이 남지 않도록 새 머티리얼 값으로 되돌린 뒤 이름만 복원한다
    private static Material CreateOrResetMaterial(string path, string shaderName)
    {
        var shader = Shader.Find(shaderName);

        if (shader == null)
        {
            Debug.LogError($"[GrassBurnSetup] - 셰이더 {shaderName}를 찾지 못했습니다. 10.Shaders/Environment를 확인하세요.");
            shader = Shader.Find("Hidden/InternalErrorShader");
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        string materialName = material.name;
        var fresh = new Material(shader);
        EditorUtility.CopySerialized(fresh, material);
        material.name = materialName;
        Object.DestroyImmediate(fresh);
        return material;
    }

    private static TerrainGrassCutter PlaceCutter(Terrain terrain, List<TerrainGrassCutter.BurnPair> pairs)
    {
        TerrainGrassCutter cutter = Object.FindAnyObjectByType<TerrainGrassCutter>(FindObjectsInactive.Include);

        if (cutter == null)
        {
            var go = new GameObject(CutterName);
            if (go.scene != terrain.gameObject.scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, terrain.gameObject.scene);

            Undo.RegisterCreatedObjectUndo(go, "풀 베기 설정");
            cutter = go.AddComponent<TerrainGrassCutter>();
        }

        var serialized = new SerializedObject(cutter);
        serialized.FindProperty("_terrain").objectReferenceValue = terrain;

        SerializedProperty burnPairs = serialized.FindProperty("_burnPairs");
        burnPairs.arraySize = pairs.Count;

        for (int i = 0; i < pairs.Count; i++)
        {
            SerializedProperty element = burnPairs.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("_source").objectReferenceValue = pairs[i].Source;
            element.FindPropertyRelative("_burn").objectReferenceValue = pairs[i].Burn;
        }

        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(cutter.gameObject.scene);
        return cutter;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
