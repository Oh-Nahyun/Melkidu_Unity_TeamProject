using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 길잡이 빛무리 웃음소리 큐를 만들고 열린 씬의 LightSwarmGuide에 연결하는 에디터 전용 도구
public static class GuideLaughSoundSetup
{
    private const string ClipFolder = "Assets/06.Sounds/Environment/SFX";
    private const string CuePath = "Assets/06.Sounds/Environment/Cues/Cue_Environment_GuideLaugh.asset";

    private const float Volume = 0.7f;
    private const float MinDistance = 6f;
    private const float MaxDistance = 45f;
    private const int Priority = 100;
    private const float Cooldown = 2f;

    // 간격이 짧아 앞 웃음소리가 끝나기 전에 다음 소리가 겹칠 수 있다
    private const int MaxInstances = 2;
    private const float ClipQuality = 0.7f;

    // 나타난 뒤 첫 웃음소리까지 (초)
    private const float FirstLaughDelay = 0.5f;

    // 소리마다 조금씩 다르게 들리도록 하는 피치 범위
    private static readonly Vector2 PitchRange = new Vector2(0.97f, 1.03f);

    // 웃음소리 사이 간격 범위 (초). 웃음소리 하나가 3초라 거의 끊기지 않고 이어진다
    private static readonly Vector2 LaughInterval = new Vector2(3f, 5f);

    private static readonly string[] ClipNames =
    {
        "SFX_Young_Girl_Laugh_1.wav",
        "SFX_Young_Girl_Laugh_2.wav",
        "SFX_Young_Boy_Laugh_1.wav",
        "SFX_Young_Boy_Laugh_2.wav",
    };

    [MenuItem("Tools/HUD/길잡이 웃음소리 연결")]
    private static void Run()
    {
        SoundCue cue = CreateCue();
        if (cue == null)
            return;

        int count = 0;
        foreach (LightSwarmGuide guide in Object.FindObjectsByType<LightSwarmGuide>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var serialized = new SerializedObject(guide);
            serialized.FindProperty("_laughCue").objectReferenceValue = cue;
            serialized.FindProperty("_firstLaughDelay").floatValue = FirstLaughDelay;
            serialized.FindProperty("_laughInterval").vector2Value = LaughInterval;
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(guide.gameObject.scene);
            count++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[GuideLaughSoundSetup] 길잡이 웃음소리를 연결했습니다. 열린 씬 {count}곳 (씬은 직접 저장하세요).", cue);
    }

    private static SoundCue CreateCue()
    {
        var clips = new AudioClip[ClipNames.Length];
        for (int i = 0; i < ClipNames.Length; i++)
        {
            string path = ClipFolder + "/" + ClipNames[i];
            ConfigureImport(path);
            clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clips[i] == null)
            {
                Debug.LogWarning($"[GuideLaughSoundSetup] {path}가 없습니다.");
                return null;
            }
        }

        SoundCue cue = AssetDatabase.LoadAssetAtPath<SoundCue>(CuePath);
        bool isNew = cue == null;
        if (isNew)
        {
            cue = ScriptableObject.CreateInstance<SoundCue>();
            AssetDatabase.CreateAsset(cue, CuePath);
        }

        var serialized = new SerializedObject(cue);
        SerializedProperty clipArray = serialized.FindProperty("_clips");
        clipArray.arraySize = clips.Length;
        for (int i = 0; i < clips.Length; i++)
            clipArray.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];

        // 이미 있는 큐는 손으로 바꾼 볼륨 · 거리 값을 그대로 둔다
        if (isNew)
        {
            serialized.FindProperty("_category").enumValueIndex = (int)SoundCategory.Environment;
            serialized.FindProperty("_volume").floatValue = Volume;
            serialized.FindProperty("_pitchRange").vector2Value = PitchRange;
            serialized.FindProperty("_spatialBlend").floatValue = 1f;
            serialized.FindProperty("_minDistance").floatValue = MinDistance;
            serialized.FindProperty("_maxDistance").floatValue = MaxDistance;
            serialized.FindProperty("_priority").intValue = Priority;
            serialized.FindProperty("_maxInstances").intValue = MaxInstances;
            serialized.FindProperty("_cooldown").floatValue = Cooldown;
            serialized.FindProperty("_loop").boolValue = false;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cue);
        return cue;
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
        importer.defaultSampleSettings = settings;
        importer.forceToMono = true;
        importer.SaveAndReimport();
    }
}
