using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Timeline;

// 지금 열린 씬에 연출 관리자와 엘리트 등장 연출을 연결하는 에디터 전용 도구.
// 메뉴: Tools/Stage/연출 관리자 + 엘리트 등장 연출 연결
// - "Cinematics" 오브젝트에 CinematicManager · EliteIntroDirector · EliteIntroCinematicTrigger를 붙인다 (이미 있으면 그것)
// - EliteIntroDirector에는 엘리트 담당이 만든 연출 리그 · Timeline 2개 · 연출용 잡몹 프리팹을 넣는다 (비어 있는 칸만)
// - 슬로모션 · 히트 스톱용 GameTimeController가 없으면 만든다
// - 씬의 구역(BattleZone)이 쓰는 웨이브 설정(StageWaveData)의 엘리트 등장 조건을 "남은 잡몹 0"으로 맞춘다 (잡몹을 모두 잡으면 엘리트가 나온다)
// 엘리트 담당 파일은 고치지 않는다. 게임 빌드에는 포함되지 않는다.
public static class CinematicSetup
{
    private const string ObjectName = "Cinematics";
    private const string RigPrefabPath = "Assets/03.Prefabs/Elite/Intro/EliteIntroRig.prefab";
    private const string LeapTimelinePath = "Assets/07.Animations/Elite/Intro/TL_EliteIntro_Leap.playable";
    private const string ShortTimelinePath = "Assets/07.Animations/Elite/Intro/TL_EliteIntro_Short.playable";
    private const string MobPrefabPath = "Assets/03.Prefabs/NormalMonster/NormalMonster.prefab";

    [MenuItem("Tools/Stage/연출 관리자 + 엘리트 등장 연출 연결")]
    private static void Run()
    {
        CinematicManager manager = Object.FindAnyObjectByType<CinematicManager>(FindObjectsInactive.Include);
        GameObject host = manager != null ? manager.gameObject : CreateHost();

        if (manager == null)
            manager = Undo.AddComponent<CinematicManager>(host);

        EliteIntroDirector director = Object.FindAnyObjectByType<EliteIntroDirector>(FindObjectsInactive.Include);
        if (director == null)
            director = Undo.AddComponent<EliteIntroDirector>(host);

        LinkDirector(director);

        if (Object.FindAnyObjectByType<EliteIntroCinematicTrigger>(FindObjectsInactive.Include) == null)
        {
            EliteIntroCinematicTrigger trigger = Undo.AddComponent<EliteIntroCinematicTrigger>(host);
            var serialized = new SerializedObject(trigger);
            serialized.FindProperty("_director").objectReferenceValue = director;
            serialized.ApplyModifiedProperties();
        }

        if (Object.FindAnyObjectByType<GameTimeController>(FindObjectsInactive.Include) == null)
            Undo.AddComponent<GameTimeController>(host);

        int changedWaves = SetEliteAfterAllMobs();

        EditorSceneManager.MarkSceneDirty(host.scene);
        Selection.activeGameObject = host;
        Debug.Log($"[CinematicSetup] 연출 관리자와 엘리트 등장 연출을 연결했습니다. 엘리트 등장 조건을 바꾼 웨이브 {changedWaves}개. 씬을 저장하세요.", host);
    }

    private static GameObject CreateHost()
    {
        var host = new GameObject(ObjectName);
        Undo.RegisterCreatedObjectUndo(host, "Cinematic Setup");
        return host;
    }

    // 비어 있는 칸만 채운다 (엘리트 담당이 인스펙터에서 바꾼 값은 지킨다)
    private static void LinkDirector(EliteIntroDirector director)
    {
        var serialized = new SerializedObject(director);
        SetIfEmpty(serialized, "_rigPrefab", AssetDatabase.LoadAssetAtPath<EliteIntroRig>(RigPrefabPath));
        SetIfEmpty(serialized, "_leapTimeline", AssetDatabase.LoadAssetAtPath<TimelineAsset>(LeapTimelinePath));
        SetIfEmpty(serialized, "_shortTimeline", AssetDatabase.LoadAssetAtPath<TimelineAsset>(ShortTimelinePath));
        SetIfEmpty(serialized, "_fallbackVictimPrefab", AssetDatabase.LoadAssetAtPath<NormalMonster>(MobPrefabPath));
        serialized.ApplyModifiedProperties();
    }

    private static void SetIfEmpty(SerializedObject serialized, string field, Object value)
    {
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
        {
            Debug.LogWarning($"[CinematicSetup] EliteIntroDirector.{field} 칸을 찾지 못했습니다.");
            return;
        }

        if (property.objectReferenceValue == null)
            property.objectReferenceValue = value;
    }

    // 씬의 구역이 쓰는 웨이브 설정에서, 엘리트가 나오는 웨이브의 등장 조건을 "남은 잡몹 0"으로 바꾼다
    private static int SetEliteAfterAllMobs()
    {
        int changed = 0;
        foreach (BattleZone zone in Object.FindObjectsByType<BattleZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Object waveData = new SerializedObject(zone).FindProperty("_waveData").objectReferenceValue;
            if (waveData == null)
                continue;

            var serialized = new SerializedObject(waveData);
            SerializedProperty waves = serialized.FindProperty("_waves");
            for (int i = 0; i < waves.arraySize; i++)
            {
                SerializedProperty elite = waves.GetArrayElementAtIndex(i).FindPropertyRelative("_elite");
                SerializedProperty trigger = elite.FindPropertyRelative("_remainingMobsToTrigger");
                if (!elite.FindPropertyRelative("_enabled").boolValue || trigger.intValue == 0)
                    continue;

                trigger.intValue = 0;
                changed++;
            }

            if (serialized.ApplyModifiedProperties())
                EditorUtility.SetDirty(waveData);
        }

        AssetDatabase.SaveAssets();
        return changed;
    }
}
