using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 소품 효과음을 쓸 준비를 하고 지금 열린 씬의 소품에 연결하는 에디터 전용 도구. 「사운드 매니저 사용 가이드」 규칙을 따른다.
// 메뉴: Tools/Stage/소품 효과음 생성 + 씬 연결
// - 소리 파일: 06.Sounds/Environment/SFX/SFX_Environment_<종류>_01~ (번호가 여러 개면 큐가 무작위로 하나 고른다)
// - 가져오기 설정: 짧은 3D 효과음 = Decompress On Load · ADPCM · Force To Mono, 2초가 넘는 것(장작더미) = Compressed In Memory · Vorbis
// - 큐: 06.Sounds/Environment/Cues/Cue_Environment_<종류>. 없으면 만들고, 있으면 클립 목록만 다시 채운다 (인스펙터에서 고친 볼륨 등은 지킨다)
// - 씬: 부서지는 소품(BreakableProp)은 이름에 따라 부서지는 소리를, 날아가는 소품(ScatterProp)은 맞는 소리를 넣는다
//   소품 부서짐 설정으로 소품을 다시 분류했다면 이 메뉴를 다시 실행한다
// 게임 빌드에는 포함되지 않는다.
public static class PropSoundSetup
{
    private const string SfxFolder = "Assets/06.Sounds/Environment/SFX";
    private const string CueFolder = "Assets/06.Sounds/Environment/Cues";
    private const string ClipPrefix = "SFX_Environment_";
    private const string CuePrefix = "Cue_Environment_";

    // 이보다 긴 클립은 메모리에 압축해 둔다 (초)
    private const float LongClipLength = 2f;

    // 부서지는 소품: 앞에 있는 것부터 이름을 확인한다. 어느 것에도 맞지 않으면(울타리·말뚝·상자·여물통 등) 나무 소리
    private static readonly SoundKind[] BreakKinds =
    {
        new SoundKind("HayBreak", 0.8f, new[] { "HayBayle" }),
        new SoundKind("CeramicBreak", 0.8f, new[] { "Plate", "Pot_a", "Pot_b", "Pot_c" }),
        new SoundKind("BarrelBreak", 0.8f, new[] { "Barrels", "Barrel_b", "BarrelHolder", "WoodPile", "WoodenPile", "TimberPile", "CutLog", "Handwheel", "Shelf", "Bench_a", "Table" }),
    };

    private static readonly SoundKind DefaultBreakKind = new SoundKind("WoodBreak", 0.8f, System.Array.Empty<string>());

    // 날아가는 소품: 작은 통은 속이 빈 통 타격음, 작은 벤치는 나무 타격음, 어느 것에도 맞지 않으면(양동이·컵·대야) 통 부서지는 소리와 같은 큐를 쓴다. 자루(Bag)는 소리를 넣지 않는다
    private static readonly SoundKind[] HitKinds =
    {
        new SoundKind("MetalHit", 0.7f, new[] { "Pot_Steel", "Smith", "Sword", "Shield" }),
        new SoundKind("BasketHit", 0.7f, new[] { "Basket" }),
        new SoundKind("BarrelHit", 0.7f, new[] { "Barrel" }),
        new SoundKind("WoodHit", 0.7f, new[] { "Bench_b" }),
        new SoundKind(null, 0f, new[] { "Bag" }),
    };

    private static readonly SoundKind DefaultHitKind = new SoundKind("BarrelBreak", 0.8f, System.Array.Empty<string>());

    [MenuItem("Tools/Stage/소품 효과음 생성 + 씬 연결")]
    private static void Run()
    {
        EnsureFolder(CueFolder);
        var cues = new Dictionary<string, SoundCue>();

        foreach (SoundKind kind in BreakKinds)
            AddCue(cues, kind);

        AddCue(cues, DefaultBreakKind);
        foreach (SoundKind kind in HitKinds)
            AddCue(cues, kind);

        AddCue(cues, DefaultHitKind);
        AssetDatabase.SaveAssets();

        int breakCount = 0;
        foreach (BreakableProp prop in Object.FindObjectsByType<BreakableProp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SoundKind kind = FindKind(prop.name, BreakKinds, DefaultBreakKind);
            if (SetCue(prop, "_breakSound", GetCue(cues, kind)))
                breakCount++;
        }

        int hitCount = 0;
        foreach (ScatterProp prop in Object.FindObjectsByType<ScatterProp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            SoundKind kind = FindKind(prop.name, HitKinds, DefaultHitKind);
            if (SetCue(prop, "_hitSound", GetCue(cues, kind)))
                hitCount++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"[PropSoundSetup] 부서지는 소품 {breakCount}개, 날아가는 소품 {hitCount}개에 효과음을 넣었습니다. 씬을 저장하세요.");
    }

