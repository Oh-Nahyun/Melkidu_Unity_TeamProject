using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 엔딩 화면 프리팹(HUD_EndingScreen)을 만드는 에디터 전용 도구.
// 메뉴: Tools > HUD > 엔딩 화면 생성
// - 그림: 기록 사이 세로선(Ending_Divider)을 코드로 그린다. 제목·기록 뒤 그을린 띠(Ending_ScorchTitle · Ending_ScorchStats)는
//   웨이브 표시의 그을림과 같은 질감으로 미리 그려 둔 그림을 쓰고, 여기서는 스프라이트 가져오기 설정만 맞춘다
// - 머티리얼: 09.Materials/UI/Ending의 Ending_Text(글자·선)·Ending_Scorch(그을린 띠, 불씨 깜빡임). 둘 다 HUD/Ending Reveal 셰이더
//   Ending_Burn(타이틀로 넘어갈 때 화면을 태우는 덮개). 사망 화면과 같은 HUD/Death Screen 셰이더를 쓰고, 타기 전에는 투명하게 둔다
// - 화면 분위기는 보스 처치 때 나오는 스테이지 클리어 연출을 그대로 쓰므로, 프리팹에는 문구만 넣는다
// - 프리팹: 그을린 띠 2개 + 제목 "DAWN BREAKS" + 선·마름모 + 마무리 문장 + 플레이 기록 4칸 + "PRESS ANY KEY TO RETURN TO TITLE" + 불길 덮개 + PlayRecord + EndingFlow. 다시 실행하면 덮어쓴다(GUID 유지)
//   선·마름모 그림은 타이틀 화면 것(04.Images/UI/Title)을 쓰므로 타이틀 화면 생성을 먼저 한 번 해야 한다
// - 지금 열린 씬에 StageRespawn이 있고 엔딩 화면이 없으면 프리팹을 하나 놓는다. 보스 구역(보스 프리팹이 들어 있는 BattleZone)을 찾아
//   EndingFlow의 마지막 구역으로 넣는다(씬 저장은 직접 한다)
// 게임 빌드에는 포함되지 않는다.
public static class EndingScreenSetup
{
    private const string ImageFolder = "Assets/04.Images/UI/Ending";
    private const string DividerSpritePath = ImageFolder + "/Ending_Divider.png";
    private const string ScorchTitlePath = ImageFolder + "/Ending_ScorchTitle.png";
    private const string ScorchStatsPath = ImageFolder + "/Ending_ScorchStats.png";
    private const string BurnNoisePath = "Assets/04.Images/UI/HUD/Common/HUD_BurnNoise.png";
    private const string MaterialFolder = "Assets/09.Materials/UI/Ending";
    private const string TextMaterialPath = MaterialFolder + "/Ending_Text.mat";
    private const string ScorchMaterialPath = MaterialFolder + "/Ending_Scorch.mat";
    private const string RevealShaderName = "HUD/Ending Reveal";
    private const string BurnMaterialPath = MaterialFolder + "/Ending_Burn.mat";
    private const string BurnShaderName = "HUD/Death Screen";
    private const string ScorchNamePrefix = "Scorch";
    private const string HeaderName = "Header";

    // 그을린 띠는 넓고 어두워서 글자만큼 달아오르면 주황 덩어리로 보인다. 짧고 약하게 달아오르게 한다
    private const float ScorchHotStrength = 0.3f;
    private const float ScorchCoolWidth = 0.15f;
    private const string StatsName = "Stats";
    private const string LineSpritePath = "Assets/04.Images/UI/Title/Title_Line.png";
    private const string DiamondSpritePath = "Assets/04.Images/UI/Title/Title_Diamond.png";
    private const string PrefabFolder = "Assets/03.Prefabs/UI/Ending";
    private const string PrefabPath = PrefabFolder + "/HUD_EndingScreen.prefab";
    private const string FontPath = "Assets/08.Fonts/LiberationSerif/LiberationSerif-Regular.ttf";
    private const string ItalicFontPath = "Assets/08.Fonts/LiberationSerif/LiberationSerif-Italic.ttf";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string UiLayerName = "UI";
    private const string TitleText = "DAWN BREAKS";
    private const string HintText = "PRESS ANY KEY TO RETURN TO TITLE";
    private const string EpilogueText = "The night claimed many. It did not claim you.";

