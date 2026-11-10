using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 씬 오브젝트를 구역·건물 단위로 정리하는 창.
// Tools > Map > 씬 오브젝트 정리
// 1) 구역(StageZone) 안의 오브젝트는 그 구역 아래로 옮기고 부서짐 / 날아감 / 건물 / 고정 소품 / 절벽으로 나눈다
// 2) 구역 밖의 건물 부품은 서로 맞닿은 것끼리 묶어 "집1", "성벽·탑1" 같은 묶음으로 만든다. 가까운 소품은 그 묶음의 "주변 소품"으로 넣는다
// 3) 구역 밖의 나머지는 울타리 / 나무 / 소품 무리 / 절벽 무리로 묶는다
// 위치는 바꾸지 않고 부모만 바꾼다. 여러 번 실행해도 되고, Ctrl+Z로 되돌릴 수 있다
public class SceneOrganizer : EditorWindow
{
    private const string MeshesRootName = "Meshes";
    private const string CliffsRootName = "Cliffs";
    private const string ZoneRootName = "Zone";
    private const string RoadRootName = "Road";

    private const string BreakFolder = "부서짐";
    private const string ScatterFolder = "날아감";
    private const string BuildingFolder = "건물";
    private const string StaticPropFolder = "고정 소품";
    private const string CliffFolder = "절벽";
    private const string NearbyPropFolder = "주변 소품";
    private const string FenceGroupName = "울타리";
    private const string TreeGroupName = "나무";
    private const string PropGroupName = "소품 무리";
    private const string CliffGroupName = "절벽 무리";

    private const string HouseName = "집";
    private const string CastleName = "성";
    private const string ShackName = "오두막";
    private const string StoneWallName = "돌담";
    private const string DeckName = "데크";
    private const string WindmillName = "풍차";
    private const string WatermillName = "물레방아";
    private const string WatchTowerName = "망루";
    private const string WellName = "우물";

    // 건물 부품끼리 이 거리 안에 붙어 있으면 같은 건물로 본다 (m)
    private const float DefaultTouchMargin = 0.1f;

    // 구역 밖 소품이 건물 부품에서 이 거리 안이면 그 건물의 주변 소품으로 넣는다 (m)
    private const float DefaultPropAttachDistance = 2f;

    // 구역 밖 소품끼리 이 거리 안이면 같은 무리로 묶는다 (m)
    private const float DefaultPropLinkDistance = 2f;

    // 울타리끼리 이 거리 안이면 같은 울타리로 묶는다 (m)
    private const float DefaultFenceLinkDistance = 0.5f;

    // 이웃 찾기용 격자 한 칸 크기 (m)
    private const float GridCellSize = 8f;

    // 묶음 안 부품 중 이 비율 이상이 성벽·탑 부품이면 성으로 부른다
    private const float CastlePartRatio = 0.1f;

    // 부품이 이만큼 넘는 건물 묶음도 성으로 부른다
    private const int CastlePartCount = 500;

    // 부품이 이만큼 이상인 건물은 안을 벽·바닥·지붕 등으로 한 번 더 나눈다
    private const int PartFolderThreshold = 20;

    // 묶음 안 부품 중 이 비율 이상이면 그 종류로 부른다 (오두막·돌담·데크)
    private const float MajorityRatio = 0.5f;

    // 미리 보기에 보여 줄 큰 묶음 수
    private const int PreviewLargestCount = 10;

    // 진행 막대를 이 개수마다 갱신한다
    private const int ProgressStep = 200;

    private static readonly string[] BuildingTokens =
    {
        "Wall", "Floor", "Roof", "Chimney", "Butress", "Door", "Window", "Stair", "Column", "Beam",
        "Deck", "Porch", "Shack", "Shade", "Shelter", "Canopy", "Ladder", "Tower", "Windmill", "Watermill",
        "Cylinder", "Ornament", "Opening", "Slope", "GroundStep", "Well", "Stove", "Tatch"
    };

    private static readonly string[] FenceTokens = { "Railing", "Stakes" };
    private static readonly string[] TreeTokens = { "Tree" };
    private static readonly string[] CliffTokens = { "Cliff" };
    private static readonly string[] CastleTokens = { "Wall_Circle", "Cylinder", "Butress" };
    private static readonly string[] ShackTokens = { "Shack", "Shade", "Shelter" };
    private static readonly string[] StoneWallTokens = { "StoneWall", "Stonewall" };
    private static readonly string[] DeckTokens = { "Deck", "Porch" };

