using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools → Stage → 테스트 씬을 Stage_Melkidu로 복사.
// 테스트 씬(Real_Test_Map)을 그대로 Stage_Melkidu에 덮어쓰고, 실제 플레이처럼 돌려 보도록 테스트용 내용을 걷어낸다.
// - 씬 파일만 덮어쓴다. Stage_Melkidu의 GUID(.meta)는 그대로라 빌드 설정 등의 참조가 끊기지 않는다
// - 테스트 스크립트: 02.Scripts/Test · PlayerTest 폴더의 스크립트와 이름이 Tester로 끝나는 스크립트
//   혼자 붙은 오브젝트(FlowTester 등)는 지우고, 프리팹 안에 붙은 것(HUD_TestRig의 UI_HudDummyTester 등)은 끈다
// - 테스트 표시 끄기: 이름이 정해진 bool 칸(_showDebugGui · _useTestKeys · _logEvents)을 가진 스크립트는 모두 끈다
//   (BattleZone · AttackManager 진행 표시, StageClearSequence 테스트 키, GameFeelBinder 로그 등)
// - 복사본 프리팹(SJY 폴더의 *_Stage)을 03.Prefabs 원본으로 바꾼다. 씬에서 바꾼 값(위치 등)과 다른 오브젝트의 참조는 유지한다
// - NavMesh 데이터는 Stage_Melkidu 폴더로 복사해 따로 쓴다 (다시 구워도 테스트 씬과 섞이지 않게)
// 테스트 씬을 고친 뒤 다시 실행하면 처음부터 다시 복사한다.
public static class StageSceneCopier
{
    private const string MenuPath = "Tools/Stage/테스트 씬을 Stage_Melkidu로 복사";
    private const string SourceScenePath = "Assets/01.Scenes/Test/SJY/Real_Test_Map.unity";
    private const string TargetScenePath = "Assets/01.Scenes/Test/SJY/Stage_Melkidu.unity";

    // 테스트 스크립트로 보는 폴더와 이름
    private static readonly string[] TestScriptFolders = { "Assets/02.Scripts/Test/", "Assets/02.Scripts/PlayerTest/" };
    private const string TesterSuffix = "Tester";

    // 끄면 테스트 표시·키·로그가 사라지는 bool 칸 이름
    private static readonly string[] TestToggleFields = { "_showDebugGui", "_useTestKeys", "_logEvents" };

    // 복사본 프리팹 → 원본 프리팹
    private static readonly Dictionary<string, string> PrefabMap = new Dictionary<string, string>
    {
        { "Assets/01.Scenes/Test/SJY/Player_Stage.prefab", "Assets/03.Prefabs/Player/Player.prefab" },
        { "Assets/01.Scenes/Test/SJY/MonsterPool_Stage.prefab", "Assets/03.Prefabs/NormalMonster/MonsterPool.prefab" },
        { "Assets/01.Scenes/Test/SJY/NormalMonster_Stage.prefab", "Assets/03.Prefabs/NormalMonster/NormalMonster.prefab" },
        { "Assets/01.Scenes/Test/SJY/DarkAngel_Stage.prefab", "Assets/03.Prefabs/Boss/DarkAngel.prefab" },
    };

