using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 엔딩 크레딧 프리팹에 불길 효과음(UI_CreditsBurnSound)을 붙이는 에디터 전용 도구.
// 크레딧 코드는 바꾸지 않고, 크레딧 컴포넌트에 연결된 점화 불꽃 · 로고 · 팀원 소개 항목을 읽어 지켜볼 그림으로 넣는다
public static class CreditsBurnSoundSetup
{
    private const string CreditsPrefabPath = "Assets/03.Prefabs/Credits/HUD_EndingCredits.prefab";
    private const string ScreenBurnCuePath = "Assets/06.Sounds/UI/Cues/Cue_UI_ScreenBurn.asset";
    private const string RollBurnCuePath = "Assets/06.Sounds/UI/Cues/Cue_UI_CreditsBurn.asset";

    // 팀원 소개 항목은 여러 번 나오므로 화면 전환 소리보다 작게 낸다
    private const float RollBurnVolume = 0.5f;

    // 항목 소리가 이어서 겹쳐도 끊기지 않게 동시에 낼 수 있는 수
    private const int RollBurnMaxInstances = 3;

    [MenuItem("Tools/HUD/엔딩 크레딧 불길 효과음 연결")]
    private static void Run()
    {
        SoundCue titleSound = AssetDatabase.LoadAssetAtPath<SoundCue>(ScreenBurnCuePath);
        if (titleSound == null)
        {
            Debug.LogWarning($"[CreditsBurnSoundSetup] {ScreenBurnCuePath}가 없습니다. Tools/HUD/타이틀 불길 효과음 연결을 먼저 실행하세요.");
            return;
        }

        SoundCue rollSound = CreateRollCue();
        GameObject root = PrefabUtility.LoadPrefabContents(CreditsPrefabPath);
        if (root == null)
        {
            Debug.LogWarning($"[CreditsBurnSoundSetup] {CreditsPrefabPath}가 없습니다.");
            return;
        }

        UI_EndingCredits credits = root.GetComponentInChildren<UI_EndingCredits>(true);
        if (credits == null)
        {
            Debug.LogWarning("[CreditsBurnSoundSetup] 프리팹에 UI_EndingCredits가 없습니다.");
            PrefabUtility.UnloadPrefabContents(root);
            return;
        }

        var targets = new List<UI_CreditsBurnSound.UI_BurnTarget>();
        AddTitleTarget(credits, titleSound, targets);
        int rollCount = AddRollTargets(credits, rollSound, targets);

        UI_CreditsBurnSound burnSound = credits.GetComponent<UI_CreditsBurnSound>();
        if (burnSound == null)
            burnSound = credits.gameObject.AddComponent<UI_CreditsBurnSound>();

        SetTargets(burnSound, targets);
        PrefabUtility.SaveAsPrefabAsset(root, CreditsPrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[CreditsBurnSoundSetup] 엔딩 크레딧에 불길 효과음을 연결했습니다. 점화 {targets.Count - rollCount}곳, 팀원 소개 {rollCount}곳.");
    }

    // 화면 전환 소리를 복사해 팀원 소개용으로 작게 만든다
    private static SoundCue CreateRollCue()
    {
        SoundCue cue = AssetDatabase.LoadAssetAtPath<SoundCue>(RollBurnCuePath);
        if (cue != null)
            return cue;

        AssetDatabase.CopyAsset(ScreenBurnCuePath, RollBurnCuePath);
        cue = AssetDatabase.LoadAssetAtPath<SoundCue>(RollBurnCuePath);
        var serialized = new SerializedObject(cue);
        serialized.FindProperty("_volume").floatValue = RollBurnVolume;
        serialized.FindProperty("_maxInstances").intValue = RollBurnMaxInstances;
        serialized.FindProperty("_cooldown").floatValue = 0f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cue);
        return cue;
    }

    // 첫 카드의 점화 불꽃(없으면 로고)
    private static void AddTitleTarget(UI_EndingCredits credits, SoundCue sound, List<UI_CreditsBurnSound.UI_BurnTarget> targets)
    {
        UI_CreditsTitleCard titleCard = GetReference<UI_CreditsTitleCard>(credits, "_titleCard");
        if (titleCard == null)
            return;

        Graphic graphic = GetReference<Graphic>(titleCard, "_flash");
        if (graphic == null)
            graphic = FindGraphic(GetReference<RectTransform>(titleCard, "_logo"));

        AddTarget(graphic, sound, targets);
    }

    private static int AddRollTargets(UI_EndingCredits credits, SoundCue sound, List<UI_CreditsBurnSound.UI_BurnTarget> targets)
    {
        int count = 0;
        SerializedProperty entries = new SerializedObject(credits).FindProperty("_rollEntries");
        for (int i = 0; i < entries.arraySize; i++)
        {
            var entry = entries.GetArrayElementAtIndex(i).objectReferenceValue as RectTransform;
            if (AddTarget(FindGraphic(entry), sound, targets))
                count++;
        }

        return count;
    }

    private static bool AddTarget(Graphic graphic, SoundCue sound, List<UI_CreditsBurnSound.UI_BurnTarget> targets)
    {
        if (graphic == null)
            return false;

        targets.Add(new UI_CreditsBurnSound.UI_BurnTarget { Graphic = graphic, Sound = sound });
        return true;
    }

    private static Graphic FindGraphic(RectTransform root)
    {
        return root != null ? root.GetComponentInChildren<Graphic>(true) : null;
    }

    private static T GetReference<T>(Object target, string field) where T : Object
    {
        SerializedProperty property = new SerializedObject(target).FindProperty(field);
        return property != null ? property.objectReferenceValue as T : null;
    }

    private static void SetTargets(UI_CreditsBurnSound burnSound, List<UI_CreditsBurnSound.UI_BurnTarget> targets)
    {
        var serialized = new SerializedObject(burnSound);
        SerializedProperty array = serialized.FindProperty("_targets");
        array.arraySize = targets.Count;
        for (int i = 0; i < targets.Count; i++)
        {
            SerializedProperty element = array.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("Graphic").objectReferenceValue = targets[i].Graphic;
            element.FindPropertyRelative("Sound").objectReferenceValue = targets[i].Sound;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