    // 건물 부품 종류 (위에 있는 것부터 본다)
    private static readonly (string folder, string[] tokens)[] PartFolders =
    {
        ("문·창문", new[] { "Door", "Window", "Gate", "BigOpening" }),
        ("지붕", new[] { "Roof", "Tatch", "Chimney" }),
        ("계단·사다리", new[] { "Stair", "Ladder", "Step" }),
        ("기둥·보", new[] { "Column", "Beam", "Pillar" }),
        ("바닥", new[] { "Floor", "Deck", "Porch" }),
        ("벽", new[] { "Wall", "Butress", "Cylinder", "Ornament", "Opening", "Slope" })
    };

    private const string OtherPartFolder = "기타";

    private enum Category
    {
        Building,
        Fence,
        Tree,
        Cliff,
        Prop
    }

    private enum Kind
    {
        None,
        Break,
        Scatter
    }

    private class Unit
    {
        public GameObject Go;
        public Bounds Bounds;
        public Category Category;
        public Kind Kind;
        public StageZone Zone;
    }

    // 한 묶음과 그 묶음을 넣을 위치·이름
    private class Group
    {
        public readonly List<Unit> Members = new List<Unit>();
        public readonly List<Unit> NearbyProps = new List<Unit>();
        public Transform Parent;
        public string BaseName;
        public Bounds Bounds;
    }

    // 정리 계획: 어떤 오브젝트를 어느 폴더(부모 + 경로)에 넣을지
    private class Plan
    {
        public readonly List<(Unit unit, Transform parent, string[] path)> Moves = new List<(Unit, Transform, string[])>();
        public readonly List<Group> Groups = new List<Group>();
        public string Summary = "";
    }

    private float _touchMargin = DefaultTouchMargin;
    private float _propAttachDistance = DefaultPropAttachDistance;
    private float _propLinkDistance = DefaultPropLinkDistance;
    private float _fenceLinkDistance = DefaultFenceLinkDistance;
    private string _message = "";
    private Vector2 _scroll;

    [MenuItem("Tools/Map/씬 오브젝트 정리")]
    private static void Open()
    {
        GetWindow<SceneOrganizer>("씬 오브젝트 정리");
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.HelpBox(
            "Meshes·Cliffs·Zone·Road 아래 오브젝트를 정리합니다. 위치는 바꾸지 않고 부모만 바꿉니다.\n" +
            "구역 안: 부서짐 / 날아감 / 건물 / 고정 소품 / 절벽\n" +
            "구역 밖: 건물 묶음(집·성벽·탑 등, 가까운 소품 포함) / 울타리 / 나무 / 소품 무리 / 절벽 무리",
            MessageType.Info);

        _touchMargin = EditorGUILayout.FloatField("건물 부품 붙음 거리 (m)", _touchMargin);
        _propAttachDistance = EditorGUILayout.FloatField("건물 주변 소품 거리 (m)", _propAttachDistance);
        _propLinkDistance = EditorGUILayout.FloatField("소품 무리 거리 (m)", _propLinkDistance);
        _fenceLinkDistance = EditorGUILayout.FloatField("울타리 이음 거리 (m)", _fenceLinkDistance);

        if (GUILayout.Button("미리 보기"))
            _message = BuildPlan().Summary;

        if (GUILayout.Button("정리 실행"))
            Execute();

        if (!string.IsNullOrEmpty(_message))
            EditorGUILayout.HelpBox(_message, MessageType.None);

        EditorGUILayout.EndScrollView();
    }

    // ── 계획 세우기 ──────────────────────────────────────────────

