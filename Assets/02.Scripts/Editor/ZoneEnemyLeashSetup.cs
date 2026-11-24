using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 지금 열린 씬에 구역 밖 적 되돌리기(ZoneEnemyLeash)를 붙이는 에디터 전용 도구.
// 메뉴: Tools/Stage/구역 밖 적 되돌리기 연결
// 이미 있으면 새로 만들지 않고 그것을 고른다. 게임 빌드에는 포함되지 않는다.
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
