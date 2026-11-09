using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 큰 환경 씬에서 실제로 쓰는 구역만 남기고 나머지를 잘라내는 에디터 도구.
// 사용 순서
// 1) 원본 씬을 연 뒤 File > Save As 로 복사본을 만든다 (원본은 그대로 둔다)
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

    private BoxCollider _region;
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
        public int StartX;
        public int StartZ;
        public int Cells;
        public float CellX;
        public float CellZ;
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
    }

    private static BoxCollider FindRegionInScene()
    {
        GameObject found = GameObject.Find(RegionObjectName);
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

        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(100f, 50f, 100f);

        Undo.RegisterCreatedObjectUndo(go, "Create Map Crop Region");
        Selection.activeGameObject = go;
        _region = box;
    }

    // 회전은 무시하고 X·Z 범위만 쓴다. 꺼진 콜라이더도 쓸 수 있게 bounds 대신 직접 계산한다.
    private Bounds GetKeepBounds()
    {
        Transform t = _region.transform;
        Vector3 center = t.TransformPoint(_region.center);
        Vector3 scale = t.lossyScale;
        Vector3 size = new Vector3(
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
                    $" (높이맵 {data.heightmapResolution} → {crop.Cells + 1})";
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

    // 높이맵 칸 크기는 그대로 두고, 영역을 덮는 가장 작은 2의 거듭제곱 칸 수로 잘라낸다.
    private static bool TryComputeCrop(Terrain terrain, Bounds keep, out TerrainCrop crop)
    {
        crop = default;
        TerrainData data = terrain.terrainData;
        Vector3 position = terrain.transform.position;
        Vector3 size = data.size;
        int cells = data.heightmapResolution - 1;
        float cellX = size.x / cells;
        float cellZ = size.z / cells;

        int startX = Mathf.Clamp(Mathf.FloorToInt((keep.min.x - position.x) / cellX), 0, cells);
        int endX = Mathf.Clamp(Mathf.CeilToInt((keep.max.x - position.x) / cellX), 0, cells);
        int startZ = Mathf.Clamp(Mathf.FloorToInt((keep.min.z - position.z) / cellZ), 0, cells);
        int endZ = Mathf.Clamp(Mathf.CeilToInt((keep.max.z - position.z) / cellZ), 0, cells);

        int needed = Mathf.Max(endX - startX, endZ - startZ, 1);
        int newCells = Mathf.Max(Mathf.NextPowerOfTwo(needed), MinHeightmapCells);
        if (newCells >= cells)
            return false;

        // 남는 칸은 양쪽에 나눠 영역이 가운데 오게 한다.
        startX -= (newCells - (endX - startX)) / 2;
        startZ -= (newCells - (endZ - startZ)) / 2;
        startX = Mathf.Clamp(startX, 0, cells - newCells);
        startZ = Mathf.Clamp(startZ, 0, cells - newCells);

        crop.StartX = startX;
        crop.StartZ = startZ;
        crop.Cells = newCells;
        crop.CellX = cellX;
        crop.CellZ = cellZ;
        crop.NewPosition = new Vector3(position.x + startX * cellX, position.y, position.z + startZ * cellZ);
        crop.NewSize = new Vector3(newCells * cellX, size.y, newCells * cellZ);
        return true;
    }

    private static string CropTerrain(Terrain terrain, Bounds keep, string folder)
    {
        if (!TryComputeCrop(terrain, keep, out TerrainCrop crop))
            return null;

        TerrainData src = terrain.terrainData;
        Vector3 oldPosition = terrain.transform.position;
        int srcCells = src.heightmapResolution - 1;

        var dst = new TerrainData();

        // 높이
        dst.heightmapResolution = crop.Cells + 1;
        dst.size = crop.NewSize;
        dst.SetHeights(0, 0, src.GetHeights(crop.StartX, crop.StartZ, crop.Cells + 1, crop.Cells + 1));

        // 구멍
        dst.SetHoles(0, 0, src.GetHoles(crop.StartX, crop.StartZ, crop.Cells, crop.Cells));

        // 바닥 텍스처 (스플랫맵)
        dst.terrainLayers = src.terrainLayers;
        dst.baseMapResolution = src.baseMapResolution;
        if (src.alphamapLayers > 0)
        {
            float ratio = (float)src.alphamapResolution / srcCells;
            int count = Mathf.Clamp(Mathf.RoundToInt(crop.Cells * ratio), MinAlphamapResolution, src.alphamapResolution);
            int startX = Mathf.Clamp(Mathf.RoundToInt(crop.StartX * ratio), 0, src.alphamapResolution - count);
            int startZ = Mathf.Clamp(Mathf.RoundToInt(crop.StartZ * ratio), 0, src.alphamapResolution - count);

            dst.alphamapResolution = count;
            dst.SetAlphamaps(0, 0, src.GetAlphamaps(startX, startZ, count, count));
        }

        // 풀·디테일
        if (src.detailPrototypes.Length > 0 && src.detailResolution > 0)
        {
            int perPatch = src.detailResolutionPerPatch;
            float ratio = (float)src.detailResolution / srcCells;
            int count = Mathf.Clamp(Mathf.RoundToInt(crop.Cells * ratio), perPatch, src.detailResolution);
            int startX = Mathf.Clamp(Mathf.RoundToInt(crop.StartX * ratio), 0, src.detailResolution - count);
            int startZ = Mathf.Clamp(Mathf.RoundToInt(crop.StartZ * ratio), 0, src.detailResolution - count);

            dst.SetDetailResolution(count, perPatch);
            dst.SetDetailScatterMode(src.detailScatterMode);
            dst.detailPrototypes = src.detailPrototypes;
            dst.wavingGrassStrength = src.wavingGrassStrength;
            dst.wavingGrassAmount = src.wavingGrassAmount;
            dst.wavingGrassSpeed = src.wavingGrassSpeed;
            dst.wavingGrassTint = src.wavingGrassTint;

            for (int layer = 0; layer < src.detailPrototypes.Length; layer++)
                dst.SetDetailLayer(0, 0, layer, src.GetDetailLayer(startX, startZ, count, count, layer));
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

        string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{terrain.name}_Cropped.asset");
        AssetDatabase.CreateAsset(dst, path);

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
}
