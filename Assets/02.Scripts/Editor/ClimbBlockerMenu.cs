using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 오르기 방지 벽: 직접 고른 오브젝트에만 보이지 않는 높은 상자(ClimbBlocker)를 자식으로 단다.
// 플레이어가 장작더미·식탁 같은 소품 위로 올라가, 적이 닿지 못하는 자리(무적 자리)가 생기지 않게 한다.
// - 하이어라키에서 오브젝트를 고르고 Tools > Map > 오르기 방지 벽 > 선택한 것에 달기 (하이어라키 우클릭 GameObject 메뉴에도 있다)
// - 상자는 오브젝트 모양 범위와 같은 바닥 넓이로, 바닥에서 2.5m 솟는다. 다시 달면 예전 상자를 지우고 새로 만든다
// - Barrier 레이어라 플레이어·적과만 부딪히고, 길찾기 굽기(ZoneNavMeshBaker)에서 빠지므로 NavMesh는 그대로다
// - 부서지는 소품(BreakableProp)이면 부서질 때 자식 충돌체가 함께 꺼지므로 상자도 사라진다
public static class ClimbBlockerMenu
{
    private const string BlockerName = "ClimbBlocker";
    private const float BlockerHeight = 2.5f;
    private const string MenuRoot = "Tools/Map/오르기 방지 벽/";
    private const string ContextRoot = "GameObject/오르기 방지 벽/";

    [MenuItem(MenuRoot + "선택한 것에 달기")]
    [MenuItem(ContextRoot + "선택한 것에 달기", false, 49)]
    private static void AddToSelection()
    {
        int count = 0;
        foreach (GameObject go in GetSelectedRoots())
        {
            RemoveBlockers(go);
            if (AddBlocker(go))
                count++;
            else
                Debug.LogWarning($"[오르기 방지 벽] {go.name}: 메시가 없어 크기를 잴 수 없습니다.", go);
        }

        Debug.Log($"[오르기 방지 벽] {count}개 오브젝트에 달았습니다. 씬을 저장하세요.");
    }

    [MenuItem(MenuRoot + "선택한 것에서 떼기")]
    [MenuItem(ContextRoot + "선택한 것에서 떼기", false, 50)]
    private static void RemoveFromSelection()
    {
        int count = 0;
        foreach (GameObject go in GetSelectedRoots())
            count += RemoveBlockers(go);

        Debug.Log($"[오르기 방지 벽] {count}개를 뗐습니다.");
    }

    [MenuItem(MenuRoot + "선택한 것에 달기", true)]
    [MenuItem(MenuRoot + "선택한 것에서 떼기", true)]
    [MenuItem(ContextRoot + "선택한 것에 달기", true)]
    [MenuItem(ContextRoot + "선택한 것에서 떼기", true)]
    private static bool HasSelection()
    {
        return Selection.gameObjects.Length > 0;
    }

    // 고른 오브젝트들 (상자 자체를 골랐으면 그 부모, 우클릭 메뉴가 오브젝트마다 불려도 한 번만 처리되게 중복 제거)
    private static List<GameObject> GetSelectedRoots()
    {
        var result = new List<GameObject>();
        foreach (GameObject go in Selection.gameObjects)
        {
            GameObject target = go;
            if (go.name == BlockerName && go.transform.parent != null)
                target = go.transform.parent.gameObject;

            if (!result.Contains(target))
                result.Add(target);
        }

        return result;
    }

    private static bool AddBlocker(GameObject go)
    {
        if (!TryGetLocalBounds(go, out Bounds bounds))
            return false;

        var blocker = new GameObject(BlockerName);
        Undo.RegisterCreatedObjectUndo(blocker, "Add Climb Blocker");
        blocker.transform.SetParent(go.transform, false);
        blocker.layer = Layers.Barrier;
        GameObjectUtility.SetStaticEditorFlags(blocker, 0);

        float scaleY = Mathf.Max(Mathf.Abs(go.transform.lossyScale.y), 0.0001f);
        float localHeight = Mathf.Max(bounds.size.y, BlockerHeight / scaleY);

        BoxCollider box = blocker.AddComponent<BoxCollider>();
        box.center = new Vector3(bounds.center.x, bounds.min.y + localHeight * 0.5f, bounds.center.z);
        box.size = new Vector3(bounds.size.x, localHeight, bounds.size.z);
        return true;
    }

    private static int RemoveBlockers(GameObject go)
    {
        var blockers = new List<GameObject>();
        foreach (Transform child in go.transform)
        {
            if (child.name == BlockerName)
                blockers.Add(child.gameObject);
        }

        foreach (GameObject blocker in blockers)
            Undo.DestroyObjectImmediate(blocker);

        return blockers.Count;
    }

    // 오브젝트 기준(로컬) 모양 범위. LOD가 있으면 LOD0 메시만 잰다
    private static bool TryGetLocalBounds(GameObject root, out Bounds bounds)
    {
        bounds = default;
        bool hasBounds = false;
        Matrix4x4 toRoot = root.transform.worldToLocalMatrix;

        foreach (MeshFilter filter in GetMeshFilters(root))
        {
            if (filter.sharedMesh == null || filter.name == BlockerName)
                continue;

            Bounds meshBounds = filter.sharedMesh.bounds;
            Matrix4x4 toLocal = toRoot * filter.transform.localToWorldMatrix;
            Vector3 min = meshBounds.min;
            Vector3 max = meshBounds.max;

            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y,
                    (i & 4) == 0 ? min.z : max.z);
                Vector3 point = toLocal.MultiplyPoint3x4(corner);

                if (!hasBounds)
                {
                    bounds = new Bounds(point, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(point);
                }
            }
        }

        return hasBounds;
    }

    private static List<MeshFilter> GetMeshFilters(GameObject root)
    {
        var filters = new List<MeshFilter>();
        LODGroup lodGroup = root.GetComponentInChildren<LODGroup>(true);
        if (lodGroup != null && lodGroup.lodCount > 0)
        {
            foreach (Renderer renderer in lodGroup.GetLODs()[0].renderers)
            {
                if (renderer != null && renderer.TryGetComponent(out MeshFilter filter))
                    filters.Add(filter);
            }

            if (filters.Count > 0)
                return filters;
        }

        filters.AddRange(root.GetComponentsInChildren<MeshFilter>(true));
        return filters;
    }
}
