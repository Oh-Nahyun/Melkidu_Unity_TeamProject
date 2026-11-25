using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 정화 보상 화면 프리팹(HUD_PurifyReward)을 만들고, 지금 열린 씬에 연결하는 에디터 전용 도구.
// 메뉴: Tools > HUD > 정화 보상 화면 생성 + 씬 연결
// - 그림: 부드러운 띠 · 금빛 선 (04.Images/UI/HUD/Purify, 코드로 그린다)
// - 프리팹: 소울류 처치 문구처럼 화면 가운데 띠 + 금빛 선 + "DAWN RETURNS"(잔상) + 구역별 스토리 한 줄(후보 3개 중 무작위).
//   제목은 장식이라 영어로 두고, 읽어야 하는 스토리 한 줄은 한국어로 쓴다
//   글꼴: 제목 08.Fonts/LiberationSerif, 스토리 08.Fonts/NanumMyeongjo (둘 다 SIL OFL)
//   글자는 실제 글자 모양 기준으로 가운데에 맞춘다 (UI_LetterSpacing)
// - 소리: 06.Sounds/UI/SFX/SFX_UI_Purify_01(받은 파일 그대로)로 Cue_UI_Purify(UI, 2D)를 만들어 제목이 떠오를 때 낸다
//   다시 실행하면 덮어쓴다(GUID 유지)
// - 씬: HUD 캔버스(웨이브 표시가 있는 캔버스) 아래에 화면을 놓고, PurifyReward(스테이지 1·2 구역)와
//   UI_PurifyRewardBinder(HUD 바인더 오브젝트)를 만들어 서로 연결한다. 이미 있으면 새로 만들지 않고 연결만 다시 한다
// 게임 빌드에는 포함되지 않는다.
public static class PurifyRewardSetup
{
    private const string PrefabPath = "Assets/03.Prefabs/UI/HUD/HUD_PurifyReward.prefab";
    private const string SpriteFolder = "Assets/04.Images/UI/HUD/Purify";
    private const string BandSpritePath = SpriteFolder + "/HUD_PurifyBand.png";
    private const string LineSpritePath = SpriteFolder + "/HUD_PurifyLine.png";
    private const string UiLayerName = "UI";
    private const string TitleFontPath = "Assets/08.Fonts/LiberationSerif/LiberationSerif-Regular.ttf";
    private const string StoryFontPath = "Assets/08.Fonts/NanumMyeongjo/NanumMyeongjo-Regular.ttf";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string RewardObjectName = "PurifyReward";
    private const string PurifySoundPath = "Assets/06.Sounds/UI/SFX/SFX_UI_Purify_01.mp3";
    private const string PurifyCueFolder = "Assets/06.Sounds/UI/Cues";
    private const string PurifyCuePath = PurifyCueFolder + "/Cue_UI_Purify.asset";
    private const string TitleText = "DAWN RETURNS";

    // 그림 크기 (픽셀)
    private const int BandTextureWidth = 1024;
    private const int BandTextureHeight = 256;
    private const int LineTextureWidth = 1024;
    private const int LineTextureHeight = 16;

    // 띠: 양 끝과 위아래가 부드럽게 사라지는 비율
    private const float BandEdgeFade = 0.3f;
    private const float BandVerticalFade = 0.26f;

    // 선: 가운데가 가장 밝고 양 끝으로 갈수록 흐려지는 정도
    private const float LineFalloff = 1.6f;

    // 배치 (1080p 기준, 화면 가운데 기준 y)
    private const float PanelOffsetY = 60f;
    private const float BandWidth = 1920f;
    private const float BandHeight = 420f;
    private const float BandAlpha = 0.95f;
    private const float LineWidth = 1460f;
    private const float LineHeight = 7f;
    private const float TopLineY = 122f;
    private const float BottomLineY = -38f;
    private const float LabelWidth = 1700f;
    private const float TitleY = 42f;
    private const float TitleHeight = 140f;
    private const int TitleFontSize = 124;
    private const float TitleSpacing = 28f;
    private const float StoryY = -88f;
    private const float StoryHeight = 48f;
    private const int StoryFontSize = 34;
    private const float StorySpacing = 2f;

    // 띠 가운데 높이: 위 금빛 선과 스토리 칸 아래 끝의 가운데
    private const float BandCenterY = (TopLineY + StoryY - StoryHeight / 2f) / 2f;

