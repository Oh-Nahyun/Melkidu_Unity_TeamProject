using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 배경 음악과 UI 효과음 큐를 만들고 타이틀 · 엔딩 · 사망 화면 프리팹과 열린 씬의 배경 음악에 연결하는 에디터 전용 도구
public static class GameSoundSetup
{
    private const string BgmCueFolder = "Assets/06.Sounds/BGM/Cues";
    private const string UiCueFolder = "Assets/06.Sounds/UI/Cues";
    private const string ScreenBurnCuePath = UiCueFolder + "/Cue_UI_ScreenBurn.asset";

    private const string TitlePrefabPath = "Assets/03.Prefabs/UI/Title/HUD_Title.prefab";
    private const string EndingPrefabPath = "Assets/03.Prefabs/UI/Ending/HUD_EndingScreen.prefab";
    private const string DeathPrefabPath = "Assets/03.Prefabs/UI/Death/HUD_DeathScreen.prefab";

    private const float MusicVolume = 0.7f;
    private const float ClearMusicVolume = 0.8f;
    private const float UiVolume = 1f;
    private const int MusicPriority = 0;
    private const int UiPriority = 64;
    private const float UiCooldown = 0.5f;
    private const float ClipQuality = 0.7f;

    [MenuItem("Tools/HUD/게임 사운드 연결")]
    private static void Run()
    {
        SoundCue title = CreateCue("Assets/06.Sounds/BGM/BGM_Main_Title_Melkidu.wav", BgmCueFolder + "/Cue_BGM_Title.asset", SoundCategory.BGM, MusicVolume, true);
        SoundCue combat = CreateCue("Assets/06.Sounds/BGM/BGM_Normal_Monster_Combat.wav", BgmCueFolder + "/Cue_BGM_Combat.asset", SoundCategory.BGM, MusicVolume, true);
        SoundCue bossClear = CreateCue("Assets/06.Sounds/Boss/BGM/BGM_Boss_Clear.mp3", BgmCueFolder + "/Cue_BGM_BossClear.asset", SoundCategory.BGM, ClearMusicVolume, true);
        SoundCue credits = CreateCue("Assets/06.Sounds/BGM/BGM_End_Credits.wav", BgmCueFolder + "/Cue_BGM_Credits.asset", SoundCategory.BGM, ClearMusicVolume, true);
        SoundCue death = CreateCue("Assets/06.Sounds/UI/SFX/SFX_UI_Death.wav", UiCueFolder + "/Cue_UI_Death.asset", SoundCategory.UI, UiVolume, false);
        SoundCue screenBurn = AssetDatabase.LoadAssetAtPath<SoundCue>(ScreenBurnCuePath);
        if (screenBurn == null)
            Debug.LogWarning($"[GameSoundSetup] {ScreenBurnCuePath}가 없습니다. Tools/HUD/타이틀 불길 효과음 연결을 먼저 실행하세요.");

        EditPrefab(TitlePrefabPath, root =>
        {
            Assign<TitleFlow>(root, "_titleMusic", title);
        });

        EditPrefab(EndingPrefabPath, root =>
        {
            Assign<EndingFlow>(root, "_creditsMusic", credits);
            Assign<UI_EndingScreen>(root, "_burnSound", screenBurn);
        });

        EditPrefab(DeathPrefabPath, root =>
        {
            Assign<UI_DeathScreen>(root, "_appearSound", death);
            Assign<UI_DeathScreen>(root, "_burnSound", screenBurn);
        });

        int sceneCount = AssignToOpenScenes(combat, bossClear);
        AssetDatabase.SaveAssets();
        Debug.Log($"[GameSoundSetup] 사운드를 연결했습니다. 열린 씬의 배경 음악 {sceneCount}곳 (씬은 직접 저장하세요).");
    }

    private static SoundCue CreateCue(string clipPath, string cuePath, SoundCategory category, float volume, bool isMusic)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
        if (clip == null)
        {
            Debug.LogWarning($"[GameSoundSetup] {clipPath}가 없습니다.");
            return null;
        }

        ConfigureImport(clipPath, isMusic);
        clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);

        EnsureFolder(cuePath.Substring(0, cuePath.LastIndexOf('/')));
        SoundCue cue = AssetDatabase.LoadAssetAtPath<SoundCue>(cuePath);
        bool isNew = cue == null;
        if (isNew)
        {
            cue = ScriptableObject.CreateInstance<SoundCue>();
            AssetDatabase.CreateAsset(cue, cuePath);
        }

        var serialized = new SerializedObject(cue);
        SerializedProperty clips = serialized.FindProperty("_clips");
        clips.arraySize = 1;
        clips.GetArrayElementAtIndex(0).objectReferenceValue = clip;

        if (isNew)
        {
            serialized.FindProperty("_category").enumValueIndex = (int)category;
            serialized.FindProperty("_volume").floatValue = volume;
            serialized.FindProperty("_pitchRange").vector2Value = Vector2.one;
            serialized.FindProperty("_spatialBlend").floatValue = 0f;
            serialized.FindProperty("_priority").intValue = isMusic ? MusicPriority : UiPriority;
            serialized.FindProperty("_maxInstances").intValue = 1;
            serialized.FindProperty("_cooldown").floatValue = isMusic ? 0f : UiCooldown;
            serialized.FindProperty("_loop").boolValue = isMusic;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cue);
        return cue;
    }

    private static void EditPrefab(string path, System.Action<GameObject> edit)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        if (root == null)
        {
            Debug.LogWarning($"[GameSoundSetup] {path}가 없습니다.");
            return;
        }

        edit(root);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void Assign<T>(GameObject root, string field, Object value) where T : Component
    {
        if (value == null)
            return;

        foreach (T target in root.GetComponentsInChildren<T>(true))
            SetReference(target, field, value);
    }

    // 열린 씬의 배경 음악(NightAmbience)에 전투 · 보스 처치 음악을 넣는다
    private static int AssignToOpenScenes(SoundCue combat, SoundCue bossClear)
    {
        int count = 0;
        foreach (NightAmbience ambience in Object.FindObjectsByType<NightAmbience>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SetReference(ambience, "_combatMusic", combat);
            SetReference(ambience, "_bossClearMusic", bossClear);
            EditorSceneManager.MarkSceneDirty(ambience.gameObject.scene);
            count++;
        }

        return count;
    }

    private static void SetReference(Component target, string field, Object value)
    {
        if (value == null)
            return;

        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
            return;

        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }

    private static void ConfigureImport(string path, bool isMusic)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
            return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = isMusic ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = ClipQuality;
        settings.preloadAudioData = !isMusic;
        importer.defaultSampleSettings = settings;
        importer.loadInBackground = isMusic;
        importer.SaveAndReimport();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }
}
