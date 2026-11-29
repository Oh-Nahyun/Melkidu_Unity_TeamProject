using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 지금 열린 씬에 구역 밖 적 되돌리기(ZoneEnemyLeash)를 붙이는 에디터 전용 도구.
public static class ZoneEnemyLeashSetup
{
    private const string ObjectName = "ZoneEnemyLeash";

    [MenuItem("Tools/Stage/구역 밖 적 되돌리기 연결")]
    private static void Run()
    {
        ZoneEnemyLeash leash = Object.FindAnyObjectByType<ZoneEnemyLeash>(FindObjectsInactive.Include);
        if (leash == null)
        {
            var go = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Zone Enemy Leash Setup");
            leash = go.AddComponent<ZoneEnemyLeash>();
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log("[ZoneEnemyLeashSetup] 구역 밖 적 되돌리기를 씬에 붙였습니다. 씬을 저장하세요.", leash);
        }

        Selection.activeGameObject = leash.gameObject;
    }
}
