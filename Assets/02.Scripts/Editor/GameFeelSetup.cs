using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 게임필 화면 연출을 만들고 지금 열린 씬에 연결하는 에디터 전용 도구 (「게임 필 · 사운드 세부 기획서」 2장).
// 메뉴: Tools > Stage > 게임필 연출 생성 + 씬 연결
// - 그림: 가운데가 비고 가장자리로 갈수록 검어지는 그림 (04.Images/GameFeel, 코드로 그린다. 다시 실행하면 새로 그린다)
// - 반응 설정 (11.ScriptableObjects/GameFeel): 없을 때만 만든다. 이미 있으면 인스펙터에서 맞춘 값을 건드리지 않는다
//   FB_EliteGroggy: 엘리트·보스 그로기 진입 (3단계) 1초 동안 아주 느린 연출(속도 0.05) + 주변 어둡게 + 카메라 회전 늦춤
//   FB_RedHit: 붉은 공격 피격, 화면 전체 붉게 0.5초 + 약한 흔들림
// - 씬: GameFeel 오브젝트(시간 관리 · 연출 출력 · 연결부) 아래에 화면 효과 캔버스(주변 어둡게 · 화면 붉게)를 만들고 서로 연결한다.
//   이미 있으면 새로 만들지 않고 빠진 것만 채우고 다시 연결한다
// 게임 빌드에는 포함되지 않는다.
public static class GameFeelSetup
{
    private const string VignettePath = "Assets/04.Images/GameFeel/T_ScreenVignette.png";
    private const string PresetFolder = "Assets/11.ScriptableObjects/GameFeel";
    private const string EliteGroggyPath = PresetFolder + "/FB_EliteGroggy.asset";
    private const string RedHitPath = PresetFolder + "/FB_RedHit.asset";
    private const string LightShakePath = "Assets/11.ScriptableObjects/CameraShake/CS_Light.asset";

    private const string RootName = "GameFeel";
    private const string CanvasName = "GameFeel_Canvas";
    private const string DimName = "Dim";
    private const string RedFlashName = "RedFlash";

    // HUD 캔버스(10)보다 아래에 그려 체력 바 등은 어두워지지 않게 한다
    private const int CanvasSortingOrder = 5;
    private const int VignetteSize = 256;

    // 우선순위 (FeedbackPreset 툴팁 권장값): 3단계 30, 피격은 2단계보다 아래
    private const int GroggyPriority = 30;
    private const int RedHitPriority = 15;

    private static readonly Color DimColor = Color.black;
    private static readonly Color RedFlashColor = new Color(0.6f, 0f, 0f, 1f);

    [MenuItem("Tools/Stage/게임필 연출 생성 + 씬 연결")]
    private static void Run()
    {
        Sprite vignette = CreateVignetteSprite();
        FeedbackPreset eliteGroggy = GetOrCreateEliteGroggy();
        FeedbackPreset redHit = GetOrCreateRedHit();
        SetupScene(vignette, eliteGroggy, redHit);
    }

    // ---------------- 그림 ----------------

