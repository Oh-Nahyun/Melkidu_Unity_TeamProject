using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Tools → Map → 구역 NavMesh 굽기.
// 씬의 구역(StageZone)들만 감싸는 범위에서 NavMesh를 굽는다.
// 구역의 투명 벽은 플레이할 때만 생기므로, 굽는 동안만 벽·출입구 변을 따라 임시 상자를 세워 길을 막는다.
// 그래서 구역 안의 NavMesh는 벽 밖과 이어지지 않고, 적이 길찾기로 구역 밖으로 나가지 않는다.
// 부서지는 소품은 굽기에서 빼고 NavMeshObstacle(구멍 뚫기)로 막는다. 부서지면 장애물이 꺼져서 그 자리로 다닐 수 있다.
// 장애물 크기는 소품의 보이는 모습(메시)에 맞춘다. 적이 소품을 뚫고 지나가거나, 보이지 않는 벽에 막히지 않게 한다.
// 구멍 뚫기는 장애물 둘레에 에이전트 반경(0.8m)만큼 더 뚫으므로, 그만큼 장애물을 줄여 구멍이 소품 둘레 CarveMargin까지만 뚫리게 한다.
// 구멍이 크면 플레이어가 소품에 붙어 섰을 때 작은 몹의 공격이 닿지 않는다 (작은 몹 공격 거리 약 1m).
// 적이 부딪히면 부서지는 작은 소품(접시·항아리)은 굽기에서만 빼고 장애물을 두지 않는다. 적이 그냥 지나가며 부순다.
public static class ZoneNavMeshBaker
{
    private const string MenuPath = "Tools/Map/구역 NavMesh 굽기";
    private const string SurfaceObjectName = "Zone NavMesh";
    private const string NotWalkableAreaName = "Not Walkable";

    // 구역들을 감싸는 굽기 범위의 여유 (m)
    private const float VolumeMargin = 3f;

    // 구역 꼭짓점 높이 기준으로 위아래로 넓히는 굽기 범위 (m)
    private const float VolumeHeightMargin = 20f;

    // 임시 벽 크기 (m). 지면 아래로 묻어 경사에서도 틈이 없게 한다
    private const float TempWallHeight = 6f;
    private const float TempWallDepth = 3f;
    private const float TempWallThickness = 0.5f;

    // 부서지는 소품 둘레에 남기는 구멍 폭 (m). 적이 소품에 이만큼 가까이 붙을 수 있다
    private const float CarveMargin = 0.3f;

    // 줄인 장애물의 최소 크기 (m). 말뚝처럼 작은 소품도 구멍은 남긴다
    private const float MinObstacleSize = 0.1f;

    // 굽기에서 뺄 레이어. 움직이는 캐릭터·판정·시체·결계·감지 영역은 지형이 아니다
    private static readonly int[] ExcludedLayers =
    {
        Layers.Player,
        Layers.Enemy,
        Layers.PlayerAttack,
        Layers.EnemyAttack,
        Layers.Corpse,
        Layers.Barrier,
        Layers.Trigger,
    };

