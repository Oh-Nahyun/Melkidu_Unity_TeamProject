using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 한밤 숲소리를 쓸 준비를 하고 지금 열린 씬에 연결하는 에디터 전용 도구
public static class NightAmbienceSetup
{
    private const string OldFolder = "Assets/06.Sounds/Environment/Ambience";
    private const string BgmFolder = "Assets/06.Sounds/BGM";
    private const string BgmCueFolder = "Assets/06.Sounds/BGM/Cues";
    private const string EnvironmentSfxFolder = "Assets/06.Sounds/Environment/SFX";
    private const string EnvironmentCueFolder = "Assets/06.Sounds/Environment/Cues";

    private const string ForestClipPath = BgmFolder + "/BGM_NightForest.ogg";
    private const string ForestCuePath = BgmCueFolder + "/Cue_BGM_NightForest.asset";
    private const string OwlCuePath = EnvironmentCueFolder + "/Cue_Environment_Owl.asset";
    private const string BossBgmFolder = "Assets/06.Sounds/Boss/BGM";
    private const string BossIntroClipPath = BossBgmFolder + "/BGM_Boss_Intro_And_Phase_1.wav";
    private const string BossPhase1ClipPath = BossBgmFolder + "/BGM_Boss_Phase_1.wav";
    private const string BossTransitionClipPath = BossBgmFolder + "/BGM_Boss_Phase_Transition_And_Phase_2.wav";
    private const string BossPhase2ClipPath = BossBgmFolder + "/BGM_Boss_Phase_2.wav";
    private const string BossIntroCuePath = BgmCueFolder + "/Cue_BGM_BossIntro.asset";
    private const string BossPhase1CuePath = BgmCueFolder + "/Cue_BGM_BossPhase1.asset";
    private const string BossTransitionCuePath = BgmCueFolder + "/Cue_BGM_BossPhaseTransition.asset";
    private const string BossPhase2CuePath = BgmCueFolder + "/Cue_BGM_BossPhase2.asset";
    private const float BossMusicVolume = 0.8f;
    private const string ObjectName = "NightAmbience";
    private const int OwlCount = 3;

    [MenuItem("Tools/Stage/밤 숲소리 · 보스 음악 생성 + 씬 연결")]
    private static void Run()
    {
        EnsureFolder(BgmCueFolder);
        EnsureFolder(EnvironmentSfxFolder);
        EnsureFolder(EnvironmentCueFolder);

        MoveIfOld<AudioClip>(OldFolder + "/Amb_NightForest_Loop.ogg", ForestClipPath);
        string[] owlPaths = new string[OwlCount];
        for (int i = 0; i < OwlCount; i++)
        {
            owlPaths[i] = $"{EnvironmentSfxFolder}/SFX_Environment_Owl_{i + 1:00}.ogg";
            MoveIfOld<AudioClip>($"{OldFolder}/Amb_Owl_{i + 1:00}.ogg", owlPaths[i]);
        }

        DeleteFolderIfEmpty(OldFolder);

        // 예전 메뉴로 만든 큐가 있으면 새 이름으로 옮긴다
        MoveIfOld<SoundCue>(EnvironmentCueFolder + "/Cue_Env_NightForest.asset", ForestCuePath);
        MoveIfOld<SoundCue>(EnvironmentCueFolder + "/Cue_Env_Owl.asset", OwlCuePath);

        ConfigureBgmImport(ForestClipPath);
        foreach (string path in owlPaths)
            ConfigureShortSfxImport(path);

        AudioClip forestClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ForestClipPath);
        if (forestClip == null)
        {
            Debug.LogError($"[NightAmbienceSetup] {ForestClipPath}가 없습니다.");
            return;
        }

        var owlClips = new AudioClip[OwlCount];
        for (int i = 0; i < OwlCount; i++)
            owlClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(owlPaths[i]);

        SoundCue forestCue = GetOrCreateCue(ForestCuePath, new[] { forestClip }, SoundCategory.BGM, 0.7f, Vector2.one, 0f, 1f, 30f, 0, 1, 0f, true);
        SoundCue owlCue = GetOrCreateCue(OwlCuePath, owlClips, SoundCategory.Environment, 0.6f, new Vector2(0.96f, 1.04f), 1f, 15f, 80f, 200, 1, 10f, false);

        var bossCues = new BossMusicCues(
            GetOrCreateBossCue(BossIntroCuePath, BossIntroClipPath, false),
            GetOrCreateBossCue(BossPhase1CuePath, BossPhase1ClipPath, true),
            GetOrCreateBossCue(BossTransitionCuePath, BossTransitionClipPath, false),
            GetOrCreateBossCue(BossPhase2CuePath, BossPhase2ClipPath, true)
        );

