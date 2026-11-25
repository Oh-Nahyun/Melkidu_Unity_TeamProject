using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 타이틀 화면 프리팹(HUD_Title)과 테스트 씬(Test_Title)을 만드는 에디터 전용 도구.
// 메뉴: Tools > HUD > 타이틀 화면 생성
// - 그림: 04.Images/UI/Title의 배경 2장(푸른 밤·붉은 밤)과 노이즈 2장의 가져오기 설정을 맞추고, 금빛 선·마름모를 코드로 그린다
// - 머티리얼: 09.Materials/UI/Title/Title_Background (HUD/Title Background 셰이더), Title_Burn (START 때 화면을 태우는 덮개, ScreenTransitionSetup.CreateBurnMaterial)
// - 프리팹: 오른쪽 정렬 제목 "MELKIDU" + 금빛 선 + 메뉴(START · SETTINGS · QUIT). 글꼴: 08.Fonts/LiberationSerif (SIL OFL)
//   제목·선·메뉴는 Content 묶음에 넣고, 시작 연출(UI_TitleIntro)이 배경이 식어 푸른 밤이 드러난 뒤에 보이게 한다
//   SETTINGS를 고르면 여는 설정 화면(Settings)과 START 때 묻는 이어서 하기 창(ContinuePrompt)은 MenuScreenSetup으로 만든다
//   다시 실행하면 덮어쓴다(GUID 유지)
// - 씬: 01.Scenes/Test/SJY/Test_Title (카메라 · EventSystem · 프리팹). 이미 있으면 덮어쓰지 않고 연다
// 게임 빌드에는 포함되지 않는다.
public static class TitleScreenSetup
{
    private const string ImageFolder = "Assets/04.Images/UI/Title";
    private const string NightTexturePath = ImageFolder + "/Title_BgNight.jpg";
    private const string FireTexturePath = ImageFolder + "/Title_BgFire.jpg";
    private const string FogTexturePath = ImageFolder + "/Title_FogNoise.png";
    private const string HazeTexturePath = ImageFolder + "/Title_HazeNoise.png";
    private const string LineSpritePath = ImageFolder + "/Title_Line.png";
    private const string DiamondSpritePath = ImageFolder + "/Title_Diamond.png";
    private const string BurnNoisePath = "Assets/04.Images/UI/HUD/Common/HUD_BurnNoise.png";
    private const string MaterialFolder = "Assets/09.Materials/UI/Title";
    private const string MaterialPath = MaterialFolder + "/Title_Background.mat";
    private const string BurnMaterialPath = MaterialFolder + "/Title_Burn.mat";
    private const string ShaderName = "HUD/Title Background";
    private const string PrefabFolder = "Assets/03.Prefabs/UI/Title";
    private const string PrefabPath = PrefabFolder + "/HUD_Title.prefab";
    private const string ScenePath = "Assets/01.Scenes/Test/SJY/Test_Title.unity";
    private const string TitleFontPath = "Assets/08.Fonts/LiberationSerif/LiberationSerif-Regular.ttf";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string UiLayerName = "UI";
    private const string TitleText = "MELKIDU";

    private static readonly string[] MenuLabels = { "START", "SETTINGS", "QUIT" };
    private static readonly TitleMenuAction[] MenuActions = { TitleMenuAction.Start, TitleMenuAction.Settings, TitleMenuAction.Quit };

    // 그림 크기 (픽셀)
    private const int LineTextureWidth = 512;
    private const int LineTextureHeight = 8;
    private const int DiamondTextureSize = 64;
    private const int BackgroundMaxSize = 2048;

    // 마름모: 가운데 채운 부분의 크기와 둘레 빛이 퍼지는 정도 (그림 크기 비율)
    private const float DiamondCore = 0.22f;
    private const float DiamondGlow = 0.22f;
    private const float DiamondGlowAlpha = 0.45f;
    private const float DiamondEdgeSoftness = 0.02f;

    // 배치 (1080p 기준). x는 화면 오른쪽 끝 기준, y는 화면 가운데 기준
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float MatchWidthOrHeight = 0.5f;
    private const float RightMargin = 150f;
    private const float TitleY = 174f;
    private const float TitleHeight = 160f;
    private const int TitleFontSize = 132;
    private const float TitleSpacing = 26f;
    private const float TitleLineY = 78f;
    private const float TitleLineWidth = 520f;
    private const float TitleLineHeight = 2f;
    private const float FirstItemY = -95f;
    private const float ItemGap = 70f;
    private const float ItemWidth = 600f;
    private const float ItemHeight = 70f;
    private const int MenuFontSize = 34;
    private const float MenuSpacing = 10f;
    private const float MarkerLineWidth = 70f;
    private const float MarkerLineHeight = 2f;
    private const float MarkerLineGap = 26f;
    private const float DiamondOffsetX = 30f;
    private const float DiamondSize = 22f;

