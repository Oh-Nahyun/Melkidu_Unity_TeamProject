using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 열린 씬에서 개발 중에 쓰던 복사본 프리팹을 원본 프리팹으로 바꾸는 에디터 전용 도구. 씬에서 바꾼 값(오버라이드)은 그대로 둔다
public static class StagePrefabSwapper
{
    // 복사본 경로와 바꿀 원본 경로
    private static readonly string[,] Pairs =
    {
        { "Assets/01.Scenes/Test/SJY/BossDeathCinematic_Stage.prefab", "Assets/03.Prefabs/Boss/BossDeathCinematic.prefab" },
    };

    [MenuItem("Tools/Stage/복사본 프리팹을 원본으로 교체")]
    private static void Run()
    {
        int count = 0;
        for (int i = 0; i < Pairs.GetLength(0); i++)
            count += Swap(Pairs[i, 0], Pairs[i, 1]);

        Debug.Log($"[StagePrefabSwapper] 원본으로 {count}개 바꿨습니다 (씬은 직접 저장하세요).");
    }

    private static int Swap(string copyPath, string originalPath)
    {
        GameObject copy = AssetDatabase.LoadAssetAtPath<GameObject>(copyPath);
        GameObject original = AssetDatabase.LoadAssetAtPath<GameObject>(originalPath);
        if (copy == null || original == null)
        {
            Debug.LogWarning($"[StagePrefabSwapper] {copyPath} 또는 {originalPath}가 없습니다.");
            return 0;
        }

        var settings = new PrefabReplacingSettings
        {
            changeRootNameToAssetName = false,
            objectMatchMode = ObjectMatchMode.ByHierarchy,
        };

        int count = 0;
        foreach (GameObject root in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!PrefabUtility.IsOutermostPrefabInstanceRoot(root))
                continue;

            if (PrefabUtility.GetCorrespondingObjectFromSource(root) != copy)
                continue;

            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(root, original, settings, InteractionMode.UserAction);
            EditorSceneManager.MarkSceneDirty(root.scene);
            count++;
        }

        return count;
    }
}
