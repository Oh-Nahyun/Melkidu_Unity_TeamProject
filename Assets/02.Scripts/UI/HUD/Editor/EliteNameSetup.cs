using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 엘리트 이름을 열린 씬의 엘리트 체력 바(UI_EliteBarBinder)와 HUD 테스트 프리팹(UI_HudDummyTester)에 넣는 에디터 전용 도구
public static class EliteNameSetup
{
    private const string EliteName = "죄악의 수확자";
    private const string TestRigPrefabPath = "Assets/03.Prefabs/UI/HUD/HUD_TestRig.prefab";

    [MenuItem("Tools/HUD/엘리트 이름 바꾸기")]
    private static void Run()
    {
        int sceneCount = 0;
        foreach (UI_EliteBarBinder binder in Object.FindObjectsByType<UI_EliteBarBinder>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (SetName(binder, "_displayName"))
                EditorSceneManager.MarkSceneDirty(binder.gameObject.scene);

            sceneCount++;
        }

        int prefabCount = 0;
        GameObject root = PrefabUtility.LoadPrefabContents(TestRigPrefabPath);
        if (root != null)
        {
            foreach (UI_HudDummyTester tester in root.GetComponentsInChildren<UI_HudDummyTester>(true))
            {
                SetName(tester, "_eliteDisplayName");
                prefabCount++;
            }

            PrefabUtility.SaveAsPrefabAsset(root, TestRigPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        Debug.Log($"[EliteNameSetup] 엘리트 이름을 '{EliteName}'(으)로 바꿨습니다. 열린 씬 {sceneCount}곳, 테스트 프리팹 {prefabCount}곳 (씬은 직접 저장하세요).");
    }

    // 값이 바뀌었으면 true
    private static bool SetName(Component target, string field)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null || property.stringValue == EliteName)
            return false;

        property.stringValue = EliteName;
        serialized.ApplyModifiedProperties();
        return true;
    }
}
