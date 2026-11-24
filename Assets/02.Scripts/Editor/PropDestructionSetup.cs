using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 씬의 소품을 "날아감 / 부서짐 / 부서지지 않음"으로 나눠 한 번에 설정하는 창.
// Tools > Map > 소품 부서짐 설정
// - 이름으로 자동 분류한다 (단어 목록은 창에서 고칠 수 있다). 부서짐 단어를 먼저 보고, 그다음 날아감 단어를 본다
// - 선택한 오브젝트만, 또는 열린 씬 전체에 적용한다
// - 날아감: ScatterProp + 충돌체, 부서짐: BreakableProp + 충돌체 + 조각 모음(프리팹마다 한 번 자동 생성)
// - 부서짐 중 속이 찬 소품(건초더미·장작더미 등)은 잘린 면을 단면으로 막아 껍데기처럼 비어 보이지 않게 한다 (오크통·상자는 제외)
// - 부서짐 중 작은 도기류(접시·항아리)는 적이 몸으로 부딪혀도 부서지게 한다. 길찾기 장애물로 두지 않아 적이 그냥 지나간다
// - "날아감 소품 다시 분류": 지금 날아감인 소품 중 부서짐 단어에 맞는 것만 부서짐으로 바꾼다 (단어 목록을 고친 뒤 다른 소품은 건드리지 않고 반영)
// - 두 경우 모두 레이어를 Destructible로 바꾸고 Static을 끈다 (움직여야 하므로)
// - 부서진 조각이 지형 위에 떨어지도록 지형을 Ground 레이어로 바꾼다
// - 날아감 소품은 길찾기(NavMesh) 굽기에서 뺀다. 적은 소품을 피해 돌아가지 않고 그냥 지나가며 밀어낸다
//   (Static을 끄므로 예전 Navigation 창 굽기에서도 빠지고, NavMeshSurface 굽기는 NavMeshModifier로 뺀다)
// - "구역 안" 범위: 고른 StageZone 안의 소품에만 적용한다. 구역의 벽 변 가까이에 있는 소품(길을 막는 울타리·수레·나무더미 등)은
//   경계 보호 거리 안에 있으면 부서지지 않음으로 둔다. 출입구·뚫림 변(구역끼리 이어지는 곳)은 보호하지 않는다
public class PropDestructionSetup : EditorWindow
{
    private const string ChunkFolder = "Assets/05.Models/BreakChunks";
    private const string DefaultBreakNames = "Bench_a, Table, Railing, Stakes, WoodPile, WoodenPile, TimberPile, HayBayle, BarrelHolder, Barrels, Barrel_b, Handwheel, WoodenBox, Shelf, Trough, CutLog, Plate, Pot_a, Pot_b, Pot_c";
    private const string DefaultScatterNames = "Cup, Pot, Bucket, Basket, Bag, Barrel, Basin, Smith, Sword, Shield, Bench_b";

    // 부서짐 소품 중 적이 몸으로 부딪혀도 부서지는 것 (작은 도기류). 길찾기 장애물로 두지 않는다
    private const string DefaultContactNames = "Plate, Pot_a, Pot_b, Pot_c";

    // 부서짐 소품 중 속이 꽉 찬 것 (잘린 면을 단면으로 막는다). 오크통·상자처럼 원래 속이 빈 소품은 넣지 않는다
    private const string DefaultSolidNames = "HayBayle, WoodPile, WoodenPile, TimberPile, CutLog, Stakes";

    // 속이 찬 것 중 막대처럼 서로 떨어진 것 (장작 한 개씩 따로 단면을 만든다). 나머지는 단면 전체를 한 번에 채운다
    private const string DefaultSeparateNames = "Stakes";

    // 단면을 붙인 조각 모음 파일 이름 뒤에 붙인다
    private const string SolidSuffix = "_Solid";
    private const string SeparateSuffix = "_SolidParts";

    // 소품 하나를 자를 조각 수 (대략)
    private const int DefaultChunkCount = 8;
    private const int MinChunkCount = 2;
    private const int MaxChunkCount = 24;

    // 상자 꼭짓점 수
    private const int BoxCornerCount = 8;

    // 구역 벽 변에서 이 거리 안의 소품은 부서지지 않게 둔다 (m)
    private const float DefaultEdgeKeepDistance = 3f;

    // 메시에 접선 정보가 없을 때 쓰는 값
    private static readonly Vector4 DefaultTangent = new Vector4(1f, 0f, 0f, 1f);

