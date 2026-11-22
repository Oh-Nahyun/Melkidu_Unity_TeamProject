using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 화면 전환 에셋을 만드는 에디터 전용 도구.
// 메뉴: Tools > HUD > 화면 전환 생성
// - 머티리얼: 09.Materials/UI/Transition/Transition_Cool (HUD/Screen Cool). 그을린 화면이 식으며 게임 화면이 드러난다
// - 프리팹: 03.Prefabs/UI/Transition/HUD_SceneIntro (UI_ScreenCoolIn). 게임 씬이 열릴 때 그을린 화면에서 식어 드러나게 한다. 다시 실행하면 덮어쓴다(GUID 유지)
// - 지금 열린 씬에 StageRespawn이 있고 HUD_SceneIntro가 없으면 하나 놓는다(씬 저장은 직접 한다)
// 엔딩·타이틀 생성기가 쓰는 불길 덮개 머티리얼(CreateBurnMaterial)도 여기서 만든다.
// 게임 빌드에는 포함되지 않는다.
public static class ScreenTransitionSetup
{
    private const string BurnShaderName = "HUD/Death Screen";
    private const string CoolShaderName = "HUD/Screen Cool";
    private const string BurnNoisePath = "Assets/04.Images/UI/HUD/Common/HUD_BurnNoise.png";
    private const string MaterialFolder = "Assets/09.Materials/UI/Transition";
    private const string CoolMaterialPath = MaterialFolder + "/Transition_Cool.mat";
    private const string PrefabFolder = "Assets/03.Prefabs/UI/Transition";
    private const string PrefabPath = PrefabFolder + "/HUD_SceneIntro.prefab";
    private const string UiLayerName = "UI";

    // 다른 모든 HUD·사망·엔딩 화면보다 위에 그린다
    private const int SortingOrder = 120;

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float MatchWidthOrHeight = 0.5f;

    [MenuItem("Tools/HUD/화면 전환 생성")]
    private static void Run()
    {
        Material coolMaterial = CreateMaterial(CoolMaterialPath, CoolShaderName);
        if (coolMaterial == null)
            return;

        coolMaterial.SetTexture("_BurnNoise", AssetDatabase.LoadAssetAtPath<Texture2D>(BurnNoisePath));
        EditorUtility.SetDirty(coolMaterial);
        AssetDatabase.SaveAssets();

        GameObject prefab = BuildSceneIntroPrefab(coolMaterial);
        PlaceInOpenScene(prefab);
        Debug.Log("[ScreenTransitionSetup] 화면 전환 프리팹을 만들었습니다.");
    }

    // 화면을 태우는 불길 덮개 머티리얼. 사망 화면 배경과 같은 셰이더로, 타기 전 덮개·가장자리 기운·글자 뒤 띠·불똥을 모두 꺼서 투명하게 두고
    // 탄 자리(까맣게 그을린 화면 · 아래쪽 붉은 빛 · 불똥)만 보이게 한다. 다시 만들 때마다 셰이더 기본값에서 시작한다(GUID 유지)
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
        Shader shader = Shader.Find(shaderName);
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
        var root = new GameObject("HUD_SceneIntro", typeof(RectTransform));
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
        RawImage overlay = overlayObject.AddComponent<RawImage>();
        overlay.material = coolMaterial;
        overlay.raycastTarget = false;

        UI_ScreenCoolIn coolIn = root.AddComponent<UI_ScreenCoolIn>();
        var serialized = new SerializedObject(coolIn);
        serialized.FindProperty("_overlay").objectReferenceValue = overlay;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EnsureFolder(PrefabFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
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
