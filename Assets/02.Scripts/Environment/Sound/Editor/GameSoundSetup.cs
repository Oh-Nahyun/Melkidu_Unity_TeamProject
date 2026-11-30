using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 배경 음악과 UI 효과음 큐를 만들고 타이틀 · 엔딩 · 사망 화면 프리팹과 열린 씬의 배경 음악에 연결하는 에디터 전용 도구
public static class GameSoundSetup
{
    private const string BgmCueFolder = "Assets/06.Sounds/BGM/Cues";
    private const string BossBgmFolder = "Assets/06.Sounds/Boss/BGM";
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

    // 씬의 배경 음악에 넣을 큐 묶음
    private struct SceneMusic
    {
        public SoundCue Combat;
        public SoundCue BossIntro;
        public SoundCue BossPhase1;
        public SoundCue BossTransition;
        public SoundCue BossPhase2;
        public SoundCue BossClear;
    }

    [MenuItem("Tools/HUD/게임 사운드 연결")]
    private static void Run()
    {
        SoundCue title = CreateCue("Assets/06.Sounds/BGM/BGM_Main_Title_Melkidu.wav", BgmCueFolder + "/Cue_BGM_Title.asset", SoundCategory.BGM, MusicVolume, true);
        SoundCue combat = CreateCue("Assets/06.Sounds/BGM/BGM_Normal_Monster_Combat.wav", BgmCueFolder + "/Cue_BGM_Combat.asset", SoundCategory.BGM, MusicVolume, true);
        SoundCue bossIntro = CreateCue(BossBgmFolder + "/BGM_Boss_Intro_And_Phase_1.wav", BgmCueFolder + "/Cue_BGM_BossIntro.asset", SoundCategory.BGM, MusicVolume, true, false);
        SoundCue bossPhase1 = CreateCue(BossBgmFolder + "/BGM_Boss_Phase_1.wav", BgmCueFolder + "/Cue_BGM_BossPhase1.asset", SoundCategory.BGM, MusicVolume, true, true);
        SoundCue bossTransition = CreateCue(BossBgmFolder + "/BGM_Boss_Phase_Transition_And_Phase_2.wav", BgmCueFolder + "/Cue_BGM_BossTransition.asset", SoundCategory.BGM, MusicVolume, true, false);
        SoundCue bossPhase2 = CreateCue(BossBgmFolder + "/BGM_Boss_Phase_2.wav", BgmCueFolder + "/Cue_BGM_BossPhase2.asset", SoundCategory.BGM, MusicVolume, true, true);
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

        var sceneMusic = new SceneMusic
        {
            Combat = combat,
            BossIntro = bossIntro,
            BossPhase1 = bossPhase1,
            BossTransition = bossTransition,
            BossPhase2 = bossPhase2,
            BossClear = bossClear,
        };
        int sceneCount = AssignToOpenScenes(sceneMusic);
        AssetDatabase.SaveAssets();
        Debug.Log($"[GameSoundSetup] 사운드를 연결했습니다. 열린 씬의 배경 음악 {sceneCount}곳 (씬은 직접 저장하세요).");
    }

    private static SoundCue CreateCue(string clipPath, string cuePath, SoundCategory category, float volume, bool isMusic)
    {
        return CreateCue(clipPath, cuePath, category, volume, isMusic, isMusic);
    }

    // isLoop: 새로 만드는 큐의 반복 여부 (이미 있는 큐는 손으로 바꾼 값을 그대로 둔다)
    private static SoundCue CreateCue(string clipPath, string cuePath, SoundCategory category, float volume, bool isMusic, bool isLoop)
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
            serialized.FindProperty("_loop").boolValue = isLoop;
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

    // 열린 씬의 배경 음악(NightAmbience)에 전투 · 보스 음악을 넣는다
    private static int AssignToOpenScenes(SceneMusic music)
    {
        int count = 0;
        foreach (NightAmbience ambience in Object.FindObjectsByType<NightAmbience>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SetReference(ambience, "_combatMusic", music.Combat);
            SetReference(ambience, "_bossIntroMusic", music.BossIntro);
            SetReference(ambience, "_bossMusic", music.BossPhase1);
            SetReference(ambience, "_bossTransitionMusic", music.BossTransition);
            SetReference(ambience, "_bossPhase2Music", music.BossPhase2);
            SetReference(ambience, "_bossClearMusic", music.BossClear);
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
