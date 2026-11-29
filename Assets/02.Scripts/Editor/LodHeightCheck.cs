using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools → Map → LOD 높이 점검.
public static class LodHeightCheck
{
    private const string MenuRoot = "Tools/Map/LOD 높이 점검/";

    // 이보다 크게 어긋난 단계만 문제로 본다 (m)
    private const float Threshold = 0.05f;

    // 다른 단계를 맞출 기준 단계
    private const int ReferenceLod = 1;

    private sealed class Mismatch
    {
        public string PrefabPath;
        public readonly List<GameObject> Instances = new List<GameObject>();
        public float[] Offsets;
        public int EmptySlotCount;
    }

    [MenuItem(MenuRoot + "점검")]
    private static void Check()
    {
        Dictionary<string, Mismatch> mismatches = FindMismatches(out int groupCount);
        var selection = new List<Object>();
        var log = new StringBuilder();
        log.AppendLine($"[LOD 높이 점검] LODGroup {groupCount}개 중 LOD 높이가 어긋난 프리팹 {mismatches.Count}종");

        foreach (Mismatch mismatch in mismatches.Values)
        {
            log.Append($"- {mismatch.PrefabPath} (씬에 {mismatch.Instances.Count}개):");
            for (int i = 0; i < mismatch.Offsets.Length; i++)
            {
                if (float.IsNaN(mismatch.Offsets[i]))
                    log.Append($" LOD{i} (빈 칸)");
                else
                    log.Append($" LOD{i} {mismatch.Offsets[i]:+0.00;-0.00;0.00}m");
            }

            if (mismatch.EmptySlotCount > 0)
                log.Append($" · 빈 LOD 칸 {mismatch.EmptySlotCount}개");

            if (mismatch.Instances.Count <= 5)
            {
                foreach (GameObject instance in mismatch.Instances)
                    log.Append($" [{instance.name}]");
            }

            log.AppendLine();
            selection.AddRange(mismatch.Instances);
        }

        if (mismatches.Count == 0)
            log.AppendLine("LOD 문제가 아닙니다. 지형(Terrain) 설정의 Pixel Error를 1로 낮춰 멀리서도 박혀 보이면, 울타리가 실제 지면보다 낮게 놓인 것입니다.");
        else
            log.AppendLine("어긋난 오브젝트를 선택해 두었습니다. \"맞추기\"를 누르면 이 씬 오브젝트들의 LOD를 LOD1에 맞춥니다.");

        Debug.Log(log.ToString());
        Selection.objects = selection.ToArray();
    }