    private Plan BuildPlan()
    {
        var plan = new Plan();
        Transform meshesRoot = FindRoot(MeshesRootName);
        Transform cliffsRoot = FindRoot(CliffsRootName);
        if (meshesRoot == null || cliffsRoot == null)
        {
            plan.Summary = $"씬에 {MeshesRootName}·{CliffsRootName} 루트 오브젝트가 없습니다.";
            return plan;
        }

        List<StageZone> zones = GetZonesInPriorityOrder();
        List<Unit> units = CollectAllUnits();
        foreach (Unit unit in units)
            unit.Zone = FindZone(zones, unit.Bounds.center);

        var buildings = new List<Unit>();
        var outsideFences = new List<Unit>();
        var outsideTrees = new List<Unit>();
        var outsideProps = new List<Unit>();
        var outsideCliffs = new List<Unit>();

        foreach (Unit unit in units)
        {
            if (unit.Kind != Kind.None)
            {
                Transform parent = unit.Zone != null ? unit.Zone.transform : meshesRoot;
                plan.Moves.Add((unit, parent, new[] { unit.Kind == Kind.Break ? BreakFolder : ScatterFolder }));
                continue;
            }

            if (unit.Category == Category.Building)
            {
                buildings.Add(unit);
                continue;
            }

            if (unit.Zone != null)
            {
                string folder = unit.Category == Category.Cliff ? CliffFolder : StaticPropFolder;
                plan.Moves.Add((unit, unit.Zone.transform, new[] { folder }));
                continue;
            }

            switch (unit.Category)
            {
                case Category.Fence:
                    outsideFences.Add(unit);
                    break;
                case Category.Tree:
                    outsideTrees.Add(unit);
                    break;
                case Category.Cliff:
                    outsideCliffs.Add(unit);
                    break;
                default:
                    outsideProps.Add(unit);
                    break;
            }
        }

        // 건물: 맞닿은 부품끼리 묶고, 부품 대다수가 있는 구역으로 보낸다
        var outsideBuildingGroups = new List<Group>();
        foreach (List<Unit> cluster in Cluster(buildings, _touchMargin))
        {
            var group = new Group { BaseName = GetBuildingName(cluster) };
            group.Members.AddRange(cluster);
            StageZone zone = GetMajorityZone(cluster);
            group.Parent = zone != null ? zone.transform : meshesRoot;
            plan.Groups.Add(group);
            if (zone == null)
                outsideBuildingGroups.Add(group);
        }

        // 구역 밖 소품 중 건물 가까이 있는 것은 그 건물의 주변 소품으로 넣는다
        outsideProps = AttachNearbyProps(outsideBuildingGroups, outsideProps);

        AddGroups(plan, Cluster(outsideFences, _fenceLinkDistance), meshesRoot, FenceGroupName);
        AddGroups(plan, Cluster(outsideProps, _propLinkDistance), meshesRoot, PropGroupName);
        AddGroups(plan, Cluster(outsideCliffs, _touchMargin), cliffsRoot, CliffGroupName);
        foreach (Unit tree in outsideTrees)
            plan.Moves.Add((tree, meshesRoot, new[] { TreeGroupName }));

        NameGroups(plan);
        plan.Summary = Describe(plan, units.Count, zones);
        return plan;
    }