    // 가운데는 투명하고 가장자리로 갈수록 검어지는 흰 그림 (색은 Image에서 정한다)
    private static Sprite CreateVignetteSprite()
    {
        EnsureFolder(Path.GetDirectoryName(VignettePath).Replace('\\', '/'));

        var texture = new Texture2D(VignetteSize, VignetteSize, TextureFormat.RGBA32, false);
        var pixels = new Color32[VignetteSize * VignetteSize];
        for (int y = 0; y < VignetteSize; y++)
        {
            for (int x = 0; x < VignetteSize; x++)
            {
                float u = (x + 0.5f) / VignetteSize * 2f - 1f;
                float v = (y + 0.5f) / VignetteSize * 2f - 1f;
                float distance = Mathf.Sqrt(u * u + v * v);
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.25f, distance));
                pixels[y * VignetteSize + x] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, (byte)Mathf.RoundToInt(alpha * byte.MaxValue));
            }
        }

        texture.SetPixels32(pixels);
        File.WriteAllBytes(VignettePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(VignettePath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(VignettePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(VignettePath);
    }

    // ---------------- 반응 설정 ----------------

    // 엘리트·보스 그로기 진입 (3단계): 1초 동안 아주 느리게 흐름(속도 0.05), 주변을 어둡게 했다가 풀림, 그동안 카메라 회전을 늦춤
    private static FeedbackPreset GetOrCreateEliteGroggy()
    {
        FeedbackPreset preset = AssetDatabase.LoadAssetAtPath<FeedbackPreset>(EliteGroggyPath);
        if (preset != null)
            return preset;

        preset = CreatePreset(EliteGroggyPath);
        var serialized = new SerializedObject(preset);
        serialized.FindProperty("_priority").intValue = GroggyPriority;
        serialized.FindProperty("_holdPriorityDuration").floatValue = 1.3f;
        serialized.FindProperty("_slowScale").floatValue = 0.05f;
        serialized.FindProperty("_slowDuration").floatValue = 1f;
        serialized.FindProperty("_cameraLookScale").floatValue = 0.2f;
        serialized.FindProperty("_screenEffect").enumValueIndex = (int)FeedbackPreset.ScreenEffect.Dim;
        serialized.FindProperty("_screenStrength").floatValue = 0.85f;
        serialized.FindProperty("_screenFadeIn").floatValue = 0.05f;
        serialized.FindProperty("_screenHold").floatValue = 0.95f;
        serialized.FindProperty("_screenFadeOut").floatValue = 0.3f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return preset;
    }

    // 붉은 공격 피격: 화면 전체 붉게 약 0.5초 + 약한 흔들림
    private static FeedbackPreset GetOrCreateRedHit()
    {
        FeedbackPreset preset = AssetDatabase.LoadAssetAtPath<FeedbackPreset>(RedHitPath);
        if (preset != null)
            return preset;

        preset = CreatePreset(RedHitPath);
        var serialized = new SerializedObject(preset);
        serialized.FindProperty("_priority").intValue = RedHitPriority;
        serialized.FindProperty("_screenEffect").enumValueIndex = (int)FeedbackPreset.ScreenEffect.RedFlash;
        serialized.FindProperty("_screenStrength").floatValue = 0.35f;
        serialized.FindProperty("_screenFadeIn").floatValue = 0.03f;
        serialized.FindProperty("_screenHold").floatValue = 0.15f;
        serialized.FindProperty("_screenFadeOut").floatValue = 0.32f;
        serialized.FindProperty("_cameraShake").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CameraShakePreset>(LightShakePath);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return preset;
    }

    private static FeedbackPreset CreatePreset(string path)
    {
        EnsureFolder(PresetFolder);
        FeedbackPreset preset = ScriptableObject.CreateInstance<FeedbackPreset>();
        AssetDatabase.CreateAsset(preset, path);
        AssetDatabase.SaveAssets();
        return preset;
    }

    // ---------------- 씬 ----------------

    private static void SetupScene(Sprite vignette, FeedbackPreset eliteGroggy, FeedbackPreset redHit)
    {
        GameObject root = FindOrCreateRoot();

        GameTimeController timeController = GetOrAdd<GameTimeController>(root);
        GameFeelDirector director = GetOrAdd<GameFeelDirector>(root);
        GameFeelBinder binder = GetOrAdd<GameFeelBinder>(root);

        Transform canvas = FindOrCreateCanvas(root.transform);
        ScreenOverlay dim = FindOrCreateOverlay(canvas, DimName, vignette, DimColor);
        ScreenOverlay redFlash = FindOrCreateOverlay(canvas, RedFlashName, null, RedFlashColor);

        var serializedDirector = new SerializedObject(director);
        serializedDirector.FindProperty("_timeController").objectReferenceValue = timeController;
        serializedDirector.FindProperty("_dimOverlay").objectReferenceValue = dim;
        serializedDirector.FindProperty("_redOverlay").objectReferenceValue = redFlash;
        serializedDirector.ApplyModifiedProperties();

        var serializedBinder = new SerializedObject(binder);
        serializedBinder.FindProperty("_director").objectReferenceValue = director;
        serializedBinder.FindProperty("_playerHealth").objectReferenceValue =
            Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
        serializedBinder.FindProperty("_eliteGroggy").objectReferenceValue = eliteGroggy;
        serializedBinder.FindProperty("_redHit").objectReferenceValue = redHit;
        serializedBinder.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;

        string playerText = serializedBinder.FindProperty("_playerHealth").objectReferenceValue != null
            ? "플레이어 연결됨"
            : "플레이어를 찾지 못함 (플레이 때 다시 찾는다)";
        Debug.Log($"[GameFeelSetup] 게임필 연출을 씬에 연결했습니다 ({playerText}). 씬을 저장하세요.", root);
    }

    // 씬에 시간 관리가 이미 있으면 그 오브젝트를 쓴다 (한 씬에 하나만 있어야 한다)
    private static GameObject FindOrCreateRoot()
    {
        GameTimeController existing = Object.FindAnyObjectByType<GameTimeController>(FindObjectsInactive.Include);
        if (existing != null)
            return existing.gameObject;

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "GameFeel Setup");
        return root;
    }

    private static Transform FindOrCreateCanvas(Transform root)
    {
        Transform existing = root.Find(CanvasName);
        if (existing != null)
            return existing;

        var canvasObject = new GameObject(CanvasName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(canvasObject, "GameFeel Setup");
        canvasObject.transform.SetParent(root, false);
        canvasObject.layer = LayerMask.NameToLayer("UI");

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        return canvasObject.transform;
    }

    // 화면 전체를 덮는 그림 한 장. 평소에는 투명하고, 조작을 막지 않는다
    private static ScreenOverlay FindOrCreateOverlay(Transform canvas, string name, Sprite sprite, Color color)
    {
        Transform existing = canvas.Find(name);
        GameObject overlayObject;
        if (existing != null)
        {
            overlayObject = existing.gameObject;
        }
        else
        {
            overlayObject = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(overlayObject, "GameFeel Setup");
            overlayObject.transform.SetParent(canvas, false);
            overlayObject.layer = canvas.gameObject.layer;
        }

        var rect = (RectTransform)overlayObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = GetOrAdd<Image>(overlayObject);
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.preserveAspect = false;

        CanvasGroup group = GetOrAdd<CanvasGroup>(overlayObject);
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        ScreenOverlay overlay = GetOrAdd<ScreenOverlay>(overlayObject);
        var serialized = new SerializedObject(overlay);
        serialized.FindProperty("_image").objectReferenceValue = image;
        serialized.ApplyModifiedProperties();
        return overlay;
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : Undo.AddComponent<T>(target);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
