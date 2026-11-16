using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > Map > 구역 소품 충돌체 보강
// 구역(StageZone) 안 소품 중 충돌체가 하나도 없는 것에 메시 충돌체를 붙인다.
// 충돌체가 없으면 플레이어와 적이 소품을 그대로 통과하고, NavMesh(물리 충돌체로 굽는다)도 소품 자리를 길로 본다.
// - LOD가 있으면 가장 자세한 LOD0 메시에만 붙인다
// - 풀·꽃처럼 지나가도 되는 것과 아주 작은 소품은 건너뛴다
// - 부서짐·날아감 소품은 "소품 부서짐 설정"이 충돌체를 따로 붙이므로 건너뛴다
// 붙인 뒤 "구역 NavMesh 굽기"를 다시 해야 적이 소품을 피해 다닌다. Ctrl+Z로 되돌릴 수 있다
public static class ZonePropColliderSetup
{
    private const string MenuPath = "Tools/Map/구역 소품 충돌체 보강";
    private const string DialogTitle = "구역 소품 충돌체 보강";

    // 가장 긴 변이 이보다 짧은 소품은 건너뛴다 (m). 컵·접시처럼 길을 막을 필요가 없다
    private const float MinPropSize = 0.5f;

    // 대화 상자에 보여 줄 소품 이름 수
    private const int PreviewNameCount = 15;

    // 이름에 이 단어가 들어가면 지나가도 되는 식물·장식으로 보고 건너뛴다
    private static readonly string[] SkipTokens = { "Grass", "Plant", "Flower", "Foliage", "Bush", "Ivy", "Leaf", "Leaves", "Decal" };

    // 소품을 건너뛴 까닭. 결과 창에 개수를 보여 준다
    private enum SkipReason
    {
        None,
        HasCollider,
        Destructible,
        Foliage,
        TooSmall,
        OutsideZone
    }

    [MenuItem(MenuPath)]
    private static void Run()
    {
        var zones = new List<StageZone>(Object.FindObjectsByType<StageZone>(FindObjectsSortMode.None));
        if (zones.Count == 0)
        {
            EditorUtility.DisplayDialog(DialogTitle, "씬에 구역(StageZone)이 없습니다.", "확인");
            return;
        }

        var targets = new List<GameObject>();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            CollectUnits(root.transform, targets);

        var skipCounts = new Dictionary<SkipReason, int>();
        targets.RemoveAll(go =>
        {
            SkipReason reason = GetSkipReason(go, zones);
            skipCounts.TryGetValue(reason, out int count);
            skipCounts[reason] = count + 1;
            return reason != SkipReason.None;
        });

        if (targets.Count == 0)
        {
            EditorUtility.DisplayDialog(DialogTitle, "충돌체가 필요한 구역 안 소품이 없습니다.\n" + DescribeSkips(skipCounts), "확인");
            return;
        }

        if (!EditorUtility.DisplayDialog(DialogTitle, Describe(targets), "붙이기", "취소"))
            return;

        Undo.SetCurrentGroupName(DialogTitle);
        int undoGroup = Undo.GetCurrentGroup();
        int added = 0;
        foreach (GameObject go in targets)
            added += AddMeshColliders(go);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog(
            DialogTitle,
            $"소품 {targets.Count}개에 메시 충돌체 {added}개를 붙였습니다.\n\"구역 NavMesh 굽기\"를 다시 하고 씬을 저장하세요.",
            "확인");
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

        if (!PrefabUtility.IsPartOfPrefabInstance(go) && go.GetComponent<MeshRenderer>() != null)
            targets.Add(go);

        for (int i = 0; i < node.childCount; i++)
            CollectUnits(node.GetChild(i), targets);
    }

    private static SkipReason GetSkipReason(GameObject go, List<StageZone> zones)
    {
        if (go.GetComponentInChildren<Collider>(true) != null)
            return SkipReason.HasCollider;

        if (go.GetComponent<BreakableProp>() != null || go.GetComponent<ScatterProp>() != null)
            return SkipReason.Destructible;

        if (HasAnyToken(go.name, SkipTokens))
            return SkipReason.Foliage;

        if (!TryGetWorldBounds(go, out Bounds bounds))
            return SkipReason.TooSmall;

        Vector3 size = bounds.size;
        if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < MinPropSize)
            return SkipReason.TooSmall;

        bool isInZone = zones.Exists(zone => zone.PointCount >= 3 && zone.Contains(bounds.center));
        return isInZone ? SkipReason.None : SkipReason.OutsideZone;
    }

    private static string DescribeSkips(Dictionary<SkipReason, int> skipCounts)
    {
        string message = "";
        foreach (KeyValuePair<SkipReason, int> pair in skipCounts)
            message += $"\n  {pair.Key}: {pair.Value}";

        return message;
    }

    // LOD가 있으면 LOD0 렌더러만, 없으면 모든 메시 렌더러에 그 메시 모양의 충돌체를 붙인다
    private static int AddMeshColliders(GameObject go)
    {
        var renderers = new List<Renderer>();
        LODGroup lodGroup = go.GetComponentInChildren<LODGroup>();
        if (lodGroup != null && lodGroup.lodCount > 0)
            renderers.AddRange(lodGroup.GetLODs()[0].renderers);
        else
            renderers.AddRange(go.GetComponentsInChildren<MeshRenderer>());

        int added = 0;
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null)
                continue;

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || renderer.GetComponent<Collider>() != null)
                continue;

            MeshCollider meshCollider = Undo.AddComponent<MeshCollider>(renderer.gameObject);
            meshCollider.sharedMesh = filter.sharedMesh;
            added++;
        }

        return added;
    }

    private static bool TryGetWorldBounds(GameObject go, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (MeshRenderer renderer in go.GetComponentsInChildren<MeshRenderer>())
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

    private static bool HasAnyToken(string objectName, string[] tokens)
    {
        foreach (string token in tokens)
        {
            if (objectName.Contains(token))
                return true;
        }

        return false;
    }

    // 붙일 소품 수와 많은 순서대로 이름 몇 개를 보여 준다
    private static string Describe(List<GameObject> targets)
    {
        var counts = new Dictionary<string, int>();
        foreach (GameObject go in targets)
        {
            string key = GetSourceName(go);
            counts.TryGetValue(key, out int count);
            counts[key] = count + 1;
        }

        var sorted = new List<KeyValuePair<string, int>>(counts);
        sorted.Sort((a, b) => b.Value.CompareTo(a.Value));

        string message = $"구역 안 소품 {targets.Count}개에 충돌체가 없습니다. 메시 충돌체를 붙일까요?\n";
        for (int i = 0; i < sorted.Count && i < PreviewNameCount; i++)
            message += $"\n  {sorted[i].Key} x{sorted[i].Value}";

        if (sorted.Count > PreviewNameCount)
            message += $"\n  … 외 {sorted.Count - PreviewNameCount}종";

        return message + "\n\nCtrl+Z로 되돌릴 수 있습니다.";
    }

    private static string GetSourceName(GameObject go)
    {
        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(go);
        return source != null ? source.name : go.name;
    }
}
