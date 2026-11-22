using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 사망 화면 프리팹(HUD_DeathScreen)을 만드는 에디터 전용 도구.
// 메뉴: Tools > HUD > 사망 화면 생성
// - 머티리얼: 09.Materials/UI/Death의 Death_Overlay(배경)·Death_Element(글자·선·마름모). 둘 다 HUD/Death Screen 셰이더
// - 프리팹: 반투명 붉은 덮개 + 붉은 문구 "THE NIGHT CLAIMS YOU" + 붉은 선·마름모 + "PRESS ANY KEY TO RESTART".
//   선·마름모 그림은 타이틀 화면 것(04.Images/UI/Title)을 쓰므로 타이틀 화면 생성을 먼저 한 번 해야 한다. 다시 실행하면 덮어쓴다(GUID 유지)
// - 지금 열린 씬에 StageRespawn이 있고 사망 화면이 없으면 프리팹을 하나 놓는다(씬 저장은 직접 한다)
// 게임 빌드에는 포함되지 않는다.
public static class DeathScreenSetup
{
    private const string LineSpritePath = "Assets/04.Images/UI/Title/Title_Line.png";
    private const string DiamondSpritePath = "Assets/04.Images/UI/Title/Title_Diamond.png";
    private const string BurnNoisePath = "Assets/04.Images/UI/HUD/Common/HUD_BurnNoise.png";
    private const string MaterialFolder = "Assets/09.Materials/UI/Death";
    private const string OverlayMaterialPath = MaterialFolder + "/Death_Overlay.mat";
    private const string ElementMaterialPath = MaterialFolder + "/Death_Element.mat";
    private const string ShaderName = "HUD/Death Screen";
    private const string PrefabFolder = "Assets/03.Prefabs/UI/Death";
    private const string PrefabPath = PrefabFolder + "/HUD_DeathScreen.prefab";
    private const string FontPath = "Assets/08.Fonts/LiberationSerif/LiberationSerif-Regular.ttf";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string UiLayerName = "UI";
    private const string TitleText = "THE NIGHT CLAIMS YOU";
    private const string HintText = "PRESS ANY KEY TO RESTART";

    // 다른 HUD(정렬 순서 10까지)보다 위에 그린다
    private const int SortingOrder = 100;

    // 배치 (1080p 기준, 화면 가운데 기준)
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float MatchWidthOrHeight = 0.5f;
    private const float TextBoxWidth = 1800f;
    private const float TitleY = 35f;
    private const float TitleHeight = 130f;
    private const int TitleFontSize = 96;
    private const float TitleSpacing = 22f;
    private const float RuleY = -50f;
    private const float RuleLineWidth = 260f;
    private const float RuleLineHeight = 2f;
    private const float RuleGap = 27f;
    private const float DiamondSize = 22f;
    private const float HintY = -230f;
    private const float HintHeight = 50f;
    private const int HintFontSize = 26;
    private const float HintSpacing = 8f;