    [MenuItem(MenuPath)]
    private static void Run()
    {
        bool confirmed = EditorUtility.DisplayDialog(
            "테스트 씬을 Stage_Melkidu로 복사",
            "Stage_Melkidu의 지금 내용은 지워지고 Real_Test_Map 내용으로 바뀝니다.\n" +
            "테스트 스크립트는 지우거나 끄고, 복사본 프리팹은 원본으로 바꿉니다.\n\n계속할까요?",
            "복사",
            "취소");
        if (!confirmed || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (!File.Exists(SourceScenePath))
        {
            EditorUtility.DisplayDialog("테스트 씬 복사", $"{SourceScenePath}가 없습니다.", "확인");
            return;
        }

        // 씬 파일 내용만 덮어쓴다 (.meta는 그대로라 GUID 유지)
        File.Copy(SourceScenePath, TargetScenePath, true);
        AssetDatabase.ImportAsset(TargetScenePath, ImportAssetOptions.ForceUpdate);

        Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
        var report = new List<string>();

        RemoveTestScripts(scene, report);
        TurnOffTestDisplays(scene, report);
        ReplaceStagePrefabs(scene, report);
        RemapStagePrefabReferences(scene, report);
        CopyNavMeshData(scene, report);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string summary = string.Join("\n", report);
        Debug.Log($"[StageSceneCopier] Real_Test_Map → Stage_Melkidu 복사 완료\n{summary}");
        EditorUtility.DisplayDialog("테스트 씬 복사", $"Stage_Melkidu로 복사했습니다.\n\n{summary}", "확인");
    }

    // ---------------- 테스트 스크립트 ----------------

    private static void RemoveTestScripts(Scene scene, List<string> report)
    {
        var testScripts = new List<MonoBehaviour>();
        foreach (MonoBehaviour behaviour in GetSceneBehaviours(scene))
        {
            if (IsTestScript(behaviour))
                testScripts.Add(behaviour);
        }

        foreach (MonoBehaviour behaviour in testScripts)
        {
            if (behaviour == null)
                continue;

            GameObject owner = behaviour.gameObject;
            string label = $"{owner.name} ({behaviour.GetType().Name})";

            // 프리팹 안에 붙은 것은 지우지 않고 끈다 (프리팹 원본은 건드리지 않는다)
            if (PrefabUtility.IsPartOfPrefabInstance(behaviour))
            {
                behaviour.enabled = false;
                report.Add($"테스트 스크립트 끔: {label}");
                continue;
            }

            // 테스트 스크립트만 붙은 오브젝트는 통째로 지운다
            if (IsOnlyTestObject(owner))
            {
                report.Add($"테스트 오브젝트 지움: {owner.name}");
                Object.DestroyImmediate(owner);
                continue;
            }

            report.Add($"테스트 스크립트 지움: {label}");
            Object.DestroyImmediate(behaviour);
        }
    }

    private static bool IsTestScript(MonoBehaviour behaviour)
    {
        if (behaviour.GetType().Name.EndsWith(TesterSuffix))
            return true;

        var script = MonoScript.FromMonoBehaviour(behaviour);
        string path = script != null ? AssetDatabase.GetAssetPath(script) : string.Empty;
        foreach (string folder in TestScriptFolders)
        {
            if (path.StartsWith(folder))
                return true;
        }

        return false;
    }

    private static bool IsOnlyTestObject(GameObject owner)
    {
        if (owner.transform.childCount > 0)
            return false;

        foreach (Component component in owner.GetComponents<Component>())
        {
            if (component is Transform)
                continue;

            if (component is not MonoBehaviour behaviour || !IsTestScript(behaviour))
                return false;
        }

        return true;
    }

    // ---------------- 테스트 표시 ----------------

    private static void TurnOffTestDisplays(Scene scene, List<string> report)
    {
        var turnedOff = new List<string>();
        foreach (MonoBehaviour behaviour in GetSceneBehaviours(scene))
        {
            foreach (string field in TestToggleFields)
            {
                if (SetBool(behaviour, field, false) > 0)
                    turnedOff.Add($"{behaviour.gameObject.name}.{behaviour.GetType().Name}.{field}");
            }
        }

        report.Add($"테스트 표시·키·로그 끔: {turnedOff.Count}곳");
        foreach (string item in turnedOff)
            report.Add($"  - {item}");
    }

    private static int SetBool(Object target, string propertyName, bool value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);
        if (property == null || property.propertyType != SerializedPropertyType.Boolean || property.boolValue == value)
            return 0;

        property.boolValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return 1;
    }

    // ---------------- 복사본 프리팹 → 원본 ----------------

