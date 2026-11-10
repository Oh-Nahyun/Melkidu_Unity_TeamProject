using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 큰 환경 씬에서 실제로 쓰는 구역만 남기고 나머지를 잘라내는 에디터 도구.
// 사용 순서
// 1) 원본 씬을 연 뒤 File > Save As 로 AssetStore 밖에 복사본을 만든다 (원본·외부 에셋은 그대로 둔다)
//    잘라 낸 새 지형 데이터는 복사본 씬과 같은 폴더에 저장된다
// 2) Tools > Map Crop 창에서 "자르기 영역 만들기"
// 3) 씬 뷰에서 MapCropRegion 박스의 위치·크기를 남길 마을 구역에 맞춘다 (위에서 내려다보면 편하다)
// 4) "미리 보기"로 지울 개수와 새 지형 크기를 확인한 뒤 "자르기"
// 5) 결과를 확인하고 씬을 저장한다. 마음에 안 들면 Ctrl+Z 로 되돌린다
// 높이(Y)는 보지 않고 위에서 본 X·Z 범위로만 판단한다.
public class MapCropWindow : EditorWindow
{
    private const string RegionObjectName = "MapCropRegion";
    private const int MinHeightmapCells = 32;
    private const int MinAlphamapResolution = 16;

    // 이보다 작게 잘리거나 이만큼도 안 줄어드는 지형은 건드리지 않는다 (m)
    private const float MinTerrainSize = 1f;

    // 외부 에셋 폴더. 이 안의 씬은 직접 자르지 않는다
    private const string ProtectedFolder = "Assets/AssetStore/";

    // L_MedievalEnv 마을 구역: X -550 ~ 150, Z -1375 ~ -575
    private static readonly Vector3 VillageCenter = new Vector3(-200f, 0f, -975f);
    private static readonly Vector3 VillageSize = new Vector3(700f, 200f, 800f);

    // 지형 칠 복구 기본값: 원본 L_MedievalEnv의 지형 데이터와 위치
    private const string OriginalTerrainPath = "Assets/AssetStore/Environment/MedievalEnvironment/Terrain/Terrain.asset";
    private const float RangeTolerance = 0.001f;
    private static readonly Vector3 OriginalTerrainPosition = new Vector3(-2016f, -20.2f, -2016f);

    private BoxCollider _region;
    private TerrainData _sourceTerrainData;
    private Vector3 _sourceTerrainPosition = OriginalTerrainPosition;
    private Terrain _targetTerrain;
    private float _margin = 2f;
    private bool _removeLocalLights = true;
    private string _previewMessage = "";

    private class CropPlan
    {
        public readonly List<GameObject> ObjectsToDelete = new List<GameObject>();
        public readonly List<Terrain> TerrainsToCrop = new List<Terrain>();
    }

    private struct TerrainCrop
    {
        public int HeightmapResolution;
        public int AlphamapResolution;
        public Vector3 NewPosition;
        public Vector3 NewSize;
    }

    [MenuItem("Tools/Map Crop")]
    private static void Open()
    {
        GetWindow<MapCropWindow>("Map Crop");
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "원본 씬을 다른 이름으로 저장한 복사본에서 실행하세요.\n" +
            "박스 밖에 완전히 벗어난 오브젝트는 지우고, 지형은 박스에 맞춰 잘라 새 TerrainData로 저장합니다.",
            MessageType.Info);

        if (_region == null)
            _region = FindRegionInScene();

        _region = (BoxCollider)EditorGUILayout.ObjectField("자르기 영역", _region, typeof(BoxCollider), true);

        if (GUILayout.Button("자르기 영역 만들기"))
            CreateRegion();

        using (new EditorGUI.DisabledScope(_region == null))
        {
            if (GUILayout.Button("L_MedievalEnv 마을 구역으로 맞추기"))
                FitRegionToVillage();
        }

        _margin = EditorGUILayout.FloatField("여유 거리 (m)", _margin);
        _removeLocalLights = EditorGUILayout.Toggle("영역 밖 포인트·스포트 조명도 지우기", _removeLocalLights);