    // 기록 칸 이름(왼쪽부터). 숫자는 UI_EndingScreen이 같은 순서의 칸에 넣는다
    private static readonly string[] StatLabels = { "CLEAR TIME", "PARRIES", "GROGGY", "DEATHS" };
    private static readonly string[] StatFields = { "_clearTimeText", "_parryText", "_groggyText", "_deathText" };
    private static readonly string[] StatSamples = { "24:31", "187", "42", "3" };
    private const string BossPrefabField = "_bossPrefab";

    // 사망 화면(100)보다도 위에 그린다
    private const int SortingOrder = 110;

    // 그림 크기 (픽셀)
    private const int DividerTextureWidth = 4;
    private const int DividerTextureHeight = 128;

    // 배치 (1080p 기준, 화면 가운데 기준)
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float MatchWidthOrHeight = 0.5f;
    private const float TextBoxWidth = 1800f;
    private const float TitleY = 230f;
    private const float TitleHeight = 150f;
    private const int TitleFontSize = 120;
    private const float TitleSpacing = 30f;
    private const float RuleY = 139f;
    private const float RuleLineWidth = 220f;
    private const float RuleLineHeight = 2f;
    private const float RuleGap = 27f;
    private const float DiamondSize = 22f;
    private const float EpilogueY = 83f;
    private const float EpilogueHeight = 50f;
    private const int EpilogueFontSize = 30;
    private const float EpilogueSpacing = 1f;
    private const float StatColumnWidth = 250f;
    private const float StatValueY = -26f;
    private const float StatValueHeight = 80f;
    private const int StatValueFontSize = 60;
    private const float StatValueSpacing = 3f;
    private const float StatLabelY = -77f;
    private const float StatLabelHeight = 30f;
    private const int StatLabelFontSize = 18;
    private const float StatLabelSpacing = 5f;
    private const float DividerY = -41f;
    private const float DividerWidth = 2f;
    private const float DividerHeight = 96f;
    private const float ScorchTitleY = 230f;
    private const float ScorchTitleWidth = 1500f;
    private const float ScorchTitleHeight = 240f;
    // 기록 띠는 기록 묶음(숫자 위 ~ 이름 아래)의 가운데, 세로선과 같은 높이에 둔다
    private const float ScorchStatsY = -41f;
    private const float ScorchStatsWidth = 1300f;
    private const float ScorchStatsHeight = 200f;
    private const float HintY = -275f;
    private const float HintHeight = 50f;
    private const int HintFontSize = 26;
    private const float HintSpacing = 8f;