    private static readonly Color TitleColor = new Color(0.922f, 0.875f, 0.769f, 1f);
    private static readonly Color GoldColor = new Color(0.788f, 0.639f, 0.369f, 1f);
    private static readonly Color SelectedColor = new Color(0.957f, 0.91f, 0.8f, 1f);
    private static readonly Color NormalColor = new Color(0.882f, 0.839f, 0.745f, 0.5f);
    private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.9f);
    private static readonly Vector2 ShadowDistance = new Vector2(2f, -2f);

    [MenuItem("Tools/HUD/타이틀 화면 생성")]
    private static void Run()
    {
        if (!ConfigureImages())
            return;

        Sprite lineSprite = CreateSprite(LineSpritePath, LineTextureWidth, LineTextureHeight, LineAlphaAt);
        Sprite diamondSprite = CreateSprite(DiamondSpritePath, DiamondTextureSize, DiamondTextureSize, DiamondAlphaAt);
        Material material = CreateMaterial();
        Material burnMaterial = ScreenTransitionSetup.CreateBurnMaterial(BurnMaterialPath);
        if (material == null || burnMaterial == null)
            return;

        GameObject prefab = BuildPrefab(material, burnMaterial, lineSprite, diamondSprite);
        OpenTestScene(prefab);
        Debug.Log("[TitleScreenSetup] 타이틀 화면 프리팹과 테스트 씬을 만들었습니다.");
    }

    // ---------------- 그림 ----------------

    private static bool ConfigureImages()
    {
        bool ok = ConfigureTexture(NightTexturePath, true, TextureWrapMode.Clamp);
        ok &= ConfigureTexture(FireTexturePath, true, TextureWrapMode.Clamp);
        ok &= ConfigureTexture(FogTexturePath, false, TextureWrapMode.Repeat);
        ok &= ConfigureTexture(HazeTexturePath, false, TextureWrapMode.Repeat);
        if (!ok)
            Debug.LogError($"[TitleScreenSetup] {ImageFolder}에 배경·노이즈 그림이 없습니다.");

        return ok;
    }

    // 배경은 색 그림(sRGB), 노이즈는 데이터 그림(선형)으로 가져온다
    private static bool ConfigureTexture(string path, bool isColor, TextureWrapMode wrapMode)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            return false;

        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = isColor;
        importer.mipmapEnabled = false;
        importer.wrapMode = wrapMode;
        importer.maxTextureSize = BackgroundMaxSize;
        importer.textureCompression = isColor ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return true;
    }

    // 흰색에 투명도만 다른 그림을 만들어 스프라이트로 가져온다. 색은 Image 색으로 입힌다
    private static Sprite CreateSprite(string path, int width, int height, System.Func<float, float, float> alphaAt)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float u = (x + 0.5f) / width;
                float v = (y + 0.5f) / height;
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(alphaAt(u, v)) * byte.MaxValue);
                pixels[y * width + x] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, alpha);
            }
        }

        texture.SetPixels32(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // 선: 오른쪽 끝이 가장 진하고 왼쪽으로 갈수록 사라진다
    private static float LineAlphaAt(float u, float v)
    {
        float vertical = 1f - Mathf.Abs(v * 2f - 1f);
        return u * Mathf.SmoothStep(0f, 1f, vertical * 2f);
    }

    // 마름모: 가운데 채운 마름모 + 둘레에 옅게 퍼지는 빛
    private static float DiamondAlphaAt(float u, float v)
    {
        float distance = Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
        float core = Mathf.Clamp01((DiamondCore - distance) / DiamondEdgeSoftness);
        float glow = Mathf.Clamp01(1f - (distance - DiamondCore) / DiamondGlow) * DiamondGlowAlpha;
        return Mathf.Max(core, glow * glow);
    }

    private static Material CreateMaterial()
    {
        var shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Debug.LogError($"[TitleScreenSetup] {ShaderName} 셰이더를 찾지 못했습니다.");
            return null;
        }

        EnsureFolder(MaterialFolder);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        // 다시 만들 때마다 셰이더 기본값으로 되돌린다(GUID는 유지)
        var fresh = new Material(shader);
        EditorUtility.CopySerialized(fresh, material);
        Object.DestroyImmediate(fresh);
        material.name = Path.GetFileNameWithoutExtension(MaterialPath);
        material.SetTexture("_FireTex", AssetDatabase.LoadAssetAtPath<Texture2D>(FireTexturePath));
        material.SetTexture("_FogTex", AssetDatabase.LoadAssetAtPath<Texture2D>(FogTexturePath));
        material.SetTexture("_HazeTex", AssetDatabase.LoadAssetAtPath<Texture2D>(HazeTexturePath));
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

    private static GameObject BuildPrefab(Material material, Material burnMaterial, Sprite lineSprite, Sprite diamondSprite)
    {
        RectTransform root = CreateRect("HUD_Title", null);
        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = MatchWidthOrHeight;
        root.gameObject.AddComponent<GraphicRaycaster>();

        RectTransform background = CreateRect("Background", root);
        Stretch(background);
        RawImage backgroundImage = background.gameObject.AddComponent<RawImage>();
        backgroundImage.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(NightTexturePath);
        backgroundImage.material = material;
        backgroundImage.raycastTarget = false;
        UI_TitleBackground titleBackground = background.gameObject.AddComponent<UI_TitleBackground>();

        // 제목·선·메뉴 묶음. 시작 연출이 끝난 뒤 나타난다
        RectTransform content = CreateRect("Content", root);
        Stretch(content);
        CanvasGroup contentGroup = content.gameObject.AddComponent<CanvasGroup>();

        Font titleFont = LoadFont(TitleFontPath);
        Text title = AddLabel(content, "Title", TitleText, titleFont, TitleFontSize, TitleSpacing, TitleColor, false);
        PlaceRight((RectTransform)title.transform, -RightMargin - SpacingOverhang(TitleText, TitleSpacing), TitleY, ItemWidth * 2f, TitleHeight);
        AddShadow(title.gameObject);

        RectTransform titleLine = CreateRect("TitleLine", content);
        PlaceRight(titleLine, -RightMargin, TitleLineY, TitleLineWidth, TitleLineHeight);
        AddImage(titleLine, lineSprite, GoldColor);

        RectTransform menuRect = CreateRect("Menu", content);
        Stretch(menuRect);
        UI_TitleMenu menu = menuRect.gameObject.AddComponent<UI_TitleMenu>();
        var items = new UI_TitleMenuItem[MenuLabels.Length];
        for (int i = 0; i < MenuLabels.Length; i++)
            items[i] = BuildMenuItem(menuRect, i, titleFont, lineSprite, diamondSprite);

        var serializedMenu = new SerializedObject(menu);
        SerializedProperty itemsProperty = serializedMenu.FindProperty("_items");
        itemsProperty.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
            itemsProperty.GetArrayElementAtIndex(i).objectReferenceValue = items[i];

        serializedMenu.ApplyModifiedPropertiesWithoutUndo();

        // SETTINGS를 고르면 여는 설정 화면(MenuScreenSetup). 처음에는 꺼 두고, 열려 있는 동안 제목 · 메뉴 묶음을 가린다
        UI_SettingsPanel settings = MenuScreenSetup.BuildSettings(root, contentGroup);

        // START를 골랐을 때 저장이 있으면 여는 이어서 하기 창(MenuScreenSetup). 처음에는 꺼 둔다
        UI_ContinuePrompt continuePrompt = MenuScreenSetup.BuildContinuePrompt(root, contentGroup);

        // START를 고르면 화면을 태우는 덮개. 모든 글자 위에 그리도록 맨 마지막에 만든다
        RectTransform burnRect = CreateRect("ScreenBurn", root);
        Stretch(burnRect);
        RawImage burnImage = burnRect.gameObject.AddComponent<RawImage>();
        burnImage.material = burnMaterial;
        burnImage.raycastTarget = false;
        UI_ScreenBurn screenBurn = burnRect.gameObject.AddComponent<UI_ScreenBurn>();

        TitleFlow flow = root.gameObject.AddComponent<TitleFlow>();
        Wire(flow, "_menu", menu);
        Wire(flow, "_screenBurn", screenBurn);
        Wire(flow, "_settings", settings);
        Wire(flow, "_continuePrompt", continuePrompt);

        UI_TitleIntro intro = root.gameObject.AddComponent<UI_TitleIntro>();
        Wire(intro, "_background", titleBackground);
        Wire(intro, "_content", contentGroup);
        Wire(intro, "_menu", menu);

        EnsureFolder(PrefabFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    // 메뉴 한 줄: 글자(오른쪽 정렬) + 선택 표시(글자 왼쪽 금빛 선, 오른쪽 마름모)
    private static UI_TitleMenuItem BuildMenuItem(RectTransform parent, int index, Font font, Sprite lineSprite, Sprite diamondSprite)
    {
        string text = MenuLabels[index];
        RectTransform itemRect = CreateRect($"Item_{text}", parent);
        PlaceRight(itemRect, -RightMargin, FirstItemY - ItemGap * index, ItemWidth, ItemHeight);

        Text label = AddLabel(itemRect, "Label", text, font, MenuFontSize, MenuSpacing, Color.white, true);
        PlaceRight((RectTransform)label.transform, -SpacingOverhang(text, MenuSpacing), 0f, ItemWidth, ItemHeight);

        RectTransform marker = CreateRect("Marker", itemRect);
        Stretch(marker);
        float textWidth = label.preferredWidth + MenuSpacing * (text.Length - 1);

        RectTransform markerLine = CreateRect("Line", marker);
        PlaceRight(markerLine, -(textWidth + MarkerLineGap), 0f, MarkerLineWidth, MarkerLineHeight);
        AddImage(markerLine, lineSprite, GoldColor);

        RectTransform diamond = CreateRect("Diamond", marker);
        diamond.anchorMin = new Vector2(1f, 0.5f);
        diamond.anchorMax = new Vector2(1f, 0.5f);
        diamond.pivot = new Vector2(0.5f, 0.5f);
        diamond.sizeDelta = new Vector2(DiamondSize, DiamondSize);
        diamond.anchoredPosition = new Vector2(DiamondOffsetX, 0f);
        AddImage(diamond, diamondSprite, GoldColor);

        // 처음에는 맨 위 항목만 선택된 모습으로 둔다. 실행하면 UI_TitleMenu가 다시 정한다
        marker.gameObject.SetActive(index == 0);
        label.color = index == 0 ? SelectedColor : NormalColor;

        UI_TitleMenuItem item = itemRect.gameObject.AddComponent<UI_TitleMenuItem>();
        var serialized = new SerializedObject(item);
        serialized.FindProperty("_action").enumValueIndex = (int)MenuActions[index];
        serialized.FindProperty("_label").objectReferenceValue = label;
        serialized.FindProperty("_marker").objectReferenceValue = marker.gameObject;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return item;
    }

    // UI_LetterSpacing은 가운데를 기준으로 벌리므로, 오른쪽 정렬 글자는 마지막 글자가 이만큼 오른쪽으로 밀려난다
    private static float SpacingOverhang(string text, float spacing)
    {
        return (text.Length - 1) * spacing / 2f;
    }

    private static Text AddLabel(Transform parent, string name, string text, Font font, int fontSize, float spacing,
        Color color, bool raycastTarget)
    {
        RectTransform rect = CreateRect(name, parent);
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleRight;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = raycastTarget;
        label.color = color;
        label.text = text;

        if (!Mathf.Approximately(spacing, 0f))
        {
            UI_LetterSpacing letterSpacing = rect.gameObject.AddComponent<UI_LetterSpacing>();
            var serialized = new SerializedObject(letterSpacing);
            serialized.FindProperty("_spacing").floatValue = spacing;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        return label;
    }

    // 자간보다 뒤에 붙여야 그림자도 같이 벌어진다
    private static void AddShadow(GameObject target)
    {
        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = ShadowColor;
        shadow.effectDistance = ShadowDistance;
    }

    private static void AddImage(RectTransform rect, Sprite sprite, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
    }

    // 글꼴(Liberation Serif, SIL OFL)이 없으면 기본 글꼴을 쓴다
    private static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        if (font != null)
            return font;

        Debug.LogWarning($"[TitleScreenSetup] {path} 글꼴이 없어 기본 글꼴을 씁니다.");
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

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 부모 오른쪽 끝(세로 가운데)을 기준으로, 오른쪽 끝을 맞춰 놓는다
    private static void PlaceRight(RectTransform rect, float x, float y, float width, float height)
    {
        var anchor = new Vector2(1f, 0.5f);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    private static void Wire(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------- 테스트 씬 ----------------

    // 테스트 씬이 없으면 만들고, 있으면 연다. 지금 열린 씬에 저장하지 않은 변경이 있으면 먼저 물어본다
    private static void OpenTestScene(GameObject prefab)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            Scene existing = EditorSceneManager.OpenScene(ScenePath);
            EnsureAudioListener(existing);
            return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        cameraObject.AddComponent<AudioListener>();

        var eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<InputSystemUIInputModule>();

        PrefabUtility.InstantiatePrefab(prefab, scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    // 소리 매니저가 있는 씬에서 경고가 뜨지 않게 카메라에 AudioListener를 둔다
    private static void EnsureAudioListener(Scene scene)
    {
        if (Object.FindAnyObjectByType<AudioListener>() != null)
            return;

        Camera camera = Object.FindAnyObjectByType<Camera>();
        if (camera == null)
            return;

        camera.gameObject.AddComponent<AudioListener>();
        EditorSceneManager.SaveScene(scene);
    }
}