        using (new EditorGUI.DisabledScope(_region == null))
        {
            if (GUILayout.Button("미리 보기"))
                _previewMessage = Describe(BuildPlan(GetKeepBounds()), GetKeepBounds());

            if (GUILayout.Button("자르기"))
                Crop();
        }

        if (!string.IsNullOrEmpty(_previewMessage))
            EditorGUILayout.HelpBox(_previewMessage, MessageType.None);

        DrawPaintRepairGUI();
    }

    // 이미 잘라 낸 지형에 원본 지형의 바닥 칠(물·풀·흙 텍스처)을 다시 복사하는 영역
    private void DrawPaintRepairGUI()
    {
        EditorGUILayout.Space(12f);
        EditorGUILayout.LabelField("지형 칠 복구", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "잘라 낸 지형의 바닥 텍스처(물·풀·흙)가 한 가지로 칠해져 있으면 원본 지형에서 다시 복사합니다.\n" +
            "원본 지형 데이터와, 원본 씬에서 그 지형이 있던 위치가 필요합니다.",
            MessageType.None);

        if (_sourceTerrainData == null)
            _sourceTerrainData = AssetDatabase.LoadAssetAtPath<TerrainData>(OriginalTerrainPath);

        if (_targetTerrain == null)
            _targetTerrain = FindFirstObjectByType<Terrain>();

        _sourceTerrainData = (TerrainData)EditorGUILayout.ObjectField("원본 지형 데이터", _sourceTerrainData, typeof(TerrainData), false);
        _sourceTerrainPosition = EditorGUILayout.Vector3Field("원본 지형 위치", _sourceTerrainPosition);
        _targetTerrain = (Terrain)EditorGUILayout.ObjectField("잘라 낸 지형", _targetTerrain, typeof(Terrain), true);

        using (new EditorGUI.DisabledScope(_sourceTerrainData == null || _targetTerrain == null))
        {
            if (GUILayout.Button("지형 칠 복구"))
                _previewMessage = RepairPaint(_sourceTerrainData, _sourceTerrainPosition, _targetTerrain);
        }
    }

    private static string RepairPaint(TerrainData src, Vector3 srcPosition, Terrain target)
    {
        TerrainData dst = target.terrainData;
        if (dst == src)
            return "잘라 낸 지형이 원본 지형 데이터를 그대로 쓰고 있습니다. 복구할 필요가 없습니다.";

        Vector3 dstPosition = target.transform.position;
        float startU = (dstPosition.x - srcPosition.x) / src.size.x;
        float startV = (dstPosition.z - srcPosition.z) / src.size.z;
        float spanU = dst.size.x / src.size.x;
        float spanV = dst.size.z / src.size.z;
        if (startU < 0f || startV < 0f || startU + spanU > 1f + RangeTolerance || startV + spanV > 1f + RangeTolerance)
            return "잘라 낸 지형이 원본 지형 범위를 벗어납니다. 원본 지형 위치를 확인하세요.";

        dst.terrainLayers = src.terrainLayers;
        dst.SetAlphamaps(0, 0, ResampleAlphamaps(src, startU, startV, spanU, spanV, dst.alphamapResolution));
        MarkTerrainDataDirty(dst);
        AssetDatabase.SaveAssets();
        target.Flush();

        return $"지형 칠 복구 완료: 원본 칠에서 {dst.size.x:0}x{dst.size.z:0}m 구역을 {dst.alphamapResolution}x{dst.alphamapResolution} 칸으로 복사했습니다. 씬을 저장하세요.";
    }

    // 지형 데이터와 칠 텍스처(하위 에셋)를 함께 저장 대상으로 표시한다
    private static void MarkTerrainDataDirty(TerrainData data)
    {
        foreach (Texture2D texture in data.alphamapTextures)
            EditorUtility.SetDirty(texture);

        EditorUtility.SetDirty(data);
    }

    private static BoxCollider FindRegionInScene()
    {
        var found = GameObject.Find(RegionObjectName);
        return found != null ? found.GetComponent<BoxCollider>() : null;
    }

    private void CreateRegion()
    {
        BoxCollider existing = FindRegionInScene();
        if (existing != null)
        {
            _region = existing;
            Selection.activeGameObject = existing.gameObject;
            return;
        }

        var go = new GameObject(RegionObjectName);
        go.tag = "EditorOnly";

        SceneView view = SceneView.lastActiveSceneView;
        go.transform.position = view != null ? view.pivot : Vector3.zero;

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(100f, 50f, 100f);

        Undo.RegisterCreatedObjectUndo(go, "Create Map Crop Region");
        Selection.activeGameObject = go;
        _region = box;
    }

    // 씬 파일의 건물·소품 배치를 분석해 잡은 마을 구역 (월드 좌표, 주변 절벽 일부 포함)
    private void FitRegionToVillage()
    {
        Undo.RecordObject(_region.transform, "Fit Map Crop Region");
        Undo.RecordObject(_region, "Fit Map Crop Region");
        _region.transform.SetPositionAndRotation(VillageCenter, Quaternion.identity);
        _region.transform.localScale = Vector3.one;
        _region.center = Vector3.zero;
        _region.size = VillageSize;
        Selection.activeGameObject = _region.gameObject;
    }

    // 회전은 무시하고 X·Z 범위만 쓴다. 꺼진 콜라이더도 쓸 수 있게 bounds 대신 직접 계산한다.
    private Bounds GetKeepBounds()
    {
        Transform t = _region.transform;
        Vector3 center = t.TransformPoint(_region.center);
        Vector3 scale = t.lossyScale;
        var size = new Vector3(
            Mathf.Abs(_region.size.x * scale.x),
            Mathf.Abs(_region.size.y * scale.y),
            Mathf.Abs(_region.size.z * scale.z));

        var bounds = new Bounds(center, size);
        bounds.Expand(new Vector3(_margin * 2f, 0f, _margin * 2f));
        return bounds;
    }

    private CropPlan BuildPlan(Bounds keep)
    {
        var plan = new CropPlan();
        Scene scene = _region.gameObject.scene;

        foreach (GameObject root in scene.GetRootGameObjects())
            CollectOutside(root.transform, keep, plan);

        return plan;
    }

    private void CollectOutside(Transform node, Bounds keep, CropPlan plan)
    {
        GameObject go = node.gameObject;
        if (go == _region.gameObject)
            return;

        Terrain terrain = go.GetComponent<Terrain>();
        if (terrain != null && terrain.terrainData != null)
        {
            Bounds terrainBounds = GetTerrainBounds(terrain);
            if (!IntersectsXZ(terrainBounds, keep))
                plan.ObjectsToDelete.Add(go);
            else if (!ContainsXZ(keep, terrainBounds))
                plan.TerrainsToCrop.Add(terrain);
            return;
        }

        // 지형이 들어 있는 묶음은 통째로 지우지 않고 안으로 들어가서 따로 판단한다.
        bool hasTerrainInside = node.GetComponentInChildren<Terrain>(true) != null;

        if (!TryGetSubtreeBounds(node, out Bounds bounds))
        {
            if (hasTerrainInside)
                RecurseChildren(node, keep, plan);
            return; // 보이는 것이 없는 오브젝트(매니저, 카메라, 방향광, 전역 볼륨)는 남긴다
        }

        if (!hasTerrainInside)
        {
            if (!IntersectsXZ(bounds, keep))
            {
                plan.ObjectsToDelete.Add(go);
                return;
            }

            if (ContainsXZ(keep, bounds))
                return;

            // 프리팹 인스턴스 안쪽은 지울 수 없으므로 걸쳐 있으면 통째로 남긴다.
            if (PrefabUtility.IsPartOfPrefabInstance(go))
                return;
        }

        RecurseChildren(node, keep, plan);
    }

    private void RecurseChildren(Transform node, Bounds keep, CropPlan plan)
    {
        for (int i = 0; i < node.childCount; i++)
            CollectOutside(node.GetChild(i), keep, plan);
    }

    private bool TryGetSubtreeBounds(Transform node, out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        foreach (Renderer renderer in node.GetComponentsInChildren<Renderer>(true))
        {
            bool isLive = renderer.enabled && renderer.gameObject.activeInHierarchy;
            Encapsulate(ref bounds, ref found, isLive ? renderer.bounds : new Bounds(renderer.transform.position, Vector3.zero));
        }

        foreach (Collider collider in node.GetComponentsInChildren<Collider>(true))
        {
            if (collider == _region || collider is TerrainCollider)
                continue;

            bool isLive = collider.enabled && collider.gameObject.activeInHierarchy;
            Encapsulate(ref bounds, ref found, isLive ? collider.bounds : new Bounds(collider.transform.position, Vector3.zero));
        }

        if (_removeLocalLights)
        {
            foreach (Light light in node.GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional)
                    continue;

                Encapsulate(ref bounds, ref found, new Bounds(light.transform.position, Vector3.one * light.range * 2f));
            }
        }

        foreach (ReflectionProbe probe in node.GetComponentsInChildren<ReflectionProbe>(true))
            Encapsulate(ref bounds, ref found, probe.bounds);

        return found;
    }

    private static void Encapsulate(ref Bounds bounds, ref bool found, Bounds add)
    {
        if (!found)
        {
            bounds = add;
            found = true;
            return;
        }

        bounds.Encapsulate(add);
    }

    private static Bounds GetTerrainBounds(Terrain terrain)
    {
        Vector3 size = terrain.terrainData.size;
        Vector3 position = terrain.transform.position;
        return new Bounds(position + size * 0.5f, size);
    }

    private static bool IntersectsXZ(Bounds a, Bounds b)
    {
        return a.min.x <= b.max.x && a.max.x >= b.min.x
            && a.min.z <= b.max.z && a.max.z >= b.min.z;
    }

    private static bool ContainsXZ(Bounds outer, Bounds inner)
    {
        return inner.min.x >= outer.min.x && inner.max.x <= outer.max.x
            && inner.min.z >= outer.min.z && inner.max.z <= outer.max.z;
    }

    private static string Describe(CropPlan plan, Bounds keep)
    {
        int objectCount = 0;
        foreach (GameObject go in plan.ObjectsToDelete)
            objectCount += go.GetComponentsInChildren<Transform>(true).Length;

        string message =
            $"남길 영역: X {keep.min.x:0} ~ {keep.max.x:0}, Z {keep.min.z:0} ~ {keep.max.z:0}\n" +
            $"지울 묶음 {plan.ObjectsToDelete.Count}개 (하위 포함 오브젝트 {objectCount}개)\n" +
            $"자를 지형 {plan.TerrainsToCrop.Count}개";

        foreach (Terrain terrain in plan.TerrainsToCrop)
        {
            TerrainData data = terrain.terrainData;
            if (TryComputeCrop(terrain, keep, out TerrainCrop crop))
            {
                message += $"\n - {terrain.name}: {data.size.x:0}x{data.size.z:0}m → {crop.NewSize.x:0}x{crop.NewSize.z:0}m" +
                    $" (높이맵 {data.heightmapResolution} → {crop.HeightmapResolution}, 칠 {data.alphamapResolution} → {crop.AlphamapResolution})";
            }
            else
            {
                message += $"\n - {terrain.name}: 이미 충분히 작아 그대로 둠";
            }
        }

        return message;
    }

    private void Crop()
    {
        Scene scene = _region.gameObject.scene;
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Map Crop", "씬을 먼저 저장하세요. 새 지형 데이터를 씬 옆 폴더에 저장합니다.", "확인");
            return;
        }

        if (scene.path.StartsWith(ProtectedFolder))
        {
            EditorUtility.DisplayDialog("Map Crop", "AssetStore 안의 원본 씬입니다. File > Save As 로 AssetStore 밖에 복사본을 만든 뒤 실행하세요.", "확인");
            return;
        }

        Bounds keep = GetKeepBounds();
        CropPlan plan = BuildPlan(keep);
        string summary = Describe(plan, keep);

        bool confirmed = EditorUtility.DisplayDialog(
            "Map Crop",
            summary + "\n\n지금 열린 씬을 수정합니다. 원본이 아닌 복사본인지 확인하세요.",
            "자르기",
            "취소");
        if (!confirmed)
            return;

        string folder = Path.GetDirectoryName(scene.path).Replace('\\', '/');
        var createdAssets = new List<string>();

        Undo.SetCurrentGroupName("Map Crop");
        int undoGroup = Undo.GetCurrentGroup();

        try
        {
            for (int i = 0; i < plan.TerrainsToCrop.Count; i++)
            {
                Terrain terrain = plan.TerrainsToCrop[i];
                EditorUtility.DisplayProgressBar("Map Crop", $"지형 자르는 중: {terrain.name}", (float)i / plan.TerrainsToCrop.Count);

                string path = CropTerrain(terrain, keep, folder);
                if (path != null)
                    createdAssets.Add(path);
            }

            for (int i = 0; i < plan.ObjectsToDelete.Count; i++)
            {
                if (i % 100 == 0)
                    EditorUtility.DisplayProgressBar("Map Crop", "영역 밖 오브젝트 지우는 중", (float)i / plan.ObjectsToDelete.Count);

                GameObject go = plan.ObjectsToDelete[i];
                if (go != null)
                    Undo.DestroyObjectImmediate(go);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);

        string created = createdAssets.Count > 0 ? "\n새 지형 데이터:\n" + string.Join("\n", createdAssets) : "";
        _previewMessage = "자르기 완료. 씬을 확인하고 저장하세요 (되돌리기: Ctrl+Z)." + created;
        Debug.Log("[MapCrop] " + summary + created);
    }

    // 상자와 원본 지형이 겹치는 범위를 그대로 새 지형 크기로 쓴다.
    // 높이맵·칠 해상도는 2의 거듭제곱이어야 하므로, 원본 칸 간격보다 촘촘해지도록 해상도를 고르고 다시 샘플링한다.
    private static bool TryComputeCrop(Terrain terrain, Bounds keep, out TerrainCrop crop)
    {
        crop = default;
        TerrainData data = terrain.terrainData;
        Vector3 position = terrain.transform.position;
        Vector3 size = data.size;

        float minX = Mathf.Max(keep.min.x, position.x);
        float maxX = Mathf.Min(keep.max.x, position.x + size.x);
        float minZ = Mathf.Max(keep.min.z, position.z);
        float maxZ = Mathf.Min(keep.max.z, position.z + size.z);
        if (maxX - minX < MinTerrainSize || maxZ - minZ < MinTerrainSize)
            return false;

        if (maxX - minX >= size.x - MinTerrainSize && maxZ - minZ >= size.z - MinTerrainSize)
            return false;

        float longest = Mathf.Max(maxX - minX, maxZ - minZ);

        float heightCell = size.x / (data.heightmapResolution - 1);
        int heightCells = Mathf.NextPowerOfTwo(Mathf.CeilToInt(longest / heightCell));
        heightCells = Mathf.Clamp(heightCells, MinHeightmapCells, data.heightmapResolution - 1);

        float alphaCell = size.x / data.alphamapResolution;
        int alphaResolution = Mathf.NextPowerOfTwo(Mathf.CeilToInt(longest / alphaCell));
        alphaResolution = Mathf.Clamp(alphaResolution, MinAlphamapResolution, data.alphamapResolution);

        crop.HeightmapResolution = heightCells + 1;
        crop.AlphamapResolution = alphaResolution;
        crop.NewPosition = new Vector3(minX, position.y, minZ);
        crop.NewSize = new Vector3(maxX - minX, size.y, maxZ - minZ);
        return true;
    }

    private static string CropTerrain(Terrain terrain, Bounds keep, string folder)
    {
        if (!TryComputeCrop(terrain, keep, out TerrainCrop crop))
            return null;

        TerrainData src = terrain.terrainData;
        Vector3 oldPosition = terrain.transform.position;

        var dst = new TerrainData();

        // 해상도와 레이어를 먼저 정하고 에셋으로 만든 뒤 데이터를 채운다.
        // 에셋으로 만들기 전에 채운 칠(스플랫맵)은 저장되지 않는다.
        dst.heightmapResolution = crop.HeightmapResolution;
        dst.size = crop.NewSize;
        dst.terrainLayers = src.terrainLayers;
        dst.baseMapResolution = src.baseMapResolution;
        dst.alphamapResolution = crop.AlphamapResolution;

        string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{terrain.name}_Cropped.asset");
        AssetDatabase.CreateAsset(dst, path);

        // 새 지형의 한 칸이 원본 지형의 어느 위치(0~1)에 해당하는지
        float startU = (crop.NewPosition.x - oldPosition.x) / src.size.x;
        float startV = (crop.NewPosition.z - oldPosition.z) / src.size.z;
        float spanU = crop.NewSize.x / src.size.x;
        float spanV = crop.NewSize.z / src.size.z;

        // 높이: 원본 높이맵에서 양선형 보간
        int srcHeightResolution = src.heightmapResolution;
        float[,] srcHeights = src.GetHeights(0, 0, srcHeightResolution, srcHeightResolution);
        int heightResolution = crop.HeightmapResolution;
        float[,] heights = new float[heightResolution, heightResolution];
        for (int z = 0; z < heightResolution; z++)
        {
            float v = startV + spanV * z / (heightResolution - 1);
            for (int x = 0; x < heightResolution; x++)
            {
                float u = startU + spanU * x / (heightResolution - 1);
                heights[z, x] = SampleBilinear(srcHeights, srcHeightResolution, u, v);
            }
        }
        dst.SetHeights(0, 0, heights);

        // 바닥 칠
        if (src.alphamapLayers > 0)
            dst.SetAlphamaps(0, 0, ResampleAlphamaps(src, startU, startV, spanU, spanV, crop.AlphamapResolution));

        // 풀·디테일: 가장 가까운 칸 값을 쓴다
        if (src.detailPrototypes.Length > 0 && src.detailResolution > 0)
        {
            int perPatch = src.detailResolutionPerPatch;
            int srcDetailResolution = src.detailResolution;
            float detailCell = src.size.x / srcDetailResolution;
            int detailResolution = Mathf.Max(perPatch, Mathf.CeilToInt(Mathf.Max(crop.NewSize.x, crop.NewSize.z) / detailCell));

            dst.SetDetailResolution(detailResolution, perPatch);
            dst.SetDetailScatterMode(src.detailScatterMode);
            dst.detailPrototypes = src.detailPrototypes;
            dst.wavingGrassStrength = src.wavingGrassStrength;
            dst.wavingGrassAmount = src.wavingGrassAmount;
            dst.wavingGrassSpeed = src.wavingGrassSpeed;
            dst.wavingGrassTint = src.wavingGrassTint;

            for (int layer = 0; layer < src.detailPrototypes.Length; layer++)
            {
                int[,] srcLayer = src.GetDetailLayer(0, 0, srcDetailResolution, srcDetailResolution, layer);
                int[,] layerMap = new int[detailResolution, detailResolution];
                for (int z = 0; z < detailResolution; z++)
                {
                    int sz = Mathf.Clamp(Mathf.FloorToInt((startV + spanV * (z + 0.5f) / detailResolution) * srcDetailResolution), 0, srcDetailResolution - 1);
                    for (int x = 0; x < detailResolution; x++)
                    {
                        int sx = Mathf.Clamp(Mathf.FloorToInt((startU + spanU * (x + 0.5f) / detailResolution) * srcDetailResolution), 0, srcDetailResolution - 1);
                        layerMap[z, x] = srcLayer[sz, sx];
                    }
                }
                dst.SetDetailLayer(0, 0, layer, layerMap);
            }
        }

        // 나무: 영역 안의 것만 새 좌표(0~1)로 옮긴다
        dst.treePrototypes = src.treePrototypes;
        var trees = new List<TreeInstance>();
        foreach (TreeInstance tree in src.treeInstances)
        {
            float worldX = oldPosition.x + tree.position.x * src.size.x;
            float worldZ = oldPosition.z + tree.position.z * src.size.z;
            float x = (worldX - crop.NewPosition.x) / crop.NewSize.x;
            float z = (worldZ - crop.NewPosition.z) / crop.NewSize.z;
            if (x < 0f || x > 1f || z < 0f || z > 1f)
                continue;

            TreeInstance moved = tree;
            moved.position = new Vector3(x, tree.position.y, z);
            trees.Add(moved);
        }
        dst.SetTreeInstances(trees.ToArray(), false);
        MarkTerrainDataDirty(dst);

        Undo.RecordObject(terrain, "Map Crop");
        Undo.RecordObject(terrain.transform, "Map Crop");
        terrain.terrainData = dst;
        terrain.transform.position = crop.NewPosition;

        TerrainCollider terrainCollider = terrain.GetComponent<TerrainCollider>();
        if (terrainCollider != null)
        {
            Undo.RecordObject(terrainCollider, "Map Crop");
            terrainCollider.terrainData = dst;
        }

        terrain.Flush();
        return path;
    }

    // 원본 칠에서 (startU, startV)부터 (spanU, spanV) 범위를 resolution 칸으로 다시 샘플링한다.
    // 칸 가운데 위치에서 레이어별로 양선형 보간한 뒤 레이어 합이 1이 되게 맞춘다.
    private static float[,,] ResampleAlphamaps(TerrainData src, float startU, float startV, float spanU, float spanV, int resolution)
    {
        int srcResolution = src.alphamapResolution;
        int layerCount = src.alphamapLayers;
        float[,,] srcMaps = src.GetAlphamaps(0, 0, srcResolution, srcResolution);
        float[,,] maps = new float[resolution, resolution, layerCount];

        for (int z = 0; z < resolution; z++)
        {
            float v = startV + spanV * (z + 0.5f) / resolution;
            for (int x = 0; x < resolution; x++)
            {
                float u = startU + spanU * (x + 0.5f) / resolution;
                float sum = 0f;
                for (int layer = 0; layer < layerCount; layer++)
                {
                    float weight = SampleAlphaBilinear(srcMaps, srcResolution, layer, u, v);
                    maps[z, x, layer] = weight;
                    sum += weight;
                }

                if (sum <= 0f)
                    continue;

                for (int layer = 0; layer < layerCount; layer++)
                    maps[z, x, layer] /= sum;
            }
        }

        return maps;
    }

    // 높이맵처럼 칸 꼭짓점에 값이 있는 격자를 0~1 좌표로 보간한다
    private static float SampleBilinear(float[,] grid, int resolution, float u, float v)
    {
        float fx = Mathf.Clamp01(u) * (resolution - 1);
        float fz = Mathf.Clamp01(v) * (resolution - 1);
        int x0 = Mathf.Min(Mathf.FloorToInt(fx), resolution - 2);
        int z0 = Mathf.Min(Mathf.FloorToInt(fz), resolution - 2);
        float tx = fx - x0;
        float tz = fz - z0;

        float bottom = Mathf.Lerp(grid[z0, x0], grid[z0, x0 + 1], tx);
        float top = Mathf.Lerp(grid[z0 + 1, x0], grid[z0 + 1, x0 + 1], tx);
        return Mathf.Lerp(bottom, top, tz);
    }

    // 칠처럼 칸 가운데에 값이 있는 격자를 0~1 좌표로 보간한다
    private static float SampleAlphaBilinear(float[,,] maps, int resolution, int layer, float u, float v)
    {
        float fx = Mathf.Clamp(u * resolution - 0.5f, 0f, resolution - 1);
        float fz = Mathf.Clamp(v * resolution - 0.5f, 0f, resolution - 1);
        int x0 = Mathf.Min(Mathf.FloorToInt(fx), resolution - 2);
        int z0 = Mathf.Min(Mathf.FloorToInt(fz), resolution - 2);
        float tx = fx - x0;
        float tz = fz - z0;

        float bottom = Mathf.Lerp(maps[z0, x0, layer], maps[z0, x0 + 1, layer], tx);
        float top = Mathf.Lerp(maps[z0 + 1, x0, layer], maps[z0 + 1, x0 + 1, layer], tx);
        return Mathf.Lerp(bottom, top, tz);
    }
}
