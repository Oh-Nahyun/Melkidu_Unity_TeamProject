using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 화면 전환 에셋을 만드는 에디터 전용 도구.
public static class ScreenTransitionSetup
{
    private const string BurnShaderName = "HUD/Death Screen";
    private const string CoolShaderName = "HUD/Screen Cool";
    private const string BurnNoisePath = "Assets/04.Images/UI/HUD/Common/HUD_BurnNoise.png";
    private const string MaterialFolder = "Assets/09.Materials/UI/Transition";
    private const string CoolMaterialPath = MaterialFolder + "/Transition_Cool.mat";
    private const string PrefabFolder = "Assets/03.Prefabs/UI/Transition";
    private const string PrefabPath = PrefabFolder + "/HUD_SceneIntro.prefab";
    private const string LoadingPrefabPath = PrefabFolder + "/HUD_Loading.prefab";
    private const string LoadingScenePath = "Assets/01.Scenes/Test/SJY/" + SceneLoader.LoadingSceneName + ".unity";
    private const string UiLayerName = "UI";

    // 다른 모든 HUD·사망·엔딩 화면보다 위에 그린다
    private const int SortingOrder = 120;

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float MatchWidthOrHeight = 0.5f;

    [MenuItem("Tools/HUD/화면 전환 생성")]
    private static void Run()
    {
        Material coolMaterial = CreateCoolMaterial();
        if (coolMaterial == null)
            return;

        GameObject prefab = BuildSceneIntroPrefab(coolMaterial);
        PlaceInOpenScene(prefab);
        Debug.Log("[ScreenTransitionSetup] 화면 전환 프리팹을 만들었습니다.");
    }

    [MenuItem("Tools/HUD/로딩 씬 생성")]
    private static void RunLoading()
    {
        Material coolMaterial = CreateCoolMaterial();
        if (coolMaterial == null)
            return;

        GameObject prefab = BuildLoadingPrefab(coolMaterial);
        CreateLoadingScene(prefab);
        Debug.Log("[ScreenTransitionSetup] 로딩 프리팹을 만들었습니다. Build Profiles의 씬 목록에 Loading 씬을 넣어 주세요.");
    }

    // 그을린 화면이 식는 머티리얼
    private static Material CreateCoolMaterial()
    {
        Material coolMaterial = CreateMaterial(CoolMaterialPath, CoolShaderName);
        if (coolMaterial == null)
            return null;

        coolMaterial.SetTexture("_BurnNoise", AssetDatabase.LoadAssetAtPath<Texture2D>(BurnNoisePath));
        EditorUtility.SetDirty(coolMaterial);
        AssetDatabase.SaveAssets();
        return coolMaterial;
    }

    // 화면을 태우는 불길 덮개 머티리얼
    public static Material CreateBurnMaterial(string path)
    {
        Material material = CreateMaterial(path, BurnShaderName);
        if (material == null)
            return null;

        material.SetFloat("_IsOverlay", 1f);
        material.SetVector("_DimAlpha", Vector4.zero);
        material.SetFloat("_RimStrength", 0f);
        Vector4 band = material.GetVector("_Band");
        band.z = 0f;
        material.SetVector("_Band", band);
        Vector4 embers = material.GetVector("_EmberStrength");
        embers.x = 0f;
        material.SetVector("_EmberStrength", embers);
        material.SetTexture("_BurnNoise", AssetDatabase.LoadAssetAtPath<Texture2D>(BurnNoisePath));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    // 머티리얼을 만들거나 셰이더 기본값으로 되돌린다(GUID 유지)
    private static Material CreateMaterial(string path, string shaderName)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"[ScreenTransitionSetup] {shaderName} 셰이더를 찾지 못했습니다.");
            return null;
        }

        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        var fresh = new Material(shader);
        EditorUtility.CopySerialized(fresh, material);
        Object.DestroyImmediate(fresh);
        material.name = Path.GetFileNameWithoutExtension(path);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // 전체 화면 캔버스 + 그을린 화면 덮개 + UI_ScreenCoolIn
    private static GameObject BuildSceneIntroPrefab(Material coolMaterial)
    {
        GameObject root = CreateFullScreenCanvas("HUD_SceneIntro", coolMaterial, out RawImage overlay);
        UI_ScreenCoolIn coolIn = root.AddComponent<UI_ScreenCoolIn>();
        var serialized = new SerializedObject(coolIn);
        serialized.FindProperty("_overlay").objectReferenceValue = overlay;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EnsureFolder(PrefabFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // 전체 화면 캔버스 + 그을린 화면(식지 않는 상태 그대로) + LoadingFlow
    private static GameObject BuildLoadingPrefab(Material coolMaterial)
    {
        GameObject root = CreateFullScreenCanvas("HUD_Loading", coolMaterial, out _);
        root.AddComponent<LoadingFlow>();

        EnsureFolder(PrefabFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, LoadingPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // 다른 화면보다 위에 그리는 전체 화면 캔버스와, 화면을 꽉 채우는 그림 하나
    private static GameObject CreateFullScreenCanvas(string name, Material material, out RawImage overlay)
    {
        var root = new GameObject(name, typeof(RectTransform));
        root.layer = LayerMask.NameToLayer(UiLayerName);
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = MatchWidthOrHeight;

        var overlayObject = new GameObject("Overlay", typeof(RectTransform));
        overlayObject.layer = root.layer;
        var overlayRect = (RectTransform)overlayObject.transform;
        overlayRect.SetParent(root.transform, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        overlay = overlayObject.AddComponent<RawImage>();
        overlay.material = material;
        overlay.raycastTarget = false;
        return root;
    }

    // 로딩 씬이 없으면 만든다
    private static void CreateLoadingScene(GameObject prefab)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath) != null)
            return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        cameraObject.AddComponent<AudioListener>();

        PrefabUtility.InstantiatePrefab(prefab, scene);
        EnsureFolder(Path.GetDirectoryName(LoadingScenePath).Replace('\\', '/'));
        EditorSceneManager.SaveScene(scene, LoadingScenePath);
    }

    // 열린 씬이 게임 씬(StageRespawn이 있음)이고 아직 없으면 하나 놓는다
    private static void PlaceInOpenScene(GameObject prefab)
    {
        if (Object.FindAnyObjectByType<StageRespawn>() == null)
            return;

        if (Object.FindAnyObjectByType<UI_ScreenCoolIn>(FindObjectsInactive.Include) != null)
            return;

        Scene scene = SceneManager.GetActiveScene();
        PrefabUtility.InstantiatePrefab(prefab, scene);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[ScreenTransitionSetup] {scene.name} 씬에 HUD_SceneIntro를 놓았습니다. 씬을 저장하세요.");
    }
}
