using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 화면 아래 가운데 스킬 칸(마름모 인장) 프리팹을 만들고, 열린 씬의 HUD 캔버스 아래에 둔다.
// 이미지는 04.Images/UI/HUD/Skill에 있는 것을 쓴다 (스프라이트로 가져오기 설정만 맞춘다).
// 다시 실행하면 프리팹을 덮어쓴다 (GUID 유지). 씬에 이미 스킬 칸이 있으면 새로 두지 않는다.
public static class SkillSlotSetup
{
    private const string SpriteFolder = "Assets/04.Images/UI/HUD/Skill/";
    private const string PrefabPath = "Assets/03.Prefabs/UI/HUD/HUD_SkillSlot.prefab";
    private const string AdditiveMaterialPath = "Assets/09.Materials/UI/HUD/HUD_Additive.mat";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string UiLayerName = "UI";

    // 배치 (1080p 기준 px). 루트는 화면 아래 가운데에 붙고, 마름모 가운데가 DiamondY 높이에 온다
    private const float RootWidth = 140f;
    private const float RootHeight = 156f;
    private const float RootBottom = 30f;
    private const float DiamondY = 104f;
    private const float DiamondSize = 100f;
    private const float GlowSize = 160f;
    private const float SealSize = 138f;
    private const float ScorchWidth = 250f;
    private const float ScorchHeight = 98f;
    private const float EmberWidth = 6f;
    private const float EmberLength = 48f;
    private const float KeyY = 20f;
    private const float KeyWidth = 36f;
    private const float KeyHeight = 20f;
    private const int SecondsFontSize = 30;
    private static readonly Color SecondsColor = new Color(0.94f, 0.89f, 0.78f);
    private static readonly Vector2 TextOutline = new Vector2(1.5f, -1.5f);

    [MenuItem("Tools/HUD/스킬 칸 생성 + 씬 연결")]
    private static void Run()
    {
        GameObject prefab = BuildPrefab();
        if (prefab == null)
            return;

        GameObject instance = Place(prefab);
        if (instance == null)
        {
            Debug.LogWarning("[SkillSlotSetup] 프리팹은 만들었지만, 씬에서 HUD 캔버스(쌍검 게이지가 있는 캔버스)를 찾지 못해 두지 않았습니다.");
            return;
        }

        Selection.activeGameObject = instance;
        EditorSceneManager.MarkSceneDirty(instance.scene);
        Debug.Log("[SkillSlotSetup] 스킬 칸을 만들고 HUD 캔버스 아래에 두었습니다. 씬을 저장하세요.");
    }