    private static Transform FindRoot(string rootName)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == rootName)
                return root.transform;
        }

        return null;
    }

    // 구역이 겹치면 전투 구역을 이동 길보다 먼저 본다
    private static List<StageZone> GetZonesInPriorityOrder()
    {
        var zones = new List<StageZone>(FindObjectsByType<StageZone>(FindObjectsSortMode.InstanceID));
        zones.Sort((a, b) => a.IsPath.CompareTo(b.IsPath));
        return zones;
    }

    private static StageZone FindZone(List<StageZone> zones, Vector3 position)
    {
        foreach (StageZone zone in zones)
        {
            if (zone.PointCount >= 3 && zone.Contains(position))
                return zone;
        }

        return null;
    }

    private static List<Unit> CollectAllUnits()
    {
        var units = new List<Unit>();
        string[] rootNames = { MeshesRootName, CliffsRootName, ZoneRootName, RoadRootName };
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (System.Array.IndexOf(rootNames, root.name) < 0)
                continue;

            bool fromCliffs = root.name == CliffsRootName;
            for (int i = 0; i < root.transform.childCount; i++)
                CollectUnits(root.transform.GetChild(i), fromCliffs, units);
        }

        return units;
    }

    // 프리팹 인스턴스는 가장 바깥 하나를, 프리팹이 아닌 것은 렌더러가 있는 오브젝트를 한 단위로 본다
    private static void CollectUnits(Transform node, bool fromCliffs, List<Unit> units)
    {
        GameObject go = node.gameObject;
        if (go.GetComponent<Terrain>() != null)
            return;

        bool isUnit = PrefabUtility.IsOutermostPrefabInstanceRoot(go)
            || (!PrefabUtility.IsPartOfPrefabInstance(go) && go.GetComponent<Renderer>() != null);

        if (isUnit)
        {
            if (TryGetWorldBounds(go, out Bounds bounds))
            {
                units.Add(new Unit
                {
                    Go = go,
                    Bounds = bounds,
                    Category = GetCategory(go.name, fromCliffs),
                    Kind = GetKind(go)
                });
            }

            return;
        }

        for (int i = 0; i < node.childCount; i++)
            CollectUnits(node.GetChild(i), fromCliffs, units);
    }

    private static bool TryGetWorldBounds(GameObject go, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found;
    }

    private static Category GetCategory(string objectName, bool fromCliffs)
    {
        if (fromCliffs || HasAnyToken(objectName, CliffTokens))
            return Category.Cliff;

        if (HasAnyToken(objectName, TreeTokens))
            return Category.Tree;

        if (HasAnyToken(objectName, FenceTokens))
            return Category.Fence;

        if (HasAnyToken(objectName, BuildingTokens))
            return Category.Building;

        return Category.Prop;
    }

    private static Kind GetKind(GameObject go)
    {
        if (go.GetComponent<BreakableProp>() != null)
            return Kind.Break;

        if (go.GetComponent<ScatterProp>() != null)
            return Kind.Scatter;

        return Kind.None;
    }

    private static StageZone GetMajorityZone(List<Unit> cluster)
    {
        var counts = new Dictionary<StageZone, int>();
        int outside = 0;
        foreach (Unit unit in cluster)
        {
            if (unit.Zone == null)
            {
                outside++;
                continue;
            }

            counts.TryGetValue(unit.Zone, out int count);
            counts[unit.Zone] = count + 1;
        }

        StageZone best = null;
        int bestCount = outside;
        foreach (KeyValuePair<StageZone, int> pair in counts)
        {
            if (pair.Value > bestCount)
            {
                best = pair.Key;
                bestCount = pair.Value;
            }
        }

        return best;
    }

    private static string GetBuildingName(List<Unit> cluster)
    {
        int castle = 0;
        int shack = 0;
        int stoneWall = 0;
        int deck = 0;
        foreach (Unit unit in cluster)
        {
            string objectName = unit.Go.name;
            if (HasAnyToken(objectName, new[] { "Windmill" }))
                return WindmillName;

            if (HasAnyToken(objectName, new[] { "Watermill" }))
                return WatermillName;

            if (HasAnyToken(objectName, new[] { "WatchTower" }))
                return WatchTowerName;

            if (HasAnyToken(objectName, CastleTokens))
                castle++;

            if (HasAnyToken(objectName, ShackTokens))
                shack++;

            if (HasAnyToken(objectName, StoneWallTokens))
                stoneWall++;

            if (HasAnyToken(objectName, DeckTokens))
                deck++;
        }

        float total = cluster.Count;
        if (castle >= total * CastlePartRatio || cluster.Count >= CastlePartCount)
            return CastleName;

        if (shack >= total * MajorityRatio)
            return ShackName;

        if (stoneWall >= total * MajorityRatio)
            return StoneWallName;

        if (deck >= total * MajorityRatio)
            return DeckName;

        if (cluster.Count == 1 && HasAnyToken(cluster[0].Go.name, new[] { "Well" }))
            return WellName;

        return HouseName;
    }

    // 건물 부품 근처(거리 안)에 있는 소품을 그 건물 묶음에 붙이고, 남은 소품을 돌려준다
    private List<Unit> AttachNearbyProps(List<Group> groups, List<Unit> props)
    {
        var grid = new SpatialGrid();
        var owners = new List<Group>();
        var parts = new List<Unit>();
        foreach (Group group in groups)
        {
            foreach (Unit member in group.Members)
            {
                grid.Add(parts.Count, member.Bounds, _propAttachDistance);
                parts.Add(member);
                owners.Add(group);
            }
        }

        var remaining = new List<Unit>();
        float limit = _propAttachDistance * _propAttachDistance;
        foreach (Unit prop in props)
        {
            Group best = null;
            float bestDistance = float.MaxValue;
            foreach (int index in grid.Query(prop.Bounds, _propAttachDistance))
            {
                float distance = parts[index].Bounds.SqrDistance(prop.Bounds.center);
                if (distance <= limit && distance < bestDistance)
                {
                    best = owners[index];
                    bestDistance = distance;
                }
            }

            if (best != null)
                best.NearbyProps.Add(prop);
            else
                remaining.Add(prop);
        }

        return remaining;
    }

    private static void AddGroups(Plan plan, List<List<Unit>> clusters, Transform parent, string baseName)
    {
        foreach (List<Unit> cluster in clusters)
        {
            var group = new Group { Parent = parent, BaseName = baseName };
            group.Members.AddRange(cluster);
            plan.Groups.Add(group);
        }
    }

    // 묶음마다 "이름 + 번호"를 붙이고 이동 계획에 넣는다. 북쪽(+Z)부터, 같은 줄이면 서쪽(-X)부터 번호를 매긴다
    private static void NameGroups(Plan plan)
    {
        foreach (Group group in plan.Groups)
        {
            group.Bounds = group.Members[0].Bounds;
            foreach (Unit member in group.Members)
                group.Bounds.Encapsulate(member.Bounds);
        }

        plan.Groups.Sort((a, b) =>
        {
            int byZ = b.Bounds.center.z.CompareTo(a.Bounds.center.z);
            return byZ != 0 ? byZ : a.Bounds.center.x.CompareTo(b.Bounds.center.x);
        });

        var counters = new Dictionary<(Transform, string), int>();
        foreach (Group group in plan.Groups)
        {
            bool insideZone = group.Parent.GetComponent<StageZone>() != null;
            bool isBuilding = group.Members[0].Category == Category.Building;
            counters.TryGetValue((group.Parent, group.BaseName), out int number);
            number++;
            counters[(group.Parent, group.BaseName)] = number;

            string groupName = $"{group.BaseName}{number}";
            string[] path = insideZone && isBuilding ? new[] { BuildingFolder, groupName } : new[] { groupName };
            bool splitParts = isBuilding && group.Members.Count >= PartFolderThreshold;
            foreach (Unit member in group.Members)
            {
                if (!splitParts)
                {
                    plan.Moves.Add((member, group.Parent, path));
                    continue;
                }

                var partPath = new List<string>(path) { GetPartFolder(member.Go.name) };
                plan.Moves.Add((member, group.Parent, partPath.ToArray()));
            }

            if (group.NearbyProps.Count == 0)
                continue;

            var propPath = new List<string>(path) { NearbyPropFolder };
            foreach (Unit prop in group.NearbyProps)
                plan.Moves.Add((prop, group.Parent, propPath.ToArray()));
        }
    }

    private static string Describe(Plan plan, int unitCount, List<StageZone> zones)
    {
        // 부모별로 폴더 종류마다 오브젝트 수를 센다. 묶음 이름의 번호(집1, 집2…)는 떼고 종류별로 합친다
        var perFolder = new SortedDictionary<string, SortedDictionary<string, int>>();
        var groupCounts = new Dictionary<string, HashSet<string>>();
        foreach ((Unit _, Transform parent, string[] path) in plan.Moves)
        {
            bool inBuildingFolder = path[0] == BuildingFolder && path.Length > 1;
            string groupName = inBuildingFolder ? path[1] : path[0];
            string folder = inBuildingFolder ? $"{BuildingFolder} / {StripNumber(groupName)}" : StripNumber(groupName);
            if (!perFolder.TryGetValue(parent.name, out SortedDictionary<string, int> folders))
            {
                folders = new SortedDictionary<string, int>();
                perFolder.Add(parent.name, folders);
            }

            folders.TryGetValue(folder, out int count);
            folders[folder] = count + 1;

            string groupKey = $"{parent.name}|{folder}";
            if (!groupCounts.TryGetValue(groupKey, out HashSet<string> names))
            {
                names = new HashSet<string>();
                groupCounts.Add(groupKey, names);
            }

            names.Add(groupName);
        }

        string text = $"오브젝트 {unitCount}개, 구역 {zones.Count}개, 묶음 {plan.Groups.Count}개\n";
        foreach (KeyValuePair<string, SortedDictionary<string, int>> parentPair in perFolder)
        {
            text += $"\n[{parentPair.Key}]\n";
            foreach (KeyValuePair<string, int> folderPair in parentPair.Value)
            {
                int groupCount = groupCounts[$"{parentPair.Key}|{folderPair.Key}"].Count;
                string groupText = groupCount > 1 ? $" (묶음 {groupCount}개)" : "";
                text += $"  {folderPair.Key}: 오브젝트 {folderPair.Value}개{groupText}\n";
            }
        }

        var largest = new List<Group>(plan.Groups);
        largest.Sort((a, b) => b.Members.Count.CompareTo(a.Members.Count));
        text += "\n가장 큰 묶음:\n";
        for (int i = 0; i < Mathf.Min(PreviewLargestCount, largest.Count); i++)
        {
            Group group = largest[i];
            text += $"  {group.Parent.name} / {group.BaseName}: 부품 {group.Members.Count}개, 주변 소품 {group.NearbyProps.Count}개, 크기 {group.Bounds.size.x:0}x{group.Bounds.size.z:0}m\n";
        }

        return text;
    }

    // ── 실행 ──────────────────────────────────────────────

    private void Execute()
    {
        Plan plan = BuildPlan();
        if (plan.Moves.Count == 0)
        {
            _message = plan.Summary;
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog("씬 오브젝트 정리", $"{plan.Moves.Count}개 오브젝트의 부모를 바꿉니다. 위치는 그대로입니다.\nCtrl+Z로 되돌릴 수 있습니다.", "정리", "취소");
        if (!confirmed)
            return;

        Undo.SetCurrentGroupName("Scene Organize");
        int undoGroup = Undo.GetCurrentGroup();
        var folders = new Dictionary<string, Transform>();
        var oldParents = new HashSet<Transform>();

        try
        {
            for (int i = 0; i < plan.Moves.Count; i++)
            {
                (Unit unit, Transform parent, string[] path) = plan.Moves[i];
                if (i % ProgressStep == 0)
                    EditorUtility.DisplayProgressBar("씬 오브젝트 정리", unit.Go.name, (float)i / plan.Moves.Count);

                Transform folder = GetOrCreateFolder(parent, path, folders);
                Transform current = unit.Go.transform;
                if (current.parent == folder)
                    continue;

                if (current.parent != null)
                    oldParents.Add(current.parent);

                Undo.SetTransformParent(current, folder, true, "Scene Organize");
            }

            int removed = RemoveEmptyFolders(oldParents);
            SortFolders(folders.Values);
            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            _message = $"정리했습니다. 빈 묶음 {removed}개를 지웠습니다. 씬을 저장하세요.\n\n{plan.Summary}";
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private static Transform GetOrCreateFolder(Transform parent, string[] path, Dictionary<string, Transform> cache)
    {
        Transform current = parent;
        string key = parent.GetInstanceID().ToString();
        foreach (string folderName in path)
        {
            key += "/" + folderName;
            if (cache.TryGetValue(key, out Transform cached) && cached != null)
            {
                current = cached;
                continue;
            }

            Transform existing = current.Find(folderName);
            if (existing == null)
            {
                var folder = new GameObject(folderName);
                Undo.RegisterCreatedObjectUndo(folder, "Scene Organize");
                folder.transform.SetParent(current, false);
                existing = folder.transform;
            }

            cache[key] = existing;
            current = existing;
        }

        return current;
    }

    // 만든 폴더들을 부모 안에서 이름순(종류 → 번호)으로 정렬한다. 집1, 집2 … 집10 순서가 되게 번호는 숫자로 비교한다
    private static void SortFolders(IEnumerable<Transform> folders)
    {
        var parents = new HashSet<Transform>();
        foreach (Transform folder in folders)
        {
            if (folder != null && folder.parent != null)
                parents.Add(folder.parent);
        }

        foreach (Transform parent in parents)
        {
            var children = new List<Transform>();
            for (int i = 0; i < parent.childCount; i++)
                children.Add(parent.GetChild(i));

            children.Sort(CompareFolderNames);
            for (int i = 0; i < children.Count; i++)
            {
                if (children[i].GetSiblingIndex() != i)
                    Undo.SetSiblingIndex(children[i], i, "Scene Organize");
            }
        }
    }

    private static int CompareFolderNames(Transform a, Transform b)
    {
        string baseA = StripNumber(a.name);
        string baseB = StripNumber(b.name);
        int byBase = string.CompareOrdinal(baseA, baseB);
        if (byBase != 0)
            return byBase;

        int.TryParse(a.name.Substring(baseA.Length), out int numberA);
        int.TryParse(b.name.Substring(baseB.Length), out int numberB);
        return numberA.CompareTo(numberB);
    }

    // 옮기고 나서 비어 버린 묶음(트랜스폼만 있는 오브젝트)을 지운다. 구역·루트·스폰 지점은 지우지 않는다
    private static int RemoveEmptyFolders(HashSet<Transform> candidates)
    {
        var protectedTransforms = new HashSet<Transform>();
        foreach (StageZone zone in FindObjectsByType<StageZone>(FindObjectsSortMode.None))
        {
            protectedTransforms.Add(zone.transform);
            protectedTransforms.Add(zone.SpawnPoint);
        }

        int removed = 0;
        var queue = new Queue<Transform>(candidates);
        while (queue.Count > 0)
        {
            Transform node = queue.Dequeue();
            if (node == null || node.parent == null || protectedTransforms.Contains(node))
                continue;

            if (node.childCount > 0 || node.GetComponents<Component>().Length > 1 || PrefabUtility.IsPartOfPrefabInstance(node.gameObject))
                continue;

            Transform parent = node.parent;
            Undo.DestroyObjectImmediate(node.gameObject);
            removed++;
            queue.Enqueue(parent);
        }

        return removed;
    }

    // ── 묶기 ──────────────────────────────────────────────

    // 범위끼리 margin 안으로 가까운 것을 같은 묶음으로 잇는다
    private static List<List<Unit>> Cluster(List<Unit> items, float margin)
    {
        var grid = new SpatialGrid();
        for (int i = 0; i < items.Count; i++)
            grid.Add(i, items[i].Bounds, margin);

        int[] parents = new int[items.Count];
        for (int i = 0; i < parents.Length; i++)
            parents[i] = i;

        for (int i = 0; i < items.Count; i++)
        {
            Bounds expanded = items[i].Bounds;
            expanded.Expand(margin * 2f);
            foreach (int j in grid.Query(items[i].Bounds, margin))
            {
                if (j > i && expanded.Intersects(items[j].Bounds))
                    Union(parents, i, j);
            }
        }

        var byRoot = new Dictionary<int, List<Unit>>();
        for (int i = 0; i < items.Count; i++)
        {
            int root = Find(parents, i);
            if (!byRoot.TryGetValue(root, out List<Unit> cluster))
            {
                cluster = new List<Unit>();
                byRoot.Add(root, cluster);
            }

            cluster.Add(items[i]);
        }

        return new List<List<Unit>>(byRoot.Values);
    }

    private static int Find(int[] parents, int index)
    {
        while (parents[index] != index)
        {
            parents[index] = parents[parents[index]];
            index = parents[index];
        }

        return index;
    }

    private static void Union(int[] parents, int a, int b)
    {
        int rootA = Find(parents, a);
        int rootB = Find(parents, b);
        if (rootA != rootB)
            parents[rootB] = rootA;
    }

    // 위에서 본 격자(X·Z)에 범위를 넣어 두고, 겹칠 수 있는 후보만 빨리 찾는다
    private class SpatialGrid
    {
        private readonly Dictionary<Vector2Int, List<int>> _cells = new Dictionary<Vector2Int, List<int>>();
        private readonly HashSet<int> _found = new HashSet<int>();

        public void Add(int index, Bounds bounds, float margin)
        {
            foreach (Vector2Int cell in GetCells(bounds, margin))
            {
                if (!_cells.TryGetValue(cell, out List<int> list))
                {
                    list = new List<int>();
                    _cells.Add(cell, list);
                }

                list.Add(index);
            }
        }

        public IEnumerable<int> Query(Bounds bounds, float margin)
        {
            _found.Clear();
            foreach (Vector2Int cell in GetCells(bounds, margin))
            {
                if (!_cells.TryGetValue(cell, out List<int> list))
                    continue;

                foreach (int index in list)
                {
                    if (_found.Add(index))
                        yield return index;
                }
            }
        }

        private static IEnumerable<Vector2Int> GetCells(Bounds bounds, float margin)
        {
            int minX = Mathf.FloorToInt((bounds.min.x - margin) / GridCellSize);
            int maxX = Mathf.FloorToInt((bounds.max.x + margin) / GridCellSize);
            int minZ = Mathf.FloorToInt((bounds.min.z - margin) / GridCellSize);
            int maxZ = Mathf.FloorToInt((bounds.max.z + margin) / GridCellSize);
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                    yield return new Vector2Int(x, z);
            }
        }
    }

    private static string GetPartFolder(string objectName)
    {
        foreach ((string folder, string[] tokens) in PartFolders)
        {
            if (HasAnyToken(objectName, tokens))
                return folder;
        }

        return OtherPartFolder;
    }

    // "집12" → "집"
    private static string StripNumber(string groupName)
    {
        return groupName.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
    }

    private static bool HasAnyToken(string objectName, string[] tokens)
    {
        foreach (string token in tokens)
        {
            if (objectName.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }
}