    private static readonly Color TitleColor = new Color(0.702f, 0.141f, 0.102f, 1f);
    private static readonly Color RuleColor = new Color(0.667f, 0.196f, 0.118f, 0.9f);
    private static readonly Color DiamondColor = new Color(0.659f, 0.227f, 0.141f, 1f);
    private static readonly Color HintColor = new Color(0.851f, 0.722f, 0.643f, 0.85f);
    private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.9f);
    private static readonly Vector2 ShadowDistance = new Vector2(2f, -2f);

    [MenuItem("Tools/HUD/사망 화면 생성")]
    private static void Run()
    {
        Sprite lineSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LineSpritePath);
        Sprite diamondSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DiamondSpritePath);
        if (lineSprite == null || diamondSprite == null)
        {
            Debug.LogError("[DeathScreenSetup] 선·마름모 그림이 없습니다. Tools > HUD > 타이틀 화면 생성을 먼저 실행하세요.");
            return;
        }

        Material overlayMaterial = CreateMaterial(OverlayMaterialPath, true);
        Material elementMaterial = CreateMaterial(ElementMaterialPath, false);
        if (overlayMaterial == null || elementMaterial == null)
            return;

        GameObject prefab = BuildPrefab(overlayMaterial, elementMaterial, lineSprite, diamondSprite);
        PlaceInOpenScene(prefab);
        Debug.Log("[DeathScreenSetup] 사망 화면 프리팹을 만들었습니다.");
    }

    // ---------------- 머티리얼 ----------------

    private static Material CreateMaterial(string path, bool isOverlay)
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"[DeathScreenSetup] {ShaderName} 셰이더를 찾지 못했습니다.");
            return null;
        }

        EnsureFolder(MaterialFolder);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }

        // 다시 만들 때마다 셰이더 기본값으로 되돌린다(GUID는 유지)
        var fresh = new Material(shader);
        EditorUtility.CopySerialized(fresh, material);
        Object.DestroyImmediate(fresh);
        material.name = Path.GetFileNameWithoutExtension(path);
        material.SetFloat("_IsOverlay", isOverlay ? 1f : 0f);
        material.SetTexture("_BurnNoise", AssetDatabase.LoadAssetAtPath<Texture2D>(BurnNoisePath));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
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

    // ---------------- 프리팹 ----------------

    private static GameObject BuildPrefab(Material overlayMaterial, Material elementMaterial, Sprite lineSprite, Sprite diamondSprite)
    {
        RectTransform root = CreateRect("HUD_DeathScreen", null);
        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = MatchWidthOrHeight;
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        RectTransform overlay = CreateRect("Overlay", root);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = Vector2.zero;
        overlay.offsetMax = Vector2.zero;
        RawImage overlayImage = overlay.gameObject.AddComponent<RawImage>();
        overlayImage.material = overlayMaterial;
        overlayImage.raycastTarget = false;

        Font font = LoadFont(FontPath);
        Text title = AddLabel(root, "Title", TitleText, font, TitleFontSize, TitleSpacing, TitleColor, elementMaterial);
        Place((RectTransform)title.transform, 0f, TitleY, TextBoxWidth, TitleHeight);
        AddShadow(title.gameObject);

        // 선 그림은 오른쪽 끝이 진하므로, 왼쪽 선은 그대로 두고 오른쪽 선은 뒤집어 둘 다 가운데 쪽이 진하게 한다
        float lineX = RuleGap + RuleLineWidth / 2f;
        RectTransform leftLine = CreateRect("RuleLeft", root);
        Place(leftLine, -lineX, RuleY, RuleLineWidth, RuleLineHeight);
        AddImage(leftLine, lineSprite, RuleColor, elementMaterial);

        RectTransform rightLine = CreateRect("RuleRight", root);
        Place(rightLine, lineX, RuleY, RuleLineWidth, RuleLineHeight);
        rightLine.localScale = new Vector3(-1f, 1f, 1f);
        AddImage(rightLine, lineSprite, RuleColor, elementMaterial);

        RectTransform diamond = CreateRect("RuleDiamond", root);
        Place(diamond, 0f, RuleY, DiamondSize, DiamondSize);
        AddImage(diamond, diamondSprite, DiamondColor, elementMaterial);

        Text hint = AddLabel(root, "Hint", HintText, font, HintFontSize, HintSpacing, HintColor, elementMaterial);
        Place((RectTransform)hint.transform, 0f, HintY, TextBoxWidth, HintHeight);
        AddShadow(hint.gameObject);

        UI_DeathScreen screen = root.gameObject.AddComponent<UI_DeathScreen>();
        var serialized = new SerializedObject(screen);
        serialized.FindProperty("_hint").objectReferenceValue = hint;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EnsureFolder(PrefabFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    private static Text AddLabel(Transform parent, string name, string text, Font font, int fontSize, float spacing,
        Color color, Material material)
    {
        RectTransform rect = CreateRect(name, parent);
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.color = color;
        label.material = material;
        label.text = text;

        UI_LetterSpacing letterSpacing = rect.gameObject.AddComponent<UI_LetterSpacing>();
        var serialized = new SerializedObject(letterSpacing);
        serialized.FindProperty("_spacing").floatValue = spacing;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return label;
    }

    // 자간보다 뒤에 붙여야 그림자도 같이 벌어진다
    private static void AddShadow(GameObject target)
    {
        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = ShadowColor;
        shadow.effectDistance = ShadowDistance;
    }

    private static void AddImage(RectTransform rect, Sprite sprite, Color color, Material material)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.material = material;
        image.raycastTarget = false;
    }

    // 글꼴(Liberation Serif, SIL OFL)이 없으면 기본 글꼴을 쓴다
    private static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        if (font != null)
            return font;

        Debug.LogWarning($"[DeathScreenSetup] {path} 글꼴이 없어 기본 글꼴을 씁니다.");
        return Resources.GetBuiltinResource<Font>(LegacyFontName);
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = LayerMask.NameToLayer(UiLayerName);
        var rect = (RectTransform)gameObject.transform;
        if (parent != null)
            rect.SetParent(parent, false);

        return rect;
    }

    // 부모 가운데를 기준으로 놓는다
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        var center = new Vector2(0.5f, 0.5f);
        rect.anchorMin = center;
        rect.anchorMax = center;
        rect.pivot = center;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    // ---------------- 씬 ----------------

    // 열린 씬에 StageRespawn이 있는데 사망 화면이 없으면 하나 놓는다. StageRespawn은 실행할 때 씬에서 사망 화면을 찾는다
    private static void PlaceInOpenScene(GameObject prefab)
    {
        if (Object.FindAnyObjectByType<StageRespawn>() == null)
            return;

        if (Object.FindAnyObjectByType<UI_DeathScreen>(FindObjectsInactive.Include) != null)
            return;

        Scene scene = SceneManager.GetActiveScene();
        PrefabUtility.InstantiatePrefab(prefab, scene);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[DeathScreenSetup] {scene.name} 씬에 사망 화면을 놓았습니다. 씬을 저장하세요.");
    }
}