        SetupScene(forestCue, owlCue, bossCues);
    }

    // 큐가 이미 있으면 그대로 쓰고, 없으면 클립으로 만든다. 클립도 없으면 그 곡 없이 연결한다
    private static SoundCue GetOrCreateBossCue(string cuePath, string clipPath, bool loop)
    {
        SoundCue existing = AssetDatabase.LoadAssetAtPath<SoundCue>(cuePath);
        if (existing != null)
            return existing;

        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
        if (clip == null)
        {
            Debug.LogWarning($"[NightAmbienceSetup] {clipPath}가 없어 이 보스 음악 없이 연결합니다.");
            return null;
        }

        return GetOrCreateCue(cuePath, new[] { clip }, SoundCategory.BGM, BossMusicVolume, Vector2.one, 0f, 1f, 30f, 0, 1, 0f, loop);
    }

    private static void MoveIfOld<T>(string oldPath, string newPath) where T : Object
    {
        if (AssetDatabase.LoadAssetAtPath<T>(oldPath) == null || AssetDatabase.LoadAssetAtPath<T>(newPath) != null)
            return;

        string error = AssetDatabase.MoveAsset(oldPath, newPath);
        if (!string.IsNullOrEmpty(error))
            Debug.LogWarning($"[NightAmbienceSetup] {oldPath} → {newPath} 옮기지 못했습니다: {error}");
    }

    private static void DeleteFolderIfEmpty(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder))
            return;

        if (AssetDatabase.FindAssets(string.Empty, new[] { folder }).Length == 0)
            AssetDatabase.DeleteAsset(folder);
    }

    // BGM: Streaming · Vorbis · Load In Background, 모노로 바꾸지 않는다
    private static void ConfigureBgmImport(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[NightAmbienceSetup] {path}를 찾지 못했습니다.");
            return;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.7f;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = false;
        importer.loadInBackground = true;
        importer.SaveAndReimport();
    }

    // 짧은 3D 효과음: Decompress On Load · ADPCM · Force To Mono
    private static void ConfigureShortSfxImport(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[NightAmbienceSetup] {path}를 찾지 못했습니다.");
            return;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.ADPCM;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = true;
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }

    // 이미 있으면 그대로 둔다
    private static SoundCue GetOrCreateCue(string path, AudioClip[] clips, SoundCategory category, float volume, Vector2 pitchRange,
        float spatialBlend, float minDistance, float maxDistance, int priority, int maxInstances, float cooldown, bool loop)
    {
        SoundCue existing = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
        if (existing != null)
            return existing;

        SoundCue cue = ScriptableObject.CreateInstance<SoundCue>();
        AssetDatabase.CreateAsset(cue, path);

        var serialized = new SerializedObject(cue);
        SerializedProperty clipList = serialized.FindProperty("_clips");
        clipList.arraySize = clips.Length;
        for (int i = 0; i < clips.Length; i++)
            clipList.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];

        serialized.FindProperty("_category").enumValueIndex = (int)category;
        serialized.FindProperty("_volume").floatValue = volume;
        serialized.FindProperty("_pitchRange").vector2Value = pitchRange;
        serialized.FindProperty("_spatialBlend").floatValue = spatialBlend;
        serialized.FindProperty("_minDistance").floatValue = minDistance;
        serialized.FindProperty("_maxDistance").floatValue = maxDistance;
        serialized.FindProperty("_priority").intValue = priority;
        serialized.FindProperty("_maxInstances").intValue = maxInstances;
        serialized.FindProperty("_cooldown").floatValue = cooldown;
        serialized.FindProperty("_loop").boolValue = loop;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(cue);
        AssetDatabase.SaveAssets();
        Debug.Log($"[NightAmbienceSetup] 큐를 만들었습니다: {path}", cue);
        return cue;
    }

    private static void SetupScene(SoundCue forestCue, SoundCue owlCue, in BossMusicCues bossCues)
    {
        NightAmbience ambience = Object.FindAnyObjectByType<NightAmbience>(FindObjectsInactive.Include);
        if (ambience == null)
        {
            var go = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Night Ambience Setup");
            ambience = go.AddComponent<NightAmbience>();
        }

        PlayerHealth player = Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);

        var serialized = new SerializedObject(ambience);
        serialized.FindProperty("_forestLoop").objectReferenceValue = forestCue;
        serialized.FindProperty("_owl").objectReferenceValue = owlCue;
        serialized.FindProperty("_bossIntroMusic").objectReferenceValue = bossCues.Intro;
        serialized.FindProperty("_bossMusic").objectReferenceValue = bossCues.Phase1;
        serialized.FindProperty("_bossPhaseTransitionMusic").objectReferenceValue = bossCues.PhaseTransition;
        serialized.FindProperty("_bossPhase2Music").objectReferenceValue = bossCues.Phase2;
        serialized.FindProperty("_player").objectReferenceValue = player;
        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(ambience.gameObject.scene);
        Selection.activeGameObject = ambience.gameObject;
        Debug.Log("[NightAmbienceSetup] 밤 숲소리를 씬에 연결했습니다. 씬을 저장하세요.", ambience);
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

    // 보스전 연출·전투 음악 네 곡
    private readonly struct BossMusicCues
    {
        public readonly SoundCue Intro;
        public readonly SoundCue Phase1;
        public readonly SoundCue PhaseTransition;
        public readonly SoundCue Phase2;

        public BossMusicCues(
            SoundCue intro,
            SoundCue phase1,
            SoundCue phaseTransition,
            SoundCue phase2
        )
        {
            Intro = intro;
            Phase1 = phase1;
            PhaseTransition = phaseTransition;
            Phase2 = phase2;
        }
    }
}