    private enum ApplyScope
    {
        [InspectorName("선택한 오브젝트")]
        Selection,

        [InspectorName("고른 구역 안 (경계 제외)")]
        Zones,

        [InspectorName("씬 전체")]
        WholeScene
    }

    // 조각의 잘린 면을 어떻게 막을지
    private enum ChunkFill
    {
        // 막지 않는다 (오크통·상자처럼 원래 속이 빈 소품)
        Hollow,

        // 잘린 단면 전체를 채운다 (건초더미·장작더미)
        Whole,

        // 서로 떨어진 덩어리마다 따로 채운다 (막대 묶음)
        Separate
    }

    private enum PropKind
    {
        None,
        Scatter,
        Break
    }

    private string _breakNames = DefaultBreakNames;
    private string _scatterNames = DefaultScatterNames;
    private string _solidNames = DefaultSolidNames;
    private string _separateNames = DefaultSeparateNames;
    private string _contactNames = DefaultContactNames;
    private int _chunkCount = DefaultChunkCount;
    private ApplyScope _scope = ApplyScope.Zones;
    private float _edgeKeepDistance = DefaultEdgeKeepDistance;
    private readonly Dictionary<StageZone, bool> _zoneToggles = new Dictionary<StageZone, bool>();
    private readonly List<GameObject> _protected = new List<GameObject>();
    private string _message = "";
    private Vector2 _scroll;

    [MenuItem("Tools/Map/소품 부서짐 설정")]
    private static void Open()
    {
        GetWindow<PropDestructionSetup>("소품 부서짐 설정");
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.HelpBox(
            "이름에 아래 단어가 들어가면 자동으로 분류합니다. 어느 쪽에도 없으면 부서지지 않습니다.\n" +
            "같은 이름이라도 따로 바꾸고 싶으면 오브젝트를 선택하고 아래 '선택한 것을 ...' 버튼을 누르세요.",
            MessageType.Info);

        EditorGUILayout.LabelField("부서짐 (조각나서 2초 뒤 가라앉음)", EditorStyles.boldLabel);
        _breakNames = EditorGUILayout.TextArea(_breakNames);
        EditorGUILayout.LabelField("날아감 (물리로 날아가고 구르다 멈춤)", EditorStyles.boldLabel);
        _scatterNames = EditorGUILayout.TextArea(_scatterNames);
        EditorGUILayout.LabelField("부서짐 중 속이 찬 것 (잘린 면을 단면으로 막음)", EditorStyles.boldLabel);
        _solidNames = EditorGUILayout.TextArea(_solidNames);
        EditorGUILayout.LabelField("그중 막대처럼 떨어진 것 (덩어리마다 따로 막음)", EditorStyles.boldLabel);
        _separateNames = EditorGUILayout.TextArea(_separateNames);
        EditorGUILayout.LabelField("부서짐 중 적이 부딪혀도 부서지는 것 (작은 도기류)", EditorStyles.boldLabel);
        _contactNames = EditorGUILayout.TextArea(_contactNames);
        _chunkCount = EditorGUILayout.IntSlider("부서질 때 조각 수", _chunkCount, MinChunkCount, MaxChunkCount);

        EditorGUILayout.Space();
        _scope = (ApplyScope)EditorGUILayout.EnumPopup("적용 범위", _scope);
        if (_scope == ApplyScope.Zones)
            DrawZoneOptions();

        if (GUILayout.Button("미리 보기 (자동 분류)"))
            _message = Describe(Classify(CollectTargets()));

        if (_scope == ApplyScope.Zones && GUILayout.Button("경계 보호 소품 선택해서 보기"))
        {
            CollectTargets();
            Selection.objects = _protected.ToArray();
        }

        if (GUILayout.Button("자동 분류대로 적용"))
            ApplyAuto();

        if (GUILayout.Button("열린 씬의 부서짐 소품 조각만 다시 연결"))
            RelinkChunks();

        if (GUILayout.Button("날아감 소품 다시 분류 (부서짐 단어에 맞는 것만 바꾸기)"))
            ReclassifyScatter();

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("선택한 것을 직접 지정", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("날아감"))
                ApplyManual(PropKind.Scatter);

            if (GUILayout.Button("부서짐"))
                ApplyManual(PropKind.Break);

            if (GUILayout.Button("부서지지 않음"))
                ApplyManual(PropKind.None);
        }

