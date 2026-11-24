using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 지금 열린 씬(테스트 씬)에 보스 첫 등장 연출 리그(보스 담당의 BossIntroRig 프리팹)를 놓는 에디터 전용 도구.
// 메뉴: Tools/Stage/보스 등장 연출 배치
// 위치는 보스 담당 테스트 씬(BossInGameTestScene)과 같은 교회 앞 자리다. 이미 씬에 있으면 새로 놓지 않고 그것을 고른다.
// 리그 프리팹은 고치지 않는다. Stage_Melkidu로 복사할 때도 그대로 따라간다.
public static class BossIntroPlacer
{
    private const string RigPrefabPath = "Assets/03.Prefabs/Boss/BossIntroRig.prefab";
    private static readonly Vector3 RigPosition = new Vector3(-100.0055f, 77.04f, -996.4033f);

    [MenuItem("Tools/Stage/보스 등장 연출 배치")]
    private static void Run()
    {
        BossIntroCinematic existing = Object.FindAnyObjectByType<BossIntroCinematic>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            Debug.Log("[BossIntroPlacer] 씬에 보스 등장 연출이 이미 있습니다.", existing);
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"[BossIntroPlacer] {RigPrefabPath}가 없습니다.");
            return;
        }

        var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        rig.transform.SetPositionAndRotation(RigPosition, Quaternion.identity);
        Undo.RegisterCreatedObjectUndo(rig, "Boss Intro Rig");
        EditorSceneManager.MarkSceneDirty(rig.scene);
        Selection.activeGameObject = rig;
        Debug.Log("[BossIntroPlacer] 보스 등장 연출을 교회 앞에 놓았습니다. 씬을 저장하세요.", rig);
    }
}
