using UnityEditor;
using UnityEngine;

// 타이틀의 불길 효과음을 연결하는 에디터 전용 도구
public static class TitleBurnSoundSetup
{
    private const string ClipPath = "Assets/06.Sounds/UI/SFX/SFX_UI_ScreenBurn_01.wav";
    private const string CueFolder = "Assets/06.Sounds/UI/Cues";
    private const string CuePath = CueFolder + "/Cue_UI_ScreenBurn.asset";
    private const string TitlePrefabPath = "Assets/03.Prefabs/UI/Title/HUD_Title.prefab";
    private const string BurnSoundField = "_burnSound";

    private const float CueVolume = 0.7f;
    private const int CuePriority = 64;
    private const int CueMaxInstances = 2;
    private const float CueCooldown = 0.5f;
    private const float ClipQuality = 0.7f;

    [MenuItem("Tools/HUD/타이틀 불길 효과음 연결")]
    private static void Run()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogWarning($"[TitleBurnSoundSetup] {ClipPath}가 없습니다.");
            return;
        }

        ConfigureImport(ClipPath);
        clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);

        SoundCue cue = CreateCue(clip);
        AssignToTitle(cue);
        AssetDatabase.SaveAssets();

        Selection.activeObject = cue;
        Debug.Log("[TitleBurnSoundSetup] 타이틀 불길 효과음을 연결했습니다.", cue);
    }

    private static SoundCue CreateCue(AudioClip clip)
    {
        SoundCue cue = AssetDatabase.LoadAssetAtPath<SoundCue>(CuePath);
        bool isNew = cue == null;
        if (isNew)
        {
            cue = ScriptableObject.CreateInstance<SoundCue>();
            AssetDatabase.CreateAsset(cue, CuePath);
        }

        var serialized = new SerializedObject(cue);
        SerializedProperty clips = serialized.FindProperty("_clips");
        clips.arraySize = 1;
        clips.GetArrayElementAtIndex(0).objectReferenceValue = clip;

        if (isNew)
        {
            serialized.FindProperty("_category").enumValueIndex = (int)SoundCategory.UI;
            serialized.FindProperty("_volume").floatValue = CueVolume;
            serialized.FindProperty("_pitchRange").vector2Value = Vector2.one;
            serialized.FindProperty("_spatialBlend").floatValue = 0f;
            serialized.FindProperty("_priority").intValue = CuePriority;
            serialized.FindProperty("_maxInstances").intValue = CueMaxInstances;
            serialized.FindProperty("_cooldown").floatValue = CueCooldown;
            serialized.FindProperty("_loop").boolValue = false;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cue);
        return cue;
    }

    // 타이틀 프리팹의 화면 전환과 배경 불길에 같은 소리를 넣는다
    private static void AssignToTitle(SoundCue cue)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(TitlePrefabPath);
        if (root == null)
        {
            Debug.LogWarning($"[TitleBurnSoundSetup] {TitlePrefabPath}가 없습니다.");
            return;
        }

        int count = 0;
        foreach (UI_ScreenBurn burn in root.GetComponentsInChildren<UI_ScreenBurn>(true))
            count += Assign(burn, cue);

        foreach (UI_TitleBackground background in root.GetComponentsInChildren<UI_TitleBackground>(true))
            count += Assign(background, cue);

        PrefabUtility.SaveAsPrefabAsset(root, TitlePrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"[TitleBurnSoundSetup] HUD_Title에 {count}곳 연결했습니다.");
    }

    private static int Assign(Component target, SoundCue cue)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(BurnSoundField);
        if (property == null)
            return 0;

        property.objectReferenceValue = cue;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return 1;
    }

    private static void ConfigureImport(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
            return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = ClipQuality;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }
}