    [MenuItem(MenuRoot + "맞추기 (LOD1 기준, 씬 오브젝트)")]
    private static void Fix()
    {
        Undo.SetCurrentGroupName("LOD Height Fix");
        int undoGroup = Undo.GetCurrentGroup();
        int fixedCount = 0;

        foreach (Mismatch mismatch in FindMismatches(out int _).Values)
        {
            foreach (GameObject instance in mismatch.Instances)
            {
                LODGroup group = instance.GetComponent<LODGroup>();
                bool hasRepaired = RepairEmptySlots(group);
                bool hasAligned = FixGroup(group);
                if (hasRepaired || hasAligned)
                    fixedCount++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (fixedCount > 0)
            EditorSceneManager.MarkAllScenesDirty();

        Debug.Log($"[LOD 높이 점검] 씬 오브젝트 {fixedCount}개의 LOD를 LOD1에 맞췄습니다. 씬을 저장하고 다시 점검해 보세요.");
    }

    private static Dictionary<string, Mismatch> FindMismatches(out int groupCount)
    {
        var mismatches = new Dictionary<string, Mismatch>();
        LODGroup[] groups = Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        groupCount = groups.Length;

        foreach (LODGroup group in groups)
        {
            float[] offsets = MeasureOffsets(group);
            bool hasEmptySlot = CountEmptySlots(group) > 0;
            bool isShifted = offsets != null && TryGetReference(offsets, out float _, out int _);
            if (offsets == null || (!hasEmptySlot && !isShifted))
                continue;

            GameObject source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(group.gameObject);
            string path = source != null ? AssetDatabase.GetAssetPath(source) : group.gameObject.scene.path + "/" + group.name;
            if (!mismatches.TryGetValue(path, out Mismatch mismatch))
            {
                mismatch = new Mismatch { PrefabPath = path };
                mismatches.Add(path, mismatch);
            }

            mismatch.Instances.Add(group.gameObject);
            mismatch.Offsets = offsets;
            mismatch.EmptySlotCount += CountEmptySlots(group);
        }

        return mismatches;
    }

    // LOD 단계별 높이(위아래 끝의 평균, LODGroup 기준 m)를 LOD0과의 차이로 돌려준다
    private static float[] MeasureOffsets(LODGroup group)
    {
        LOD[] lods = group.GetLODs();
        if (lods.Length < 2 || !TryGetBounds(group.transform, lods[0], out Bounds baseBounds))
            return null;

        float[] offsets = new float[lods.Length];
        for (int i = 1; i < lods.Length; i++)
        {
            offsets[i] = TryGetBounds(group.transform, lods[i], out Bounds bounds)
                ? (bounds.min.y - baseBounds.min.y + bounds.max.y - baseBounds.max.y) * 0.5f
                : float.NaN;
        }

        return offsets;
    }

    // 기준 높이 = LOD1
    private static bool TryGetReference(float[] offsets, out float reference, out int referenceIndex)
    {
        reference = 0f;
        referenceIndex = -1;
        for (int i = ReferenceLod; i < offsets.Length; i++)
        {
            if (float.IsNaN(offsets[i]))
                continue;

            reference = offsets[i];
            referenceIndex = i;
            break;
        }

        if (referenceIndex < 0)
            return false;

        foreach (float offset in offsets)
        {
            if (!float.IsNaN(offset) && Mathf.Abs(offset - reference) > Threshold)
                return true;
        }

        return false;
    }

    // 렌더러가 하나도 없는 LOD 칸 수
    private static int CountEmptySlots(LODGroup group)
    {
        int count = 0;
        foreach (LOD lod in group.GetLODs())
        {
            if (FindRendererTransform(lod) == null)
                count++;
        }

        return count;
    }

    // 빈 LOD 칸에 이름이 "_LOD숫자"로 끝나는 자식 렌더러를 다시 넣는다
    private static bool RepairEmptySlots(LODGroup group)
    {
        if (group == null)
            return false;

        LOD[] lods = group.GetLODs();
        bool hasChanged = false;
        for (int i = 0; i < lods.Length; i++)
        {
            if (FindRendererTransform(lods[i]) != null)
                continue;

            Renderer found = FindLodRenderer(group, i);
            if (found == null)
            {
                Debug.LogWarning($"[LOD 높이 점검] {group.name}: LOD{i} 칸이 비어 있지만 이름이 _LOD{i}로 끝나는 자식을 찾지 못했습니다.", group);
                continue;
            }

            lods[i].renderers = new[] { found };
            hasChanged = true;
        }

        if (!hasChanged)
            return false;

        Undo.RecordObject(group, "LOD Height Fix");
        group.SetLODs(lods);
        PrefabUtility.RecordPrefabInstancePropertyModifications(group);
        return true;
    }

    private static Renderer FindLodRenderer(LODGroup group, int lodIndex)
    {
        string suffix = $"_LOD{lodIndex}";
        foreach (Renderer renderer in group.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.gameObject.name.EndsWith(suffix) && renderer.TryGetComponent(out MeshFilter _))
                return renderer;
        }

        return null;
    }

    // LOD 한 단계의 렌더러 메시 범위를 LODGroup 기준(로컬)으로 합친다
    private static bool TryGetBounds(Transform root, LOD lod, out Bounds bounds)
    {
        bounds = default;
        bool hasBounds = false;

        foreach (Renderer renderer in lod.renderers)
        {
            if (renderer == null || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                continue;

            Bounds meshBounds = filter.sharedMesh.bounds;
            Matrix4x4 toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3(
                    (corner & 1) == 0 ? meshBounds.min.x : meshBounds.max.x,
                    (corner & 2) == 0 ? meshBounds.min.y : meshBounds.max.y,
                    (corner & 4) == 0 ? meshBounds.min.z : meshBounds.max.z);
                Vector3 point = toRoot.MultiplyPoint3x4(local);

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

    // 어긋난 단계의 렌더러를 LOD1에 맞춘다
    private static bool FixGroup(LODGroup group)
    {
        float[] offsets = group != null ? MeasureOffsets(group) : null;
        if (offsets == null || !TryGetReference(offsets, out float reference, out int referenceIndex))
            return false;

        LOD[] lods = group.GetLODs();
        Transform referenceTransform = FindRendererTransform(lods[referenceIndex]);
        bool hasChanged = false;

        for (int i = 0; i < lods.Length; i++)
        {
            if (i == referenceIndex || float.IsNaN(offsets[i]))
                continue;

            float shiftUp = reference - offsets[i];
            if (Mathf.Abs(shiftUp) <= Threshold)
                continue;

            foreach (Renderer renderer in lods[i].renderers)
            {
                if (renderer == null || renderer.transform == group.transform || renderer.transform == referenceTransform)
                    continue;

                Transform target = renderer.transform;
                Undo.RecordObject(target, "LOD Height Fix");
                if (referenceTransform != null && target.parent == referenceTransform.parent)
                {
                    target.SetLocalPositionAndRotation(referenceTransform.localPosition, referenceTransform.localRotation);
                    target.localScale = referenceTransform.localScale;
                }
                else
                {
                    target.position += group.transform.TransformVector(Vector3.up * shiftUp);
                }

                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
                hasChanged = true;
            }
        }

        return hasChanged;
    }

    private static Transform FindRendererTransform(LOD lod)
    {
        foreach (Renderer renderer in lod.renderers)
        {
            if (renderer != null)
                return renderer.transform;
        }

        return null;
    }
}