    private static readonly Color TextColor = new Color(1f, 0.957f, 0.863f, 1f);
    private static readonly Color RuleColor = new Color(1f, 0.863f, 0.627f, 0.95f);
    private static readonly Color EpilogueColor = new Color(1f, 0.949f, 0.863f, 0.82f);
    private static readonly Color StatLabelColor = new Color(1f, 0.922f, 0.784f, 0.6f);
    private static readonly Color DividerColor = new Color(1f, 0.863f, 0.627f, 0.55f);
    // 그을린 띠는 90% 불투명도로 깔아 뒤 장면이 아주 살짝 비치게 한다
    private static readonly Color ScorchColor = new Color(1f, 1f, 1f, 0.9f);
    private static readonly Color HintColor = new Color(1f, 0.941f, 0.843f, 0.85f);
    private static readonly Color DiamondColor = new Color(0.788f, 0.639f, 0.369f, 1f);
    private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.55f);
    private static readonly Vector2 ShadowDistance = new Vector2(0f, -2f);

    [MenuItem("Tools/HUD/엔딩 화면 생성")]
    private static void Run()
    {
        Sprite lineSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LineSpritePath);
        Sprite diamondSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DiamondSpritePath);
        if (lineSprite == null || diamondSprite == null)
        {
            Debug.LogError("[EndingScreenSetup] 선·마름모 그림이 없습니다. Tools > HUD > 타이틀 화면 생성을 먼저 실행하세요.");
            return;
        }

        EnsureFolder(ImageFolder);
        Sprite dividerSprite = CreateSprite(DividerSpritePath, DividerTextureWidth, DividerTextureHeight, DividerAlphaAt);
        Sprite scorchTitle = ConfigureSprite(ScorchTitlePath);
        Sprite scorchStats = ConfigureSprite(ScorchStatsPath);
        if (scorchTitle == null || scorchStats == null)
        {
            Debug.LogError($"[EndingScreenSetup] {ImageFolder}에 그을린 띠 그림이 없습니다.");
            return;
        }

        Material textMaterial = CreateRevealMaterial(TextMaterialPath, false);
        Material scorchMaterial = CreateRevealMaterial(ScorchMaterialPath, true);
        Material burnMaterial = CreateBurnMaterial();
        if (textMaterial == null || scorchMaterial == null || burnMaterial == null)
            return;

        GameObject prefab = BuildPrefab(lineSprite, diamondSprite, dividerSprite, scorchTitle, scorchStats, textMaterial, scorchMaterial,
            burnMaterial);
        PlaceInOpenScene(prefab);
        Debug.Log("[EndingScreenSetup] 엔딩 화면 프리팹을 만들었습니다.");
    }

    // ---------------- 그림 ----------------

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

    // 드러나는 머티리얼. 다시 만들 때마다 셰이더 기본값으로 되돌린다(GUID 유지)
    private static Material CreateRevealMaterial(string path, bool emberFlicker)
    {
        Shader shader = Shader.Find(RevealShaderName);
        if (shader == null)
        {
            Debug.LogError($"[EndingScreenSetup] {RevealShaderName} 셰이더를 찾지 못했습니다.");
            return null;
        }

        EnsureFolder(MaterialFolder);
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
        material.SetTexture("_BurnNoise", AssetDatabase.LoadAssetAtPath<Texture2D>(BurnNoisePath));
        material.SetFloat("_EmberFlicker", emberFlicker ? 1f : 0f);
        if (emberFlicker)
        {
            material.SetFloat("_HotStrength", ScorchHotStrength);
            material.SetFloat("_CoolWidth", ScorchCoolWidth);
        }

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    // 불길 덮개 머티리얼. 사망 화면 배경과 같은 셰이더로, 타기 전 덮개·가장자리 기운·글자 뒤 띠·불똥을 모두 꺼서 투명하게 두고
    // 탄 자리(까맣게 그을린 화면 · 아래쪽 붉은 빛 · 불똥)만 보이게 한다. 다시 만들 때마다 셰이더 기본값에서 시작한다(GUID 유지)
    private static Material CreateBurnMaterial()
    {
        Shader shader = Shader.Find(BurnShaderName);
        if (shader == null)
        {
            Debug.LogError($"[EndingScreenSetup] {BurnShaderName} 셰이더를 찾지 못했습니다.");
            return null;
        }

        EnsureFolder(MaterialFolder);
        Material material = AssetDatabase.LoadAssetAtPath<Material>(BurnMaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, BurnMaterialPath);
        }

        var fresh = new Material(shader);
        EditorUtility.CopySerialized(fresh, material);
        Object.DestroyImmediate(fresh);
        material.name = Path.GetFileNameWithoutExtension(BurnMaterialPath);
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

    // 묶음 안의 Graphic에 드러나는 머티리얼을 넣는다. 이름이 Scorch로 시작하면 그을린 띠용을 쓴다
    private static void ApplyRevealMaterials(Transform group, Material textMaterial, Material scorchMaterial)
    {
        foreach (Graphic graphic in group.GetComponentsInChildren<Graphic>(true))
            graphic.material = graphic.name.StartsWith(ScorchNamePrefix) ? scorchMaterial : textMaterial;
    }

    // 미리 그려 둔 그림을 UI 스프라이트로 가져온다
    private static Sprite ConfigureSprite(string path)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // 세로선: 가운데가 진하고 위아래 끝으로 갈수록 사라진다
    private static float DividerAlphaAt(float u, float v)
    {
        return Mathf.Sin(v * Mathf.PI);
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

    private static GameObject BuildPrefab(Sprite lineSprite, Sprite diamondSprite, Sprite dividerSprite, Sprite scorchTitle,
        Sprite scorchStats, Material textMaterial, Material scorchMaterial, Material burnMaterial)
    {
        RectTransform root = CreateRect("HUD_EndingScreen", null);
        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = MatchWidthOrHeight;
        root.gameObject.AddComponent<CanvasGroup>();

        // 제목 묶음. 그을린 띠 · 제목 · 선 · 마무리 문장이 함께 드러난다
        RectTransform header = CreateRect(HeaderName, root);
        StretchFull(header);

        // 제목 뒤 그을린 띠. 글자보다 먼저 만들어 뒤에 그린다
        RectTransform titleScorch = CreateRect("ScorchTitle", header);
        Place(titleScorch, 0f, ScorchTitleY, ScorchTitleWidth, ScorchTitleHeight);
        AddImage(titleScorch, scorchTitle, ScorchColor, false);

        Font font = LoadFont(FontPath);
        Text title = AddLabel(header, "Title", TitleText, font, TitleFontSize, TitleSpacing, TextColor);
        Place((RectTransform)title.transform, 0f, TitleY, TextBoxWidth, TitleHeight);

        // 선 그림은 오른쪽 끝이 진하므로, 왼쪽 선은 그대로 두고 오른쪽 선은 뒤집어 둘 다 가운데 쪽이 진하게 한다
        float lineX = RuleGap + RuleLineWidth / 2f;
        RectTransform leftLine = CreateRect("RuleLeft", header);
        Place(leftLine, -lineX, RuleY, RuleLineWidth, RuleLineHeight);
        AddImage(leftLine, lineSprite, RuleColor, false);

        RectTransform rightLine = CreateRect("RuleRight", header);
        Place(rightLine, lineX, RuleY, RuleLineWidth, RuleLineHeight);
        rightLine.localScale = new Vector3(-1f, 1f, 1f);
        AddImage(rightLine, lineSprite, RuleColor, false);

        RectTransform ruleDiamond = CreateRect("RuleDiamond", header);
        Place(ruleDiamond, 0f, RuleY, DiamondSize, DiamondSize);
        AddImage(ruleDiamond, diamondSprite, DiamondColor, false);

        Text epilogue = AddLabel(header, "Epilogue", EpilogueText, LoadFont(ItalicFontPath), EpilogueFontSize, EpilogueSpacing, EpilogueColor);
        Place((RectTransform)epilogue.transform, 0f, EpilogueY, TextBoxWidth, EpilogueHeight);

        Text[] statValues = BuildStats(root, font, dividerSprite, scorchStats, out RectTransform stats);
        ApplyRevealMaterials(header, textMaterial, scorchMaterial);
        ApplyRevealMaterials(stats, textMaterial, scorchMaterial);

        Text hint = AddLabel(root, "Hint", HintText, font, HintFontSize, HintSpacing, HintColor);
        Place((RectTransform)hint.transform, 0f, HintY, TextBoxWidth, HintHeight);

        // 타이틀로 넘어갈 때 화면을 태우는 덮개. 모든 글자 위에 그리도록 맨 마지막에 만든다
        RectTransform burnRect = CreateRect("BurnOverlay", root);
        StretchFull(burnRect);
        RawImage burnOverlay = burnRect.gameObject.AddComponent<RawImage>();
        burnOverlay.material = burnMaterial;
        burnOverlay.raycastTarget = false;

        UI_EndingScreen screen = root.gameObject.AddComponent<UI_EndingScreen>();
        var serialized = new SerializedObject(screen);
        serialized.FindProperty("_header").objectReferenceValue = header;
        serialized.FindProperty("_stats").objectReferenceValue = stats;
        for (int i = 0; i < StatFields.Length; i++)
            serialized.FindProperty(StatFields[i]).objectReferenceValue = statValues[i];

        serialized.FindProperty("_hint").objectReferenceValue = hint;
        serialized.FindProperty("_burnOverlay").objectReferenceValue = burnOverlay;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PlayRecord record = root.gameObject.AddComponent<PlayRecord>();
        EndingFlow flow = root.gameObject.AddComponent<EndingFlow>();
        var serializedFlow = new SerializedObject(flow);
        serializedFlow.FindProperty("_endingScreen").objectReferenceValue = screen;
        serializedFlow.FindProperty("_playRecord").objectReferenceValue = record;
        serializedFlow.ApplyModifiedPropertiesWithoutUndo();

        EnsureFolder(PrefabFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    // 플레이 기록 4칸: 뒤에 그을린 띠, 큰 숫자 + 아래 작은 이름, 칸 사이에 세로선. 숫자 칸을 왼쪽부터 돌려준다
    private static Text[] BuildStats(RectTransform parent, Font font, Sprite dividerSprite, Sprite scorchSprite,
        out RectTransform statsRect)
    {
        statsRect = CreateRect(StatsName, parent);
        StretchFull(statsRect);

        // 기록 뒤 그을린 띠. 기록과 함께 나타난다
        RectTransform scorch = CreateRect("Scorch", statsRect);
        Place(scorch, 0f, ScorchStatsY, ScorchStatsWidth, ScorchStatsHeight);
        AddImage(scorch, scorchSprite, ScorchColor, false);

        var values = new Text[StatLabels.Length];
        float firstX = -StatColumnWidth * (StatLabels.Length - 1) / 2f;
        for (int i = 0; i < StatLabels.Length; i++)
        {
            float x = firstX + StatColumnWidth * i;
            values[i] = AddLabel(statsRect, $"Value_{StatLabels[i]}", StatSamples[i], font, StatValueFontSize, StatValueSpacing, TextColor);
            Place((RectTransform)values[i].transform, x, StatValueY, StatColumnWidth, StatValueHeight);

            Text label = AddLabel(statsRect, $"Label_{StatLabels[i]}", StatLabels[i], font, StatLabelFontSize, StatLabelSpacing, StatLabelColor);
            Place((RectTransform)label.transform, x, StatLabelY, StatColumnWidth, StatLabelHeight);

            if (i == 0)
                continue;

            RectTransform divider = CreateRect($"Divider_{i}", statsRect);
            Place(divider, x - StatColumnWidth / 2f, DividerY, DividerWidth, DividerHeight);
            AddImage(divider, dividerSprite, DividerColor, false);
        }

        return values;
    }

    private static Text AddLabel(Transform parent, string name, string text, Font font, int fontSize, float spacing,
        Color color)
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
        label.text = text;

        UI_LetterSpacing letterSpacing = rect.gameObject.AddComponent<UI_LetterSpacing>();
        var serialized = new SerializedObject(letterSpacing);
        serialized.FindProperty("_spacing").floatValue = spacing;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // 자간보다 뒤에 붙여야 그림자도 같이 벌어진다
        Shadow shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = ShadowColor;
        shadow.effectDistance = ShadowDistance;
        return label;
    }

    private static void AddImage(RectTransform rect, Sprite sprite, Color color, bool raycastTarget)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycastTarget;
    }

    // 글꼴(Liberation Serif, SIL OFL)이 없으면 기본 글꼴을 쓴다
    private static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        if (font != null)
            return font;

        Debug.LogWarning($"[EndingScreenSetup] {path} 글꼴이 없어 기본 글꼴을 씁니다.");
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

    // 부모를 꽉 채운다
    private static void StretchFull(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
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

    // 열린 씬에 StageRespawn이 있는데 엔딩 화면이 없으면 하나 놓고, 보스 구역을 맞춘다
    private static void PlaceInOpenScene(GameObject prefab)
    {
        if (Object.FindAnyObjectByType<StageRespawn>() == null)
            return;

        if (Object.FindAnyObjectByType<UI_EndingScreen>(FindObjectsInactive.Include) != null)
            return;

        Scene scene = SceneManager.GetActiveScene();
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        BattleZone bossZone = FindBossZone();
        if (bossZone != null)
        {
            var serializedFlow = new SerializedObject(instance.GetComponent<EndingFlow>());
            serializedFlow.FindProperty("_finalZone").objectReferenceValue = bossZone;
            serializedFlow.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        string zoneName = bossZone != null ? bossZone.name : "없음(모든 구역을 지켜봄)";
        Debug.Log($"[EndingScreenSetup] {scene.name} 씬에 엔딩 화면을 놓았습니다. 마지막 구역: {zoneName}. 씬을 저장하세요.");
    }

    // 보스 프리팹이 들어 있는 BattleZone
    private static BattleZone FindBossZone()
    {
        foreach (BattleZone zone in Object.FindObjectsByType<BattleZone>(FindObjectsSortMode.None))
        {
            SerializedProperty bossPrefab = new SerializedObject(zone).FindProperty(BossPrefabField);
            if (bossPrefab != null && bossPrefab.objectReferenceValue != null)
                return zone;
        }

        return null;
    }
}
