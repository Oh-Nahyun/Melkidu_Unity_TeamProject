using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 한밤 숲소리를 쓸 준비를 하고 지금 열린 씬에 연결하는 에디터 전용 도구. 「사운드 매니저 사용 가이드」 규칙을 따른다.
// 메뉴: Tools/Stage/밤 숲소리 · 보스 음악 생성 + 씬 연결
// - 파일 위치 · 이름: 숲소리는 BGM(PlayBGM으로 재생)이라 06.Sounds/BGM/BGM_NightForest,
//   부엉이는 환경음이라 06.Sounds/Environment/SFX/SFX_Environment_Owl_01~03.
//   예전 위치(06.Sounds/Environment/Ambience)에 있으면 옮기고 이름을 바꾼다 (meta · GUID 유지)
// - 가져오기 설정: BGM = Streaming · Vorbis · Load In Background, 짧은 3D 효과음 = Decompress On Load · ADPCM · Force To Mono
// - 큐: Cue_BGM_NightForest(BGM, 반복, 2D) · Cue_Environment_Owl(환경음, 3D, 울음 3가지 무작위). 없을 때만 만든다
// - 보스 음악: 보스 담당이 만든 06.Sounds/Boss/BGM/Boss_BGM_Original_2로 Cue_BGM_Boss(BGM, 반복, 2D)를 만든다.
//   소리 파일은 보스 담당 폴더라 가져오기 설정을 바꾸지 않는다
// - 씬: NightAmbience 오브젝트를 만들고(이미 있으면 그것) 큐와 플레이어를 연결한다
// 게임 빌드에는 포함되지 않는다.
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
    private const string BossClipPath = "Assets/06.Sounds/Boss/BGM/Boss_BGM_Original_2.wav";
    private const string BossCuePath = BgmCueFolder + "/Cue_BGM_Boss.asset";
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

        // 예전 메뉴로 만든 큐가 있으면 새 이름으로 옮긴다 (씬 연결 · 인스펙터 값 유지)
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

        SoundCue bossCue = null;
        AudioClip bossClip = AssetDatabase.LoadAssetAtPath<AudioClip>(BossClipPath);
        if (bossClip != null)
            bossCue = GetOrCreateCue(BossCuePath, new[] { bossClip }, SoundCategory.BGM, 0.8f, Vector2.one, 0f, 1f, 30f, 0, 1, 0f, true);
        else
            Debug.LogWarning($"[NightAmbienceSetup] {BossClipPath}가 없어 보스 음악 없이 연결합니다.");

        SetupScene(forestCue, owlCue, bossCue);
    }

    // ---------------- 파일 ----------------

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

    // ---------------- 큐 ----------------

    // 이미 있으면 그대로 둔다 (인스펙터에서 고친 볼륨 등을 지키기 위해)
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

    // ---------------- 씬 ----------------

    private static void SetupScene(SoundCue forestCue, SoundCue owlCue, SoundCue bossCue)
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
        serialized.FindProperty("_bossMusic").objectReferenceValue = bossCue;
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
}