        if (!string.IsNullOrEmpty(_message))
            EditorGUILayout.HelpBox(_message, MessageType.None);

        EditorGUILayout.EndScrollView();
    }

    // 씬의 StageZone 목록을 보여 주고 적용할 구역을 고른다 (스테이지 1·2·이동 길은 기본으로 켠다)
    private void DrawZoneOptions()
    {
        StageZone[] zones = FindObjectsByType<StageZone>(FindObjectsSortMode.InstanceID);
        foreach (StageZone zone in zones)
        {
            if (!_zoneToggles.ContainsKey(zone))
                _zoneToggles[zone] = zone.ZoneId == StageZoneId.Stage1 || zone.ZoneId == StageZoneId.Stage2 || zone.ZoneId == StageZoneId.Path;

            _zoneToggles[zone] = EditorGUILayout.ToggleLeft($"{zone.name} ({zone.ZoneId})", _zoneToggles[zone]);
        }

        _edgeKeepDistance = EditorGUILayout.FloatField("경계 보호 거리 (m)", _edgeKeepDistance);
        EditorGUILayout.HelpBox("구역의 '벽' 변에서 이 거리 안에 걸친 소품은 부서지지 않게 둡니다.", MessageType.None);
    }

    // 적용 대상을 모은다. 구역 범위에서는 경계 가까운 소품을 _protected에 따로 담는다
    private List<GameObject> CollectTargets()
    {
        var targets = new List<GameObject>();
        _protected.Clear();

        if (_scope == ApplyScope.Selection)
        {
            foreach (GameObject go in Selection.gameObjects)
                AddUnit(go, targets);

            return targets;
        }

        var all = new List<GameObject>();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            CollectUnits(root.transform, all);

        if (_scope == ApplyScope.WholeScene)
            return all;

        var zones = new List<StageZone>();
        foreach (KeyValuePair<StageZone, bool> pair in _zoneToggles)
        {
            if (pair.Key != null && pair.Value)
                zones.Add(pair.Key);
        }

        foreach (GameObject go in all)
        {
            if (!TryGetWorldBounds(go, out Bounds bounds))
                continue;

            StageZone zone = zones.Find(candidate => candidate.Contains(bounds.center));
            if (zone == null)
                continue;

            if (GetDistanceToWallEdge(zone, bounds) < _edgeKeepDistance)
                _protected.Add(go);
            else
                targets.Add(go);
        }

        return targets;
    }

    // 소품 범위가 구역의 "벽" 변에 얼마나 가까운지 (위에서 본 거리, 범위 크기만큼 뺀다)
    private static float GetDistanceToWallEdge(StageZone zone, Bounds bounds)
    {
        var center = new Vector2(bounds.center.x, bounds.center.z);
        float halfSize = Mathf.Max(bounds.extents.x, bounds.extents.z);
        float best = float.MaxValue;
        for (int i = 0; i < zone.PointCount; i++)
        {
            if (zone.GetEdgeMode(i) != ZoneEdgeMode.Wall)
                continue;

            Vector3 from = zone.GetWorldPoint(i);
            Vector3 to = zone.GetWorldPoint((i + 1) % zone.PointCount);
            best = Mathf.Min(best, DistanceToSegment(center, new Vector2(from.x, from.z), new Vector2(to.x, to.z)));
        }

        return best - halfSize;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSquared = ab.sqrMagnitude;
        float t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSquared) : 0f;
        return Vector2.Distance(point, a + ab * t);
    }

    private static bool TryGetWorldBounds(GameObject go, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>())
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

    // 프리팹 인스턴스는 가장 바깥 하나를, 프리팹이 아닌 것은 렌더러가 있는 오브젝트를 한 단위로 본다
    private static void CollectUnits(Transform node, List<GameObject> targets)
    {
        GameObject go = node.gameObject;
        if (go.GetComponent<Terrain>() != null)
            return;

        if (PrefabUtility.IsOutermostPrefabInstanceRoot(go))
        {
            targets.Add(go);
            return;
        }

        if (!PrefabUtility.IsPartOfPrefabInstance(go) && go.GetComponent<Renderer>() != null)
            targets.Add(go);

        for (int i = 0; i < node.childCount; i++)
            CollectUnits(node.GetChild(i), targets);
    }

    private static void AddUnit(GameObject go, List<GameObject> targets)
    {
        GameObject root = PrefabUtility.IsPartOfPrefabInstance(go) ? PrefabUtility.GetOutermostPrefabInstanceRoot(go) : go;
        if (!targets.Contains(root))
            targets.Add(root);
    }

    private Dictionary<GameObject, PropKind> Classify(List<GameObject> targets)
    {
        string[] breakTokens = ParseTokens(_breakNames);
        string[] scatterTokens = ParseTokens(_scatterNames);
        var result = new Dictionary<GameObject, PropKind>();
        foreach (GameObject go in _protected)
            result[go] = PropKind.None;

        foreach (GameObject go in targets)
        {
            if (HasAnyToken(go.name, breakTokens))
                result[go] = PropKind.Break;
            else if (HasAnyToken(go.name, scatterTokens))
                result[go] = PropKind.Scatter;
            else
                result[go] = PropKind.None;
        }

        return result;
    }

    private string Describe(Dictionary<GameObject, PropKind> plan)
    {
        var counts = new Dictionary<PropKind, Dictionary<string, int>>
        {
            { PropKind.Break, new Dictionary<string, int>() },
            { PropKind.Scatter, new Dictionary<string, int>() },
            { PropKind.None, new Dictionary<string, int>() }
        };

        foreach (KeyValuePair<GameObject, PropKind> pair in plan)
        {
            string key = GetSourceName(pair.Key);
            counts[pair.Value].TryGetValue(key, out int count);
            counts[pair.Value][key] = count + 1;
        }

        string message = $"부서짐 {Total(counts[PropKind.Break])}개 / 날아감 {Total(counts[PropKind.Scatter])}개 / 부서지지 않음 {Total(counts[PropKind.None])}개";
        message += "\n\n[부서짐]" + FormatCounts(counts[PropKind.Break]);
        message += "\n\n[날아감]" + FormatCounts(counts[PropKind.Scatter]);
        if (_scope == ApplyScope.Zones)
            message += $"\n\n경계 보호(부서지지 않음으로 둠): {_protected.Count}개";
        return message;
    }

    private static int Total(Dictionary<string, int> counts)
    {
        int total = 0;
        foreach (int value in counts.Values)
            total += value;

        return total;
    }

    private static string FormatCounts(Dictionary<string, int> counts)
    {
        string text = "";
        foreach (KeyValuePair<string, int> pair in counts)
            text += $"\n  {pair.Key} x{pair.Value}";

        return text;
    }

    private void ApplyAuto()
    {
        Dictionary<GameObject, PropKind> plan = Classify(CollectTargets());
        if (plan.Count == 0)
        {
            _message = "적용할 오브젝트가 없습니다. 적용 범위와 구역 선택을 확인하세요.";
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog("소품 부서짐 설정", Describe(plan) + "\n\nCtrl+Z로 되돌릴 수 있습니다.", "적용", "취소");
        if (confirmed)
            Apply(plan);
    }

    private void ApplyManual(PropKind kind)
    {
        var plan = new Dictionary<GameObject, PropKind>();
        var targets = new List<GameObject>();
        foreach (GameObject go in Selection.gameObjects)
            AddUnit(go, targets);

        foreach (GameObject go in targets)
            plan[go] = kind;

        if (plan.Count > 0)
            Apply(plan);
    }

    private void Apply(Dictionary<GameObject, PropKind> plan)
    {
        Undo.SetCurrentGroupName("Prop Destruction Setup");
        int undoGroup = Undo.GetCurrentGroup();
        int done = 0;
        bool hasBreakable = false;

        try
        {
            foreach (KeyValuePair<GameObject, PropKind> pair in plan)
            {
                EditorUtility.DisplayProgressBar("소품 부서짐 설정", pair.Key.name, (float)done / plan.Count);
                ApplyOne(pair.Key, pair.Value);
                hasBreakable |= pair.Value == PropKind.Break;
                done++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        if (hasBreakable)
            SetTerrainsToGroundLayer();

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        _message = $"{done}개에 적용했습니다. 씬을 저장하세요.";
    }

    private void ApplyOne(GameObject go, PropKind kind)
    {
        foreach (ScatterProp old in go.GetComponents<ScatterProp>())
            Undo.DestroyObjectImmediate(old);

        foreach (BreakableProp old in go.GetComponents<BreakableProp>())
            Undo.DestroyObjectImmediate(old);

        foreach (NavMeshModifier old in go.GetComponents<NavMeshModifier>())
        {
            if (old.ignoreFromBuild)
                Undo.DestroyObjectImmediate(old);
        }

        if (kind == PropKind.None)
        {
            if (go.layer == Layers.Destructible)
                SetLayerRecursively(go, 0);

            return;
        }

        foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(child.gameObject, "Prop Destruction Setup");
            GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
        }

        SetLayerRecursively(go, Layers.Destructible);
        EnsureCollider(go, kind == PropKind.Scatter);

        if (kind == PropKind.Scatter)
        {
            Undo.AddComponent<ScatterProp>(go);
            NavMeshModifier modifier = Undo.AddComponent<NavMeshModifier>(go);
            modifier.ignoreFromBuild = true;
            return;
        }

        BreakableProp breakable = Undo.AddComponent<BreakableProp>(go);
        var serialized = new SerializedObject(breakable);
        serialized.FindProperty("_chunkSet").objectReferenceValue = GetOrCreateChunks(go, _chunkCount, GetFill(go));
        serialized.FindProperty("_breakOnEnemyContact").boolValue = HasAnyToken(go.name, ParseTokens(_contactNames));
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // 지금 날아감인 소품 중 이름이 부서짐 단어에 맞는 것만 부서짐으로 바꾼다. 다른 소품 설정은 그대로 둔다
    private void ReclassifyScatter()
    {
        string[] breakTokens = ParseTokens(_breakNames);
        var plan = new Dictionary<GameObject, PropKind>();
        foreach (ScatterProp scatter in FindObjectsByType<ScatterProp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject go = scatter.gameObject;
            if (HasAnyToken(go.name, breakTokens))
                plan[go] = PropKind.Break;
        }

        if (plan.Count == 0)
        {
            _message = "부서짐으로 바꿀 날아감 소품이 없습니다.";
            return;
        }

        bool confirmed = EditorUtility.DisplayDialog("소품 부서짐 설정", Describe(plan) + "\n\nCtrl+Z로 되돌릴 수 있습니다.\n바꾼 뒤 구역 NavMesh를 다시 구우세요.", "적용", "취소");
        if (confirmed)
            Apply(plan);
    }

    private ChunkFill GetFill(GameObject go)
    {
        if (!HasAnyToken(go.name, ParseTokens(_solidNames)))
            return ChunkFill.Hollow;

        return HasAnyToken(go.name, ParseTokens(_separateNames)) ? ChunkFill.Separate : ChunkFill.Whole;
    }

    // 다른 설정은 그대로 두고, 열린 씬의 부서짐 소품마다 조각 모음만 (속이 찬 것은 채운 조각으로) 다시 고른다
    private void RelinkChunks()
    {
        BreakableProp[] props = FindObjectsByType<BreakableProp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int solidCount = 0;
        try
        {
            for (int i = 0; i < props.Length; i++)
            {
                GameObject go = props[i].gameObject;
                EditorUtility.DisplayProgressBar("조각 다시 연결", go.name, (float)i / props.Length);
                ChunkFill fill = GetFill(go);
                var serialized = new SerializedObject(props[i]);
                serialized.FindProperty("_chunkSet").objectReferenceValue = GetOrCreateChunks(go, _chunkCount, fill);
                serialized.ApplyModifiedProperties();
                if (fill != ChunkFill.Hollow)
                    solidCount++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        _message = $"부서짐 소품 {props.Length}개의 조각을 다시 연결했습니다 (속을 채운 것 {solidCount}개). 씬을 저장하세요.";
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
        {
            Undo.RecordObject(child.gameObject, "Prop Destruction Setup");
            child.gameObject.layer = layer;
        }
    }

    // 충돌체가 없으면 모양에 맞는 상자 충돌체를 붙인다. 날아가는 소품은 메시 충돌체를 볼록으로 바꾼다 (물리 이동에 필요)
    private static void EnsureCollider(GameObject go, bool needsConvex)
    {
        Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
        if (colliders.Length == 0)
        {
            if (!TryGetLocalBounds(go, out Bounds bounds))
                return;

            BoxCollider box = Undo.AddComponent<BoxCollider>(go);
            box.center = bounds.center;
            box.size = bounds.size;
            return;
        }

        if (!needsConvex)
            return;

        foreach (Collider collider in colliders)
        {
            if (collider is MeshCollider meshCollider && !meshCollider.convex)
            {
                Undo.RecordObject(meshCollider, "Prop Destruction Setup");
                meshCollider.convex = true;
            }
        }
    }

    // 루트 기준 로컬 좌표로 본 메시 범위 (LOD가 있으면 LOD0만)
    private static bool TryGetLocalBounds(GameObject root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (MeshFilter filter in GetLod0Filters(root))
        {
            if (filter.sharedMesh == null)
                continue;

            Bounds meshBounds = filter.sharedMesh.bounds;
            Vector3 min = meshBounds.min;
            Vector3 max = meshBounds.max;
            for (int i = 0; i < BoxCornerCount; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 local = root.transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                if (!found)
                {
                    bounds = new Bounds(local, Vector3.zero);
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(local);
                }
            }
        }

        return found;
    }

    private static List<MeshFilter> GetLod0Filters(GameObject root)
    {
        var filters = new List<MeshFilter>();
        LODGroup lodGroup = root.GetComponentInChildren<LODGroup>();
        if (lodGroup != null && lodGroup.lodCount > 0)
        {
            foreach (Renderer renderer in lodGroup.GetLODs()[0].renderers)
            {
                if (renderer == null)
                    continue;

                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter != null)
                    filters.Add(filter);
            }

            return filters;
        }

        filters.AddRange(root.GetComponentsInChildren<MeshFilter>());
        return filters;
    }

    private static void SetTerrainsToGroundLayer()
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain.gameObject.layer == Layers.Ground)
                continue;

            Undo.RecordObject(terrain.gameObject, "Prop Destruction Setup");
            terrain.gameObject.layer = Layers.Ground;
        }
    }

    private static string GetSourceName(GameObject go)
    {
        GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
        return source != null ? source.name : go.name;
    }

    // ── 조각 만들기 ──────────────────────────────────────────────

    // 소품의 원본 프리팹마다 조각 모음을 한 번 만들어 저장하고, 있으면 다시 쓴다
    // fill: 잘린 면을 막는 방식. 방식마다 따로 저장한다
    private static BreakChunkSet GetOrCreateChunks(GameObject go, int chunkCount, ChunkFill fill)
    {
        string key = GetSourceName(go);
        string suffix = fill == ChunkFill.Whole ? SolidSuffix : fill == ChunkFill.Separate ? SeparateSuffix : "";
        string path = $"{ChunkFolder}/{key}_{chunkCount}{suffix}.asset";
        BreakChunkSet existing = AssetDatabase.LoadAssetAtPath<BreakChunkSet>(path);
        if (existing != null)
            return existing;

        EnsureFolder(ChunkFolder);
        GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
        GameObject probe = source != null ? (GameObject)PrefabUtility.InstantiatePrefab(source) : Instantiate(go);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        probe.transform.localScale = Vector3.one;

        BreakChunkSet set = CreateInstance<BreakChunkSet>();
        AssetDatabase.CreateAsset(set, path);
        List<BreakChunkSet.Chunk> chunks = BuildChunks(probe, chunkCount, fill);
        foreach (BreakChunkSet.Chunk chunk in chunks)
            AssetDatabase.AddObjectToAsset(chunk.Mesh, set);

        set.SetChunks(chunks);
        EditorUtility.SetDirty(set);
        DestroyImmediate(probe);
        return set;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    // 조각 하나에 들어갈 삼각형을 재질별로 모으는 그릇
    private class ChunkBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector4> Tangents = new List<Vector4>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Material> Materials = new List<Material>();
        public readonly List<List<int>> Triangles = new List<List<int>>();
        public readonly Dictionary<long, int> Remap = new Dictionary<long, int>();

        public List<int> GetTriangles(Material material)
        {
            int index = Materials.IndexOf(material);
            if (index >= 0)
                return Triangles[index];

            Materials.Add(material);
            Triangles.Add(new List<int>());
            return Triangles[Triangles.Count - 1];
        }
    }

    // 소품 메시를 격자로 나눠, 삼각형 가운데가 속한 칸끼리 한 조각으로 묶는다
    // fill이 Hollow가 아니면 칸 경계마다 잘린 면을 단면으로 막아 속이 찬 덩어리처럼 보이게 한다
    private static List<BreakChunkSet.Chunk> BuildChunks(GameObject root, int chunkCount, ChunkFill fill)
    {
        List<MeshFilter> filters = GetLod0Filters(root);
        if (!TryGetLocalBounds(root, out Bounds bounds))
            return new List<BreakChunkSet.Chunk>();

        Vector3Int cells = GetGridDivisions(bounds.size, chunkCount);
        var builders = new Dictionary<int, ChunkBuilder>();
        var sourceTriangles = new List<SolidChunkFiller.SourceTriangle>();
        Matrix4x4 rootFromWorld = root.transform.worldToLocalMatrix;

        for (int filterIndex = 0; filterIndex < filters.Count; filterIndex++)
        {
            MeshFilter filter = filters[filterIndex];
            Mesh mesh = filter.sharedMesh;
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (mesh == null || renderer == null)
                continue;

            Matrix4x4 toRoot = rootFromWorld * filter.transform.localToWorldMatrix;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Vector2[] uvs = mesh.uv;
            Material[] materials = renderer.sharedMaterials;

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                Material material = materials.Length > 0 ? materials[Mathf.Min(sub, materials.Length - 1)] : null;
                int[] triangles = mesh.GetTriangles(sub);
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    Vector3 a = toRoot.MultiplyPoint3x4(vertices[triangles[t]]);
                    Vector3 b = toRoot.MultiplyPoint3x4(vertices[triangles[t + 1]]);
                    Vector3 c = toRoot.MultiplyPoint3x4(vertices[triangles[t + 2]]);
                    int cell = GetCellIndex((a + b + c) / 3f, bounds, cells);
                    if (fill != ChunkFill.Hollow)
                        sourceTriangles.Add(CreateSourceTriangle(a, b, c, uvs, triangles, t, material));

                    if (!builders.TryGetValue(cell, out ChunkBuilder builder))
                    {
                        builder = new ChunkBuilder();
                        builders.Add(cell, builder);
                    }

                    List<int> target = builder.GetTriangles(material);
                    for (int k = 0; k < 3; k++)
                    {
                        int vertexIndex = triangles[t + k];
                        long remapKey = ((long)filterIndex << 32) | (uint)vertexIndex;
                        if (!builder.Remap.TryGetValue(remapKey, out int newIndex))
                        {
                            newIndex = builder.Vertices.Count;
                            builder.Remap.Add(remapKey, newIndex);
                            builder.Vertices.Add(toRoot.MultiplyPoint3x4(vertices[vertexIndex]));
                            builder.Normals.Add(normals.Length > 0 ? toRoot.MultiplyVector(normals[vertexIndex]).normalized : Vector3.up);
                            builder.Uvs.Add(uvs.Length > 0 ? uvs[vertexIndex] : Vector2.zero);

                            Vector4 tangent = tangents.Length > 0 ? tangents[vertexIndex] : DefaultTangent;
                            Vector3 direction = toRoot.MultiplyVector(new Vector3(tangent.x, tangent.y, tangent.z)).normalized;
                            builder.Tangents.Add(new Vector4(direction.x, direction.y, direction.z, tangent.w));
                        }

                        target.Add(newIndex);
                    }
                }
            }
        }

        if (fill != ChunkFill.Hollow)
            AddCaps(builders, sourceTriangles, bounds, cells, fill == ChunkFill.Separate);

        var chunks = new List<BreakChunkSet.Chunk>();
        foreach (KeyValuePair<int, ChunkBuilder> pair in builders)
            chunks.Add(CreateChunk(pair.Value, $"{root.name}_Chunk{chunks.Count}"));

        return chunks;
    }

    // 조각 수가 대략 chunkCount가 되도록, 긴 축부터 나눈다
    private static Vector3Int GetGridDivisions(Vector3 size, int chunkCount)
    {
        var cells = new Vector3Int(1, 1, 1);
        while (cells.x * cells.y * cells.z < chunkCount)
        {
            float x = size.x / cells.x;
            float y = size.y / cells.y;
            float z = size.z / cells.z;
            if (x >= y && x >= z)
                cells.x++;
            else if (y >= z)
                cells.y++;
            else
                cells.z++;
        }

        return cells;
    }

    private static SolidChunkFiller.SourceTriangle CreateSourceTriangle(
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector2[] uvs,
        int[] triangles,
        int start,
        Material material
    )
    {
        Vector2 uvA = uvs.Length > 0 ? uvs[triangles[start]] : Vector2.zero;
        Vector2 uvB = uvs.Length > 0 ? uvs[triangles[start + 1]] : Vector2.zero;
        Vector2 uvC = uvs.Length > 0 ? uvs[triangles[start + 2]] : Vector2.zero;
        return new SolidChunkFiller.SourceTriangle(a, b, c, uvA, uvB, uvC, material);
    }

    // 칸 경계에서 잘린 면을 막는 단면을 양쪽 조각에 더한다
    // separateLumps: 서로 떨어진 덩어리마다 따로 단면을 만든다
    private static void AddCaps(
        Dictionary<int, ChunkBuilder> builders,
        List<SolidChunkFiller.SourceTriangle> sourceTriangles,
        Bounds bounds,
        Vector3Int cells,
        bool separateLumps
    )
    {
        var filledCells = new HashSet<Vector3Int>();
        for (int z = 0; z < cells.z; z++)
        {
            for (int y = 0; y < cells.y; y++)
            {
                for (int x = 0; x < cells.x; x++)
                {
                    var cell = new Vector3Int(x, y, z);
                    if (builders.ContainsKey(ToCellIndex(cell, cells)))
                        filledCells.Add(cell);
                }
            }
        }

        foreach (SolidChunkFiller.Cap cap in SolidChunkFiller.Build(sourceTriangles, bounds, cells, filledCells, separateLumps))
        {
            ChunkBuilder builder = builders[ToCellIndex(cap.Cell, cells)];
            int offset = builder.Vertices.Count;
            Vector3 side = Vector3.Cross(cap.Normal, Mathf.Abs(cap.Normal.y) < 1f ? Vector3.up : Vector3.forward).normalized;
            var tangent = new Vector4(side.x, side.y, side.z, 1f);
            for (int i = 0; i < cap.Vertices.Count; i++)
            {
                builder.Vertices.Add(cap.Vertices[i]);
                builder.Normals.Add(cap.Normal);
                builder.Tangents.Add(tangent);
                builder.Uvs.Add(cap.Uvs[i]);
            }

            List<int> target = builder.GetTriangles(cap.Material);
            foreach (int index in cap.Triangles)
                target.Add(offset + index);
        }
    }

    private static int ToCellIndex(Vector3Int cell, Vector3Int cells)
    {
        return (cell.z * cells.y + cell.y) * cells.x + cell.x;
    }

    private static int GetCellIndex(Vector3 point, Bounds bounds, Vector3Int cells)
    {
        var normalized = new Vector3(
            bounds.size.x > 0f ? (point.x - bounds.min.x) / bounds.size.x : 0f,
            bounds.size.y > 0f ? (point.y - bounds.min.y) / bounds.size.y : 0f,
            bounds.size.z > 0f ? (point.z - bounds.min.z) / bounds.size.z : 0f);
        int x = Mathf.Clamp((int)(normalized.x * cells.x), 0, cells.x - 1);
        int y = Mathf.Clamp((int)(normalized.y * cells.y), 0, cells.y - 1);
        int z = Mathf.Clamp((int)(normalized.z * cells.z), 0, cells.z - 1);
        return ToCellIndex(new Vector3Int(x, y, z), cells);
    }

    // 조각의 가운데를 원점으로 옮긴 메시를 만들고, 원래 위치는 LocalPosition에 담는다
    private static BreakChunkSet.Chunk CreateChunk(ChunkBuilder builder, string meshName)
    {
        Vector3 center = Vector3.zero;
        foreach (Vector3 vertex in builder.Vertices)
            center += vertex;

        center /= builder.Vertices.Count;
        for (int i = 0; i < builder.Vertices.Count; i++)
            builder.Vertices[i] -= center;

        var mesh = new Mesh { name = meshName };
        if (builder.Vertices.Count > ushort.MaxValue)
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.SetVertices(builder.Vertices);
        mesh.SetNormals(builder.Normals);
        mesh.SetTangents(builder.Tangents);
        mesh.SetUVs(0, builder.Uvs);
        mesh.subMeshCount = builder.Triangles.Count;
        for (int i = 0; i < builder.Triangles.Count; i++)
            mesh.SetTriangles(builder.Triangles[i], i);

        mesh.RecalculateBounds();
        return new BreakChunkSet.Chunk
        {
            Mesh = mesh,
            Materials = builder.Materials.ToArray(),
            LocalPosition = center
        };
    }

    private static string[] ParseTokens(string text)
    {
        var tokens = new List<string>();
        foreach (string token in text.Split(','))
        {
            string trimmed = token.Trim();
            if (trimmed.Length > 0)
                tokens.Add(trimmed);
        }

        return tokens.ToArray();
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