    // ---------------- 큐 ----------------

    private static void AddCue(Dictionary<string, SoundCue> cues, SoundKind kind)
    {
        if (kind.Name == null || cues.ContainsKey(kind.Name))
            return;

        AudioClip[] clips = LoadClips(kind.Name);
        if (clips.Length == 0)
        {
            Debug.LogWarning($"[PropSoundSetup] {SfxFolder}/{ClipPrefix}{kind.Name}_01이 없어 건너뜁니다.");
            return;
        }

        cues[kind.Name] = GetOrCreateCue($"{CueFolder}/{CuePrefix}{kind.Name}.asset", clips, kind.Volume);
    }

    private static SoundCue GetCue(Dictionary<string, SoundCue> cues, SoundKind kind)
    {
        if (kind.Name == null)
            return null;

        cues.TryGetValue(kind.Name, out SoundCue cue);
        return cue;
    }

    // SFX_Environment_<종류>_01, _02 ... 을 번호가 끊길 때까지 읽고 가져오기 설정을 맞춘다
    private static AudioClip[] LoadClips(string kindName)
    {
        var clips = new List<AudioClip>();
        for (int i = 1; ; i++)
        {
            string path = $"{SfxFolder}/{ClipPrefix}{kindName}_{i:00}.ogg";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
                break;

            ConfigureImport(path, clip.length > LongClipLength);
            clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        }

        return clips.ToArray();
    }

    // 짧은 3D 효과음: Decompress On Load · ADPCM · Force To Mono / 긴 것: Compressed In Memory · Vorbis · Force To Mono
    private static void ConfigureImport(string path, bool isLong)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
            return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = isLong ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = isLong ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        settings.quality = 0.7f;

        // 처음 부서질 때 불러오느라 늦게 나지 않게 씬과 함께 미리 불러 둔다
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = true;
        importer.loadInBackground = false;
        importer.SaveAndReimport();
    }

    // 없으면 만든다. 있으면 클립 목록만 바꾸고 나머지(볼륨 등 인스펙터에서 고친 값)는 그대로 둔다
    private static SoundCue GetOrCreateCue(string path, AudioClip[] clips, float volume)
    {
        SoundCue cue = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
        bool isNew = cue == null;
        if (isNew)
        {
            cue = ScriptableObject.CreateInstance<SoundCue>();
            AssetDatabase.CreateAsset(cue, path);
        }

        var serialized = new SerializedObject(cue);
        SerializedProperty clipList = serialized.FindProperty("_clips");
        clipList.arraySize = clips.Length;
        for (int i = 0; i < clips.Length; i++)
            clipList.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];

        if (isNew)
        {
            serialized.FindProperty("_category").enumValueIndex = (int)SoundCategory.Environment;
            serialized.FindProperty("_volume").floatValue = volume;
            serialized.FindProperty("_pitchRange").vector2Value = new Vector2(0.94f, 1.06f);
            serialized.FindProperty("_spatialBlend").floatValue = 1f;
            serialized.FindProperty("_minDistance").floatValue = 3f;
            serialized.FindProperty("_maxDistance").floatValue = 35f;
            serialized.FindProperty("_priority").intValue = 160;
            serialized.FindProperty("_maxInstances").intValue = 4;
            serialized.FindProperty("_cooldown").floatValue = 0.03f;
            serialized.FindProperty("_loop").boolValue = false;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cue);
        if (isNew)
            Debug.Log($"[PropSoundSetup] 큐를 만들었습니다: {path}", cue);

        return cue;
    }

    // ---------------- 씬 ----------------

    private static SoundKind FindKind(string objectName, SoundKind[] kinds, SoundKind fallback)
    {
        foreach (SoundKind kind in kinds)
        {
            foreach (string token in kind.Tokens)
            {
                if (objectName.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return kind;
            }
        }

        return fallback;
    }

    private static bool SetCue(Component prop, string fieldName, SoundCue cue)
    {
        var serialized = new SerializedObject(prop);
        SerializedProperty property = serialized.FindProperty(fieldName);
        if (property == null)
            return false;

        property.objectReferenceValue = cue;
        serialized.ApplyModifiedProperties();
        return cue != null;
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

    // 소리 종류 하나. Name이 null이면 소리를 넣지 않는다
    private readonly struct SoundKind
    {
        public readonly string Name;
        public readonly float Volume;
        public readonly string[] Tokens;

        public SoundKind(string name, float volume, string[] tokens)
        {
            Name = name;
            Volume = volume;
            Tokens = tokens;
        }
    }
}