    // 씬에 놓인 복사본 프리팹(Player_Stage 등)을 원본으로 바꾼다. 이름·계층이 같은 오브젝트끼리 짝지어 씬 수정값과 참조를 유지한다
    private static void ReplaceStagePrefabs(Scene scene, List<string> report)
    {
        var instances = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(child.gameObject))
                    instances.Add(child.gameObject);
            }
        }

        var settings = new PrefabReplacingSettings
        {
            changeRootNameToAssetName = true,
            objectMatchMode = ObjectMatchMode.ByHierarchy,
            prefabOverridesOptions = PrefabOverridesOptions.KeepAllPossibleOverrides,
        };

        foreach (GameObject instance in instances)
        {
            string sourcePath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance);
            if (!PrefabMap.TryGetValue(sourcePath, out string originalPath))
                continue;

            GameObject original = AssetDatabase.LoadAssetAtPath<GameObject>(originalPath);
            if (original == null)
            {
                report.Add($"원본 프리팹 없음: {originalPath}");
                continue;
            }

            string oldName = instance.name;
            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(instance, original, settings, InteractionMode.AutomatedAction);
            report.Add($"프리팹 교체: {oldName} → {original.name}");
        }
    }

    // 스크립트가 복사본 프리팹 에셋을 가리키면(BattleZone의 보스 프리팹 등) 원본의 같은 오브젝트·컴포넌트로 바꾼다
    private static void RemapStagePrefabReferences(Scene scene, List<string> report)
    {
        int count = 0;
        foreach (MonoBehaviour behaviour in GetSceneBehaviours(scene))
        {
            var serialized = new SerializedObject(behaviour);
            SerializedProperty property = serialized.GetIterator();
            bool changed = false;

            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null)
                    continue;

                Object mapped = MapToOriginal(property.objectReferenceValue);
                if (mapped == null)
                    continue;

                property.objectReferenceValue = mapped;
                changed = true;
                count++;
            }

            if (changed)
                serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        report.Add($"복사본 프리팹 참조를 원본으로: {count}곳");
    }

    private static Object MapToOriginal(Object reference)
    {
        string path = AssetDatabase.GetAssetPath(reference);
        if (string.IsNullOrEmpty(path) || !PrefabMap.TryGetValue(path, out string originalPath))
            return null;

        GameObject original = AssetDatabase.LoadAssetAtPath<GameObject>(originalPath);
        if (original == null)
            return null;

        GameObject source = reference is Component component ? component.gameObject : reference as GameObject;
        if (source == null)
            return null;

        string relativePath = AnimationUtility.CalculateTransformPath(source.transform, source.transform.root);
        Transform target = string.IsNullOrEmpty(relativePath) ? original.transform : original.transform.Find(relativePath);
        if (target == null)
            return null;

        if (reference is Component sourceComponent)
            return target.GetComponent(sourceComponent.GetType());

        return target.gameObject;
    }

    // ---------------- NavMesh ----------------

    // 테스트 씬 폴더의 NavMesh 데이터를 Stage_Melkidu 폴더로 복사해 연결한다 (ZoneNavMeshBaker가 저장하는 위치와 같다)
    private static void CopyNavMeshData(Scene scene, List<string> report)
    {
        string sceneDirectory = Path.GetDirectoryName(scene.path)?.Replace('\\', '/');
        string folder = $"{sceneDirectory}/{scene.name}";

        foreach (NavMeshSurface surface in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (surface.gameObject.scene != scene || surface.navMeshData == null)
                continue;

            string sourcePath = AssetDatabase.GetAssetPath(surface.navMeshData);
            if (string.IsNullOrEmpty(sourcePath) || sourcePath.StartsWith(folder + "/"))
                continue;

            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(sceneDirectory, scene.name);

            string targetPath = $"{folder}/{Path.GetFileName(sourcePath)}";
            AssetDatabase.DeleteAsset(targetPath);
            if (!AssetDatabase.CopyAsset(sourcePath, targetPath))
            {
                report.Add($"NavMesh 복사 실패: {sourcePath}");
                continue;
            }

            var serialized = new SerializedObject(surface);
            serialized.FindProperty("m_NavMeshData").objectReferenceValue = AssetDatabase.LoadMainAssetAtPath(targetPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            report.Add($"NavMesh 데이터 복사: {targetPath}");
        }
    }

    // ---------------- 공통 ----------------

    private static List<MonoBehaviour> GetSceneBehaviours(Scene scene)
    {
        var behaviours = new List<MonoBehaviour>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour != null)
                    behaviours.Add(behaviour);
            }
        }

        return behaviours;
    }
}