    [MenuItem(MenuPath)]
    private static void Bake()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("구역 NavMesh 굽기", "씬을 먼저 저장해 주세요.", "확인");
            return;
        }

        StageZone[] zones = Object.FindObjectsByType<StageZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (zones.Length == 0)
        {
            EditorUtility.DisplayDialog("구역 NavMesh 굽기", "씬에 구역(StageZone)이 없습니다.", "확인");
            return;
        }

        Bounds volume = CalculateZoneBounds(zones);
        NavMeshSurface surface = FindOrCreateSurface();
        ConfigureSurface(surface, volume);

        float agentRadius = NavMesh.GetSettingsByID(surface.agentTypeID).agentRadius;
        int breakableCount = PrepareBreakableProps(agentRadius);

        var tempWalls = new List<GameObject>();
        try
        {
            CreateTempWalls(zones, tempWalls);
            surface.BuildNavMesh();
        }
        finally
        {
            foreach (GameObject wall in tempWalls)
                Object.DestroyImmediate(wall);
        }

        if (surface.navMeshData == null)
        {
            EditorUtility.DisplayDialog("구역 NavMesh 굽기", "굽기에 실패했습니다. Console을 확인해 주세요.", "확인");
            return;
        }

        string assetPath = SaveNavMeshAsset(scene, surface);
        EditorUtility.SetDirty(surface);
        EditorSceneManager.MarkSceneDirty(scene);

        NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
        EditorUtility.DisplayDialog(
            "구역 NavMesh 굽기",
            $"구역 {zones.Length}개, 임시 벽 {tempWalls.Count}개로 구웠습니다.\n" +
            $"부서지는 소품 {breakableCount}개는 굽기에서 빼고 장애물(구멍 뚫기, 둘레 {CarveMargin}m)로 설정했습니다.\n" +
            $"삼각형 {triangulation.indices.Length / 3}개\n" +
            $"저장 위치: {assetPath}\n\n" +
            "씬을 저장해야 결과가 남습니다.",
            "확인");
    }

    // 부서지는 소품마다 굽기 제외 + 구멍 뚫는 장애물을 붙인다. 이미 붙어 있으면 크기만 다시 맞춘다
    private static int PrepareBreakableProps(float agentRadius)
    {
        // 구멍 뚫기가 에이전트 반경만큼 더 뚫으므로, 둘레마다 (반경 - 남길 폭)만큼 장애물을 줄인다
        float shrinkPerSide = Mathf.Max(0f, agentRadius - CarveMargin);

        BreakableProp[] props = Object.FindObjectsByType<BreakableProp>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int count = 0;

        foreach (BreakableProp prop in props)
        {
            if (!TryGetLocalPropBounds(prop.transform, out Bounds localBounds))
                continue;

            GameObject propObject = prop.gameObject;

            NavMeshModifier modifier = propObject.GetComponent<NavMeshModifier>();
            if (modifier == null)
                modifier = Undo.AddComponent<NavMeshModifier>(propObject);

            Undo.RecordObject(modifier, "부서지는 소품 굽기 제외");
            modifier.ignoreFromBuild = true;

            NavMeshObstacle obstacle = propObject.GetComponent<NavMeshObstacle>();
            if (prop.BreaksOnEnemyContact)
            {
                if (obstacle != null)
                    Undo.DestroyObjectImmediate(obstacle);

                continue;
            }

            if (obstacle == null)
                obstacle = Undo.AddComponent<NavMeshObstacle>(propObject);

            Undo.RecordObject(obstacle, "부서지는 소품 장애물");
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = localBounds.center;
            obstacle.size = ShrinkFootprint(localBounds.size, prop.transform.lossyScale, shrinkPerSide);
            obstacle.carving = true;

            // 서 있는 동안은 한 번만 구멍을 뚫는다. 매 프레임 다시 뚫지 않아 가볍다
            obstacle.carveOnlyStationary = true;
            obstacle.enabled = true;
            count++;
        }

        return count;
    }

    // 바닥 넓이(X·Z)만 둘레마다 shrinkPerSide(m, 월드)만큼 줄인다. 높이는 그대로 둔다
    private static Vector3 ShrinkFootprint(Vector3 localSize, Vector3 lossyScale, float shrinkPerSide)
    {
        float scaleX = Mathf.Max(Mathf.Abs(lossyScale.x), 0.0001f);
        float scaleZ = Mathf.Max(Mathf.Abs(lossyScale.z), 0.0001f);

        float worldX = Mathf.Max(MinObstacleSize, localSize.x * scaleX - shrinkPerSide * 2f);
        float worldZ = Mathf.Max(MinObstacleSize, localSize.z * scaleZ - shrinkPerSide * 2f);
        return new Vector3(worldX / scaleX, localSize.y, worldZ / scaleZ);
    }

    // 소품의 보이는 모습(가장 가까운 LOD의 메시)을 감싸는 상자 (소품 기준 로컬 좌표).
    // 충돌체는 보이는 모습보다 작은 경우(건초더미 윗부분·말뚝 등)가 있어 메시를 먼저 쓰고, 메시가 없을 때만 충돌체를 쓴다
    private static bool TryGetLocalPropBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        foreach (MeshFilter filter in GetVisibleMeshFilters(root))
        {
            if (filter.sharedMesh == null)
                continue;

            Bounds meshBounds = filter.sharedMesh.bounds;
            foreach (Vector3 corner in GetCorners(meshBounds.center, meshBounds.extents))
                Encapsulate(ref bounds, ref found, root.InverseTransformPoint(filter.transform.TransformPoint(corner)));
        }

        return found || TryGetLocalColliderBounds(root, out bounds);
    }

    // LOD가 있으면 가장 가까운 LOD의 메시만, 없으면 자식의 메시를 모두 쓴다
    private static IEnumerable<MeshFilter> GetVisibleMeshFilters(Transform root)
    {
        LODGroup lodGroup = root.GetComponent<LODGroup>();
        if (lodGroup != null && lodGroup.lodCount > 0)
        {
            foreach (Renderer renderer in lodGroup.GetLODs()[0].renderers)
            {
                if (renderer == null)
                    continue;

                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter != null)
                    yield return filter;
            }

            yield break;
        }

        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            yield return filter;
    }

    // 소품과 자식의 충돌체를 모두 감싸는 상자 (소품 기준 로컬 좌표)
    private static bool TryGetLocalColliderBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        foreach (Collider collider in root.GetComponentsInChildren<Collider>())
        {
            if (collider.isTrigger)
                continue;

            GetLocalShape(collider, out Vector3 center, out Vector3 extents, out Transform space);
            foreach (Vector3 corner in GetCorners(center, extents))
            {
                Vector3 world = space != null ? space.TransformPoint(corner) : corner;
                Encapsulate(ref bounds, ref found, root.InverseTransformPoint(world));
            }
        }

        return found;
    }

    // 충돌체 모양을 자기 기준 상자로 바꾼다. 월드 경계 상자를 쓰면 회전된 소품에서 실제보다 크게 잡히므로,
    // 모양을 아는 충돌체는 자기 좌표계에서 재고, 모르는 것만 월드 경계 상자를 쓴다(space = null)
    private static void GetLocalShape(Collider collider, out Vector3 center, out Vector3 extents, out Transform space)
    {
        space = collider.transform;

        switch (collider)
        {
            case BoxCollider box:
                center = box.center;
                extents = box.size * 0.5f;
                return;

            case SphereCollider sphere:
                center = sphere.center;
                extents = Vector3.one * sphere.radius;
                return;

            case CapsuleCollider capsule:
                center = capsule.center;
                extents = Vector3.one * capsule.radius;
                extents[capsule.direction] = Mathf.Max(capsule.radius, capsule.height * 0.5f);
                return;

            case MeshCollider meshCollider when meshCollider.sharedMesh != null:
                center = meshCollider.sharedMesh.bounds.center;
                extents = meshCollider.sharedMesh.bounds.extents;
                return;
        }

        Bounds worldBounds = collider.bounds;
        center = worldBounds.center;
        extents = worldBounds.extents;
        space = null;
    }

    private static IEnumerable<Vector3> GetCorners(Vector3 center, Vector3 extents)
    {
        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                    yield return center + Vector3.Scale(extents, new Vector3(x, y, z));
            }
        }
    }

    private static void Encapsulate(ref Bounds bounds, ref bool found, Vector3 point)
    {
        if (found)
        {
            bounds.Encapsulate(point);
            return;
        }

        bounds = new Bounds(point, Vector3.zero);
        found = true;
    }

    private static Bounds CalculateZoneBounds(StageZone[] zones)
    {
        var bounds = new Bounds(zones[0].GetWorldPoint(0), Vector3.zero);
        foreach (StageZone zone in zones)
        {
            for (int i = 0; i < zone.PointCount; i++)
                bounds.Encapsulate(zone.GetWorldPoint(i));
        }

        bounds.Expand(new Vector3(VolumeMargin * 2f, VolumeHeightMargin * 2f, VolumeMargin * 2f));
        return bounds;
    }

    private static NavMeshSurface FindOrCreateSurface()
    {
        NavMeshSurface[] surfaces = Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (NavMeshSurface existing in surfaces)
        {
            if (existing.gameObject.name == SurfaceObjectName)
                return existing;
        }

        var surfaceObject = new GameObject(SurfaceObjectName);
        Undo.RegisterCreatedObjectUndo(surfaceObject, "구역 NavMesh 만들기");
        return surfaceObject.AddComponent<NavMeshSurface>();
    }

    private static void ConfigureSurface(NavMeshSurface surface, Bounds volume)
    {
        // 굽기 범위는 이 오브젝트 기준 로컬 좌표라서 원점에 둔다
        Transform surfaceTransform = surface.transform;
        surfaceTransform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        surfaceTransform.localScale = Vector3.one;

        surface.collectObjects = CollectObjects.Volume;
        surface.center = volume.center;
        surface.size = volume.size;
        // 보이는 메시가 아니라 충돌체로 굽는다. 지형에 나무로 심어 둔 풀·풀숲은 충돌체가 없어서
        // 메시로 구우면 바닥 전체가 막히고, 충돌체로 구우면 실제로 부딪히는 나무·소품·건물만 막는다
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

        int layerMask = ~0;
        foreach (int layer in ExcludedLayers)
            layerMask &= ~(1 << layer);

        surface.layerMask = layerMask;
    }

    // 벽·출입구 변마다 굽기용 상자를 세운다. 뚫림 변은 그대로 둔다
    private static void CreateTempWalls(StageZone[] zones, List<GameObject> tempWalls)
    {
        int notWalkableArea = NavMesh.GetAreaFromName(NotWalkableAreaName);

        foreach (StageZone zone in zones)
        {
            for (int i = 0; i < zone.PointCount; i++)
            {
                if (zone.GetEdgeMode(i) == ZoneEdgeMode.Open)
                    continue;

                Vector3 start = zone.GetWorldPoint(i);
                Vector3 end = zone.GetWorldPoint((i + 1) % zone.PointCount);
                tempWalls.Add(CreateTempWall(start, end, notWalkableArea));
            }
        }
    }

    private static GameObject CreateTempWall(Vector3 start, Vector3 end, int notWalkableArea)
    {
        Vector3 flat = end - start;
        flat.y = 0f;
        float length = flat.magnitude;

        float bottom = Mathf.Min(start.y, end.y) - TempWallDepth;
        float top = Mathf.Max(start.y, end.y) + TempWallHeight;
        Vector3 center = (start + end) * 0.5f;
        center.y = (bottom + top) * 0.5f;

        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "NavMesh 임시 벽";
        wall.hideFlags = HideFlags.HideAndDontSave;
        wall.transform.SetPositionAndRotation(center, length > 0.001f ? Quaternion.LookRotation(flat) : Quaternion.identity);
        wall.transform.localScale = new Vector3(TempWallThickness, top - bottom, length + TempWallThickness);

        // 상자 윗면이 걸을 수 있는 땅으로 잡히지 않게 한다
        NavMeshModifier modifier = wall.AddComponent<NavMeshModifier>();
        modifier.overrideArea = true;
        modifier.area = notWalkableArea;
        return wall;
    }

    // NavMesh Surface 인스펙터의 Bake와 같은 곳(씬 이름 폴더)에 저장한다
    private static string SaveNavMeshAsset(Scene scene, NavMeshSurface surface)
    {
        string sceneDirectory = Path.GetDirectoryName(scene.path)?.Replace('\\', '/');
        string folder = $"{sceneDirectory}/{scene.name}";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(sceneDirectory, scene.name);

        string assetPath = $"{folder}/NavMesh-{SurfaceObjectName}.asset";
        if (AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath) != null)
            AssetDatabase.DeleteAsset(assetPath);

        AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
        AssetDatabase.SaveAssets();
        return assetPath;
    }
}