    public static GameObject BuildPrefab()
    {
        Sprite plate = LoadSprite("HUD_SkillPlate.png");
        if (plate == null)
        {
            Debug.LogError($"[SkillSlotSetup] {SpriteFolder}에 스킬 칸 이미지가 없습니다.");
            return null;
        }

        var root = new GameObject("HUD_SkillSlot", typeof(RectTransform));
        root.layer = LayerMask.NameToLayer(UiLayerName);
        var rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.sizeDelta = new Vector2(RootWidth, RootHeight);
        rootRect.anchoredPosition = new Vector2(0f, RootBottom);

        Material additive = AssetDatabase.LoadAssetAtPath<Material>(AdditiveMaterialPath);

        AddImage(rootRect, "Scorch", "HUD_SkillScorch.png", DiamondY, ScorchWidth, ScorchHeight);
        Image glow = AddImage(rootRect, "Glow", "HUD_SkillGlow.png", DiamondY, GlowSize, GlowSize);
        glow.material = additive;
        AddImage(rootRect, "Plate", "HUD_SkillPlate.png", DiamondY, DiamondSize, DiamondSize);
        Image icon = AddImage(rootRect, "Icon", "HUD_Skill_OneHand.png", DiamondY, DiamondSize, DiamondSize);

        Image shade = AddImage(rootRect, "CooldownShade", "HUD_SkillShade.png", DiamondY, DiamondSize, DiamondSize);
        shade.type = Image.Type.Filled;
        shade.fillMethod = Image.FillMethod.Radial360;
        shade.fillOrigin = (int)Image.Origin360.Top;
        shade.fillClockwise = true;
        shade.fillAmount = 1f;

        Image sealTint = AddImage(rootRect, "SealTint", "HUD_SkillSealTint.png", DiamondY, DiamondSize, DiamondSize);

        Image ember = AddImage(rootRect, "EmberLine", "HUD_SkillEmber.png", DiamondY, EmberWidth, EmberLength);
        ember.rectTransform.pivot = new Vector2(0.5f, 0f);
        ember.material = additive;

        Image frame = AddImage(rootRect, "Frame", "HUD_SkillFrame.png", DiamondY, DiamondSize, DiamondSize);

        Text seconds = AddText(rootRect, "Seconds", DiamondY);

        Image seal = AddImage(rootRect, "Seal", "HUD_SkillSeal.png", DiamondY, SealSize, SealSize);
        sealTint.transform.SetParent(seal.transform, true);
        seal.transform.SetAsLastSibling();

        Image key = AddImage(rootRect, "Key", "HUD_Key_R.png", KeyY, KeyWidth, KeyHeight);
        CanvasGroup keyGroup = key.gameObject.AddComponent<CanvasGroup>();

        UI_SkillSlot slot = root.AddComponent<UI_SkillSlot>();
        var serialized = new SerializedObject(slot);
        serialized.FindProperty("_icon").objectReferenceValue = icon;
        serialized.FindProperty("_oneHandReady").objectReferenceValue = LoadSprite("HUD_Skill_OneHand.png");
        serialized.FindProperty("_oneHandDim").objectReferenceValue = LoadSprite("HUD_Skill_OneHand_Dim.png");
        serialized.FindProperty("_oneHandSealed").objectReferenceValue = LoadSprite("HUD_Skill_OneHand_Sealed.png");
        serialized.FindProperty("_dualReady").objectReferenceValue = LoadSprite("HUD_Skill_Dual.png");
        serialized.FindProperty("_dualDim").objectReferenceValue = LoadSprite("HUD_Skill_Dual_Dim.png");
        serialized.FindProperty("_dualSealed").objectReferenceValue = LoadSprite("HUD_Skill_Dual_Sealed.png");
        serialized.FindProperty("_frame").objectReferenceValue = frame;
        serialized.FindProperty("_glow").objectReferenceValue = glow;
        serialized.FindProperty("_cooldownShade").objectReferenceValue = shade;
        serialized.FindProperty("_emberLine").objectReferenceValue = ember.rectTransform;
        serialized.FindProperty("_secondsText").objectReferenceValue = seconds;
        serialized.FindProperty("_sealGroup").objectReferenceValue = seal.gameObject;
        serialized.FindProperty("_key").objectReferenceValue = keyGroup;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        UI_SkillSlotBinder binder = root.AddComponent<UI_SkillSlotBinder>();
        var binderSerialized = new SerializedObject(binder);
        binderSerialized.FindProperty("_slot").objectReferenceValue = slot;
        binderSerialized.ApplyModifiedPropertiesWithoutUndo();

        // 처음에는 봉인 · 쿨타임 표시를 꺼 둔다 (실행하면 UI_SkillSlot이 상태에 맞게 켠다)
        seal.gameObject.SetActive(false);
        shade.enabled = false;
        ember.gameObject.SetActive(false);
        seconds.enabled = false;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // HUD 캔버스(쌍검 게이지가 있는 캔버스) 아래에 둔다. 이미 있으면 그것을 쓴다
    private static GameObject Place(GameObject prefab)
    {
        UI_SkillSlot existing = Object.FindAnyObjectByType<UI_SkillSlot>(FindObjectsInactive.Include);
        if (existing != null)
            return existing.gameObject;

        UI_DualBladeGauge gauge = Object.FindAnyObjectByType<UI_DualBladeGauge>(FindObjectsInactive.Include);
        Canvas canvas = gauge != null ? gauge.GetComponentInParent<Canvas>(true) : null;
        if (canvas == null)
            return null;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
        Undo.RegisterCreatedObjectUndo(instance, "스킬 칸 배치");
        return instance;
    }

    private static Image AddImage(RectTransform parent, string name, string sprite, float centerY, float width, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        PlaceCentered(rect, centerY, width, height);

        Image image = go.GetComponent<Image>();
        image.sprite = LoadSprite(sprite);
        image.raycastTarget = false;
        return image;
    }

    private static Text AddText(RectTransform parent, string name, float centerY)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        PlaceCentered(rect, centerY, DiamondSize, DiamondSize * 0.5f);

        Text text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>(LegacyFontName);
        text.fontSize = SecondsFontSize;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = SecondsColor;
        text.raycastTarget = false;
        text.text = "0.0";

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = TextOutline;
        return text;
    }

    // 루트 아래 가운데를 기준으로, 아래에서 centerY 높이에 가운데가 오게 둔다
    private static void PlaceCentered(RectTransform rect, float centerY, float width, float height)
    {
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0f, centerY);
    }

    // 스프라이트 가져오기 설정을 맞추고 불러온다
    private static Sprite LoadSprite(string fileName)
    {
        string path = SpriteFolder + fileName;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            return null;

        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