    // 제목: 바랜 금빛, 잔상: 밝은 금빛, 선: 금빛, 스토리 한 줄, 그림자
    private static readonly Color TitleColor = new Color(0.91f, 0.8f, 0.55f, 1f);
    private static readonly Color GhostColor = new Color(1f, 0.82f, 0.4f, 1f);
    private static readonly Color LineColor = new Color(0.957f, 0.784f, 0.31f, 1f);
    private static readonly Color StoryColor = new Color(0.804f, 0.749f, 0.651f, 1f);
    private static readonly Color ShadowColor = new Color(0.02f, 0.016f, 0.016f, 0.9f);
    private static readonly Vector2 ShadowDistance = new Vector2(2f, -2f);

    // 구역별 스토리 문구 후보 (정화할 때마다 하나를 무작위로 고른다)
    private static readonly string[] Stage1Stories =
    {
        "첫 번째 봉인이 부서졌다. 핏빛 하늘 너머로 새벽이 스민다.",
        "결계 하나가 무너졌다. 붉은 밤이 손아귀를 늦춘다.",
        "타락한 자들이 물러난다. 더 깊은 곳에서 무언가가 지켜보고 있다."
    };

    private static readonly string[] Stage2Stories =
    {
        "마지막 봉인이 깨졌다. 결계의 심장부에서 검은 날개가 꿈틀거린다.",
        "이제 남은 것은 타락한 수호자뿐이다.",
        "밤이 고요해졌다. 그것이 너를 기다리고 있다."
    };

    [MenuItem("Tools/HUD/정화 보상 화면 생성 + 씬 연결")]
    private static void Run()
    {
        Sprite bandSprite = CreateSprite(BandSpritePath, BandTextureWidth, BandTextureHeight, BandAlphaAt);
        Sprite lineSprite = CreateSprite(LineSpritePath, LineTextureWidth, LineTextureHeight, LineAlphaAt);
        GameObject prefab = BuildPrefab(bandSprite, lineSprite, GetOrCreatePurifyCue());
        UI_PurifyRewardPanel panel = PlacePanel(prefab);
        if (panel == null)
        {
            Debug.LogWarning("[PurifyRewardSetup] 프리팹은 만들었지만, 씬에서 HUD 캔버스(웨이브 표시가 있는 캔버스)를 찾지 못해 연결하지 않았습니다.");
            return;
        }

        PurifyReward reward = SetupReward();
        SetupBinder(reward, panel);
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        Debug.Log("[PurifyRewardSetup] 정화 보상 화면을 만들고 씬에 연결했습니다. 씬을 저장하세요.");
    }

    // ---------------- 그림 ----------------

    // 흰색에 투명도만 다른 그림을 만들어 스프라이트로 가져온다. 색은 Image 색으로 입힌다
    private static Sprite CreateSprite(string path, int width, int height, System.Func<float, float, float> alphaAt)
    {
        EnsureFolder(SpriteFolder);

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

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
            Debug.LogWarning($"[PurifyRewardSetup] {path} 스프라이트를 불러오지 못했습니다.");

        return sprite;
    }

