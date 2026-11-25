using UnityEditor;
using UnityEngine;

// 메뉴 효과음을 쓸 준비를 하는 에디터 전용 도구. 「사운드 매니저 사용 가이드」 규칙을 따른다.
// 메뉴: Tools/HUD/메뉴 효과음 생성
// - 소리 파일: 06.Sounds/UI/SFX/SFX_UI_MenuMove_01 · MenuConfirm_01 · MenuCancel_01
// - 가져오기 설정: 2D UI 소리라 모노로 바꾸지 않는다. 2초가 넘는 것(확인음 6초)은 Compressed In Memory · Vorbis, 나머지는 Decompress On Load · ADPCM
// - 큐: 06.Sounds/UI/Cues/Cue_UI_MenuMove · MenuConfirm · MenuCancel (UI, 2D). 없으면 만들고, 있으면 클립만 다시 넣는다
// - 묶음: Assets/Resources/MenuSoundSet (MenuSound가 불러 쓴다). 씬에는 연결할 것이 없다
// 게임 빌드에는 포함되지 않는다.
public static class MenuSoundSetup
{
    private const string SfxFolder = "Assets/06.Sounds/UI/SFX";
    private const string CueFolder = "Assets/06.Sounds/UI/Cues";
    private const string SetPath = "Assets/Resources/MenuSoundSet.asset";

    // 이보다 긴 클립은 메모리에 압축해 둔다 (초)
    private const float LongClipLength = 2f;

    [MenuItem("Tools/HUD/메뉴 효과음 생성")]
    private static void Run()
    {
        EnsureFolder(CueFolder);
        EnsureFolder("Assets/Resources");

        SoundCue move = CreateCue("MenuMove", 0.8f);
        SoundCue confirm = CreateCue("MenuConfirm", 0.8f);
        SoundCue cancel = CreateCue("MenuCancel", 0.8f);

        MenuSoundSet set = AssetDatabase.LoadAssetAtPath<MenuSoundSet>(SetPath);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<MenuSoundSet>();
            AssetDatabase.CreateAsset(set, SetPath);
        }

        var serialized = new SerializedObject(set);
        serialized.FindProperty("_move").objectReferenceValue = move;
        serialized.FindProperty("_confirm").objectReferenceValue = confirm;
        serialized.FindProperty("_cancel").objectReferenceValue = cancel;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();

        Selection.activeObject = set;
        Debug.Log("[MenuSoundSetup] 메뉴 효과음을 만들었습니다 (Resources/MenuSoundSet).", set);
    }

    // SFX_UI_<이름>_01 로 Cue_UI_<이름> 을 만든다
    private static SoundCue CreateCue(string soundName, float volume)
    {
        string clipPath = $"{SfxFolder}/SFX_UI_{soundName}_01.wav";
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
        if (clip == null)
        {
            Debug.LogWarning($"[MenuSoundSetup] {clipPath}가 없습니다.");
            return null;
        }

        ConfigureImport(clipPath, clip.length > LongClipLength);
        clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);

        string cuePath = $"{CueFolder}/Cue_UI_{soundName}.asset";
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
            serialized.FindProperty("_category").enumValueIndex = (int)SoundCategory.UI;
            serialized.FindProperty("_volume").floatValue = volume;
            serialized.FindProperty("_pitchRange").vector2Value = Vector2.one;
            serialized.FindProperty("_spatialBlend").floatValue = 0f;
            serialized.FindProperty("_priority").intValue = 64;
            serialized.FindProperty("_maxInstances").intValue = 2;
            serialized.FindProperty("_cooldown").floatValue = 0.03f;
            serialized.FindProperty("_loop").boolValue = false;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cue);
        return cue;
    }

    private static void ConfigureImport(string path, bool isLong)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null)
            return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = isLong ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = isLong ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        settings.quality = 0.7f;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = false;
        importer.loadInBackground = false;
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
