using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 엘리트 공격 데이터(EliteAttackData) 폴더를 지켜보다가, 에셋이 추가·삭제·이동되면 엘리트 프리팹의 공격 목록(EliteAttack._attacks)을 다시 채운다.
// Tools > Elite > 공격 데이터 목록 새로고침 으로 직접 실행할 수도 있다.
// - 폴더 안 에셋을 파일 이름 순으로 넣는다. 이름 앞에 Attack01_, Attack02_ 처럼 두 자리 번호를 붙여 순서를 정한다.
// - 03.Prefabs 아래에서 루트에 EliteAttack 이 있는 프리팹만 고친다. 목록이 이미 같으면 저장하지 않는다.
public class EliteAttackDataCollector : AssetPostprocessor
{
    public const string AttackFolder = "Assets/11.ScriptableObjects/Elite/Attack";
    private const string PrefabFolder = "Assets/03.Prefabs";
    private const string AttacksProperty = "_attacks";

    private static bool _refreshQueued;

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths
    )
    {
        bool changed = IsInAttackFolder(importedAssets)
            || IsInAttackFolder(deletedAssets)
            || IsInAttackFolder(movedAssets)
            || IsInAttackFolder(movedFromAssetPaths);

        if (!changed || _refreshQueued)
            return;

        // 임포트 도중에는 프리팹을 저장하지 않고, 임포트가 끝난 뒤 한 번만 갱신한다.
        _refreshQueued = true;
        EditorApplication.delayCall += () =>
        {
            _refreshQueued = false;
            RefreshAll();
        };
    }

    [MenuItem("Tools/Elite/공격 데이터 목록 새로고침")]
    public static void RefreshAll()
    {
        EliteAttackData[] attacks = LoadAttacks();
        int updated = 0;

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null || !prefab.TryGetComponent(out EliteAttack eliteAttack))
                continue;

            var serialized = new SerializedObject(eliteAttack);
            SerializedProperty list = serialized.FindProperty(AttacksProperty);
            if (IsSame(list, attacks))
                continue;

            list.arraySize = attacks.Length;
            for (int i = 0; i < attacks.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = attacks[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SavePrefabAsset(prefab);
            updated++;
        }

        if (updated > 0)
        {
            Debug.Log($"[EliteAttackDataCollector] 엘리트 프리팹 {updated}개의 공격 목록을 갱신했습니다. (공격 {attacks.Length}개)");
        }
    }

    // 폴더 안 EliteAttackData 를 파일 경로 순으로 모은다.
    private static EliteAttackData[] LoadAttacks()
    {
        var paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:EliteAttackData", new[] { AttackFolder }))
        {
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        }

        paths.Sort(string.CompareOrdinal);

        var attacks = new List<EliteAttackData>(paths.Count);
        foreach (string path in paths)
        {
            EliteAttackData attack = AssetDatabase.LoadAssetAtPath<EliteAttackData>(path);
            if (attack != null)
            {
                attacks.Add(attack);
            }
        }

        return attacks.ToArray();
    }

    private static bool IsSame(SerializedProperty list, EliteAttackData[] attacks)
    {
        if (list.arraySize != attacks.Length)
            return false;

        for (int i = 0; i < attacks.Length; i++)
        {
            if (list.GetArrayElementAtIndex(i).objectReferenceValue != attacks[i])
                return false;
        }

        return true;
    }

    private static bool IsInAttackFolder(string[] paths)
    {
        foreach (string path in paths)
        {
            if (path.StartsWith(AttackFolder + "/", StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
