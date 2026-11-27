using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools → Map → LOD 높이 점검.
// 울타리 등이 거리에 따라 바닥에 쑥 들어가 보였다 제대로 보였다 하는 문제를 찾는다.
// 거리에 따라 바뀌는 LOD 단계(LOD0, LOD1, LOD2 …) 중 어느 단계의 메시만 위아래로 어긋나 있으면 그렇게 보인다.
// - 점검: 지금 씬의 LODGroup을 원본 프리팹별로 묶어, 단계별 높이(LOD0 기준)를 Console에 적고 해당 오브젝트를 선택한다.
//   LOD1 높이에서 Threshold 이상 벗어난 단계가 있으면 어긋난 것으로 본다 (멀리서 보이는 LOD1이 지면에 맞게 놓여 있다)
// - 맞추기: 점검에서 찾은 씬 오브젝트마다, 어긋난 단계(가까이서 보이는 LOD0 등)를 LOD1에 맞춘다 (원본 프리팹은 건드리지 않는다).
//   씬에서 LOD1 자식만 옮겨 지면에 맞춰 둔 경우가 있어(예: SM_WoodenRailing_a426 (1)), 같은 부모 아래 있으면 LOD1의 위치 · 회전 · 크기를 그대로 복사하고,
//   부모가 다르면 높이 차이만큼 위아래로 옮긴다. Ctrl+Z로 되돌릴 수 있다
// 빈 LOD 칸: 씬에서 어느 단계의 렌더러 칸을 비워 둔 경우가 있다(예: SM_WoodenRailing_c127의 LOD1). 그 단계 메시는 LOD 관리 밖에서 늘 그려지고,
//   점검에서도 높이를 잴 수 없다. 점검은 이런 오브젝트도 찾아 적고, 맞추기는 이름이 "_LOD숫자"로 끝나는 자식 렌더러를 그 칸에 다시 넣은 뒤 높이를 맞춘다.
//   기준 단계(LOD1)를 잴 수 없으면 그 다음 단계(LOD2 …)를 기준으로 쓴다
// 점검 결과가 없으면 LOD 문제가 아니다. 이때는 지형(Terrain)을 의심한다: 지형은 멀수록 단순하게 그려(Pixel Error) 높이가 달라 보인다.
public static class LodHeightCheck
{
    private const string MenuRoot = "Tools/Map/LOD 높이 점검/";

    // 이보다 크게 어긋난 단계만 문제로 본다 (m). 단순화로 생기는 작은 차이는 넘긴다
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

    // LOD 단계별 높이(위아래 끝의 평균, LODGroup 기준 m)를 LOD0과의 차이로 돌려준다. 잴 수 없는 단계(빈 칸)는 NaN. LOD0을 못 재면 null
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

    // 기준 높이 = LOD1 (멀리서 보이는 단계. 지면에 맞게 놓여 있다). LOD1을 잴 수 없으면 그 다음 잴 수 있는 단계.
    // 여기서 Threshold 넘게 벗어난 단계가 있으면 true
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

    // 어긋난 단계의 렌더러를 LOD1에 맞춘다. 같은 부모 아래면 LOD1의 자리를 그대로 복사하고, 아니면 높이 차이만큼 옮긴다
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