    // 띠: 가운데가 진하고 양 끝 · 위아래로 부드럽게 사라진다
    private static float BandAlphaAt(float u, float v)
    {
        float horizontal = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / BandEdgeFade);
        float vertical = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / BandVerticalFade);
        return horizontal * vertical;
    }

    // 선: 가운데가 가장 밝고 양 끝으로 갈수록, 위아래로 갈수록 흐려진다
    private static float LineAlphaAt(float u, float v)
    {
        float horizontal = Mathf.Pow(1f - Mathf.Abs(u * 2f - 1f), LineFalloff);
        float vertical = 1f - Mathf.Abs(v * 2f - 1f);
        return horizontal * vertical;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ---------------- 소리 ----------------

    // 7초짜리라 메모리에 압축해 두고, 2D UI 소리라 모노로 바꾸지 않는다. 큐가 이미 있으면 클립만 다시 넣는다
    private static SoundCue GetOrCreatePurifyCue()
    {
        var importer = AssetImporter.GetAtPath(PurifySoundPath) as AudioImporter;
        if (importer == null)
        {
            Debug.LogWarning($"[PurifyRewardSetup] {PurifySoundPath}가 없어 소리 없이 만듭니다.");
            return null;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.7f;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = false;
        importer.SaveAndReimport();

        EnsureFolder(PurifyCueFolder);
        SoundCue cue = AssetDatabase.LoadAssetAtPath<SoundCue>(PurifyCuePath);
        bool isNew = cue == null;
        if (isNew)
        {
            cue = ScriptableObject.CreateInstance<SoundCue>();
            AssetDatabase.CreateAsset(cue, PurifyCuePath);
        }

        var serialized = new SerializedObject(cue);
        SerializedProperty clips = serialized.FindProperty("_clips");
        clips.arraySize = 1;
        clips.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(PurifySoundPath);

        if (isNew)
        {
            serialized.FindProperty("_category").enumValueIndex = (int)SoundCategory.UI;
            serialized.FindProperty("_volume").floatValue = 0.7f;
            serialized.FindProperty("_pitchRange").vector2Value = Vector2.one;
            serialized.FindProperty("_spatialBlend").floatValue = 0f;
            serialized.FindProperty("_priority").intValue = 32;
            serialized.FindProperty("_maxInstances").intValue = 1;
            serialized.FindProperty("_cooldown").floatValue = 1f;
            serialized.FindProperty("_loop").boolValue = false;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cue);
        AssetDatabase.SaveAssets();
        return cue;
    }

    // ---------------- 프리팹 ----------------

    private static GameObject BuildPrefab(Sprite bandSprite, Sprite lineSprite, SoundCue purifyCue)
    {
        RectTransform root = CreateRect("HUD_PurifyReward", null);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        RectTransform content = CreateRect("Content", root);
        PlaceCenter(content, 0f, PanelOffsetY, BandWidth, BandHeight);

        // 띠는 위 금빛 선부터 스토리 한 줄 아래까지의 가운데에 둔다. 진한 부분이 제목과 스토리를 고르게 덮는다
        RectTransform band = CreateRect("Band", content);
        PlaceCenter(band, 0f, BandCenterY, BandWidth, BandHeight);
        AddImage(band, bandSprite, Color.black, BandAlpha);

        RectTransform topLine = CreateRect("TopLine", content);
        PlaceCenter(topLine, 0f, TopLineY, LineWidth, LineHeight);
        AddImage(topLine, lineSprite, LineColor, 1f);

        RectTransform bottomLine = CreateRect("BottomLine", content);
        PlaceCenter(bottomLine, 0f, BottomLineY, LineWidth, LineHeight);
        AddImage(bottomLine, lineSprite, LineColor, 1f);

        Font titleFont = LoadFont(TitleFontPath);
        Text ghost = AddLabel(content, "TitleGhost", TitleY, TitleHeight, TitleFontSize, TitleSpacing, titleFont,
            GhostColor, TitleText, false);
        Text title = AddLabel(content, "Title", TitleY, TitleHeight, TitleFontSize, TitleSpacing, titleFont,
            TitleColor, TitleText, true);

        RectTransform details = CreateRect("Details", content);
        PlaceCenter(details, 0f, 0f, BandWidth, BandHeight);
        CanvasGroup detailGroup = details.gameObject.AddComponent<CanvasGroup>();
        detailGroup.alpha = 0f;
        Text storyLabel = AddLabel(details, "Story", StoryY, StoryHeight, StoryFontSize, StorySpacing,
            LoadFont(StoryFontPath), StoryColor, Stage1Stories[0], true);

        UI_PurifyRewardPanel panel = root.gameObject.AddComponent<UI_PurifyRewardPanel>();
        Wire(panel, "_canvasGroup", group);
        Wire(panel, "_band", band);
        Wire(panel, "_topLine", topLine);
        Wire(panel, "_bottomLine", bottomLine);
        Wire(panel, "_titleLabel", title);
        Wire(panel, "_titleGhost", ghost);
        Wire(panel, "_detailGroup", detailGroup);
        Wire(panel, "_storyLabel", storyLabel);
        Wire(panel, "_showSound", purifyCue);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    private static void AddImage(RectTransform rect, Sprite sprite, Color color, float alpha)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = new Color(color.r, color.g, color.b, alpha);
        image.raycastTarget = false;
    }

    // 글꼴(Liberation Serif, SIL OFL)이 없으면 기본 글꼴을 쓴다
    private static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        if (font != null)
            return font;

        Debug.LogWarning($"[PurifyRewardSetup] {path} 글꼴이 없어 기본 글꼴을 씁니다.");
        return Resources.GetBuiltinResource<Font>(LegacyFontName);
    }

    // 자간은 그림자보다 먼저 붙여야 그림자도 같이 벌어진다
    private static Text AddLabel(Transform parent, string name, float y, float height, int fontSize, float spacing,
        Font font, Color color, string text, bool hasShadow)
    {
        RectTransform rect = CreateRect(name, parent);
        PlaceCenter(rect, 0f, y, LabelWidth, height);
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
        serialized.FindProperty("_centerHorizontally").boolValue = true;
        serialized.FindProperty("_centerVertically").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        if (hasShadow)
        {
            Shadow shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = ShadowDistance;
        }

        return label;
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
    private static void PlaceCenter(RectTransform rect, float x, float y, float width, float height)
    {
        var center = new Vector2(0.5f, 0.5f);
        rect.anchorMin = center;
        rect.anchorMax = center;
        rect.pivot = center;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    // ---------------- 씬 연결 ----------------

    // HUD 캔버스 아래에 화면을 하나 둔다. 이미 있으면 그것을 쓴다
    private static UI_PurifyRewardPanel PlacePanel(GameObject prefab)
    {
        UI_PurifyRewardPanel existing = Object.FindAnyObjectByType<UI_PurifyRewardPanel>(FindObjectsInactive.Include);
        if (existing != null)
            return existing;

        UI_WaveIndicator waveIndicator = Object.FindAnyObjectByType<UI_WaveIndicator>(FindObjectsInactive.Include);
        Canvas canvas = waveIndicator != null ? waveIndicator.GetComponentInParent<Canvas>(true) : null;
        if (canvas == null)
            return null;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
        Undo.RegisterCreatedObjectUndo(instance, "정화 보상 화면 배치");
        return instance.GetComponent<UI_PurifyRewardPanel>();
    }

    // 스테이지 1·2 구역에 보상을 연결한다. 보스 구역은 넣지 않는다
    private static PurifyReward SetupReward()
    {
        PurifyReward reward = Object.FindAnyObjectByType<PurifyReward>(FindObjectsInactive.Include);
        if (reward == null)
        {
            var gameObject = new GameObject(RewardObjectName);
            Undo.RegisterCreatedObjectUndo(gameObject, "정화 보상 추가");
            reward = gameObject.AddComponent<PurifyReward>();
        }

        var serialized = new SerializedObject(reward);
        serialized.FindProperty("_playerHealth").objectReferenceValue = Object.FindAnyObjectByType<PlayerHealth>();

        SerializedProperty rewards = serialized.FindProperty("_zoneRewards");
        rewards.arraySize = 0;
        AddZoneReward(rewards, FindBattleZone(StageZoneId.Stage1), Stage1Stories);
        AddZoneReward(rewards, FindBattleZone(StageZoneId.Stage2), Stage2Stories);
        serialized.ApplyModifiedProperties();
        return reward;
    }

    private static void AddZoneReward(SerializedProperty rewards, BattleZone zone, string[] storyLines)
    {
        if (zone == null)
            return;

        int index = rewards.arraySize;
        rewards.arraySize++;
        SerializedProperty element = rewards.GetArrayElementAtIndex(index);
        element.FindPropertyRelative("_zone").objectReferenceValue = zone;
        SerializedProperty lines = element.FindPropertyRelative("_storyLines");
        lines.arraySize = storyLines.Length;
        for (int i = 0; i < storyLines.Length; i++)
            lines.GetArrayElementAtIndex(i).stringValue = storyLines[i];
    }

    // 그 구역의 웨이브 시작 영역에 붙은 BattleZone
    private static BattleZone FindBattleZone(StageZoneId zoneId)
    {
        foreach (WaveStartArea area in Object.FindObjectsByType<WaveStartArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (area.Zone == null || area.Zone.ZoneId != zoneId)
                continue;

            BattleZone battleZone = area.GetComponent<BattleZone>();
            if (battleZone != null)
                return battleZone;
        }

        Debug.LogWarning($"[PurifyRewardSetup] {zoneId} 구역의 BattleZone을 찾지 못했습니다.");
        return null;
    }

    // 다른 HUD 바인더가 있는 오브젝트에 함께 붙인다
    private static void SetupBinder(PurifyReward reward, UI_PurifyRewardPanel panel)
    {
        UI_PurifyRewardBinder binder = Object.FindAnyObjectByType<UI_PurifyRewardBinder>(FindObjectsInactive.Include);
        if (binder == null)
        {
            UI_PlayerHudBinder hudBinder = Object.FindAnyObjectByType<UI_PlayerHudBinder>(FindObjectsInactive.Include);
            GameObject host = hudBinder != null ? hudBinder.gameObject : reward.gameObject;
            binder = Undo.AddComponent<UI_PurifyRewardBinder>(host);
        }

        Wire(binder, "_purifyReward", reward);
        Wire(binder, "_panel", panel);
    }

    private static void Wire(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
        {
            Debug.LogError($"[PurifyRewardSetup] {target.GetType().Name}.{field} 필드를 찾지 못했습니다.");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }
}
