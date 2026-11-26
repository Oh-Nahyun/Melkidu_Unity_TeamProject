using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// 일시정지 메뉴와 타이틀 설정 화면을 만드는 에디터 전용 도구.
// 메뉴: Tools > HUD > 일시정지 · 설정 화면 생성
// - 그림: 04.Images/UI/Menu에 띠 · 금빛 선 · 빛 띠 · 마름모 · 키캡 · 테두리 · 화살표 · 원 · 마우스 그림을 코드로 그린다 (흰색 + 투명도, 색은 Image 색)
// - 일시정지: 03.Prefabs/UI/Menu/HUD_PauseMenu (가운데 띠 메뉴 · 조작법 · 설정 · 종료 확인 · 계속하기 카운트다운).
//   지금 열린 씬이 게임 씬이면(타이틀이 아니면) 프리팹을 두고, 엔딩 화면을 "열지 않을 화면"으로 연결한다. EventSystem이 없으면 만든다.
//   이어하기 저장 · 불러오기(StageProgress)도 씬에 없으면 만든다
// - 일시정지 메뉴에는 마지막 저장 지점 줄, 타이틀로 확인 창, 종료 확인 창의 이어하기 안내가 들어간다 (내용은 실행 중에 채운다)
// - 타이틀: HUD_Title 프리팹 안에 Settings(가운데 띠, 마스터 · BGM · 효과음 0 ~ 10단계)와
//   ContinuePrompt(이어서 하시겠습니까? · 처음부터 다시 할까요?)를 만들어 넣고 TitleFlow에 연결한다.
//   타이틀 화면 생성(TitleScreenSetup)도 같은 함수(BuildSettings · BuildContinuePrompt)로 만든다
// - 글꼴: 한글은 08.Fonts/NanumMyeongjo (나눔명조), 영문 · 숫자는 08.Fonts/LiberationSerif (모두 SIL OFL)
// - 글자는 UI_LetterSpacing으로 자간을 주고, 가운데 맞춤 글자는 그려지는 글자 모양 기준으로 가로 · 세로 가운데에 맞춘다
// 다시 실행하면 그림 · 프리팹을 덮어쓴다(GUID 유지). 게임 빌드에는 포함되지 않는다.
public static class MenuScreenSetup
{
    private const string SpriteFolder = "Assets/04.Images/UI/Menu";
    private const string PrefabFolder = "Assets/03.Prefabs/UI/Menu";
    private const string PausePrefabPath = PrefabFolder + "/HUD_PauseMenu.prefab";
    private const string TitlePrefabPath = "Assets/03.Prefabs/UI/Title/HUD_Title.prefab";
    private const string KoreanBoldFontPath = "Assets/08.Fonts/NanumMyeongjo/NanumMyeongjo-Bold.ttf";
    private const string KoreanRegularFontPath = "Assets/08.Fonts/NanumMyeongjo/NanumMyeongjo-Regular.ttf";
    private const string LatinFontPath = "Assets/08.Fonts/LiberationSerif/LiberationSerif-Regular.ttf";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string UiLayerName = "UI";
    private const string SettingsName = "Settings";
    private const string ContinuePromptName = "ContinuePrompt";
    private const string TitleContentName = "Content";
    private const string TitleBurnName = "ScreenBurn";

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float MatchWidthOrHeight = 0.5f;
    private const int PauseSortingOrder = 30;

    // 일시정지 메뉴 (1080p 기준 px, 화면 가운데가 0)
    // 띠는 위아래 끝 18%가 흐려지므로, 머리글(PAUSED)부터 마지막 칸(게임 종료)까지 진한 부분에 들도록 넉넉히 잡는다
    private const float MenuBandHeight = 760f;
    private const float MenuLineWidth = 1400f;
    private const float MenuItemWidth = 520f;
    private const float MenuItemHeight = 64f;
    private const float MenuFirstItemY = 48f;
    private const float LastSaveY = 106f;
    private const float MenuItemGap = 72f;
    // 아래 선(-MenuBandHeight / 2)에서 83px 아래
    private const float HintY = -463f;

    // 조작법
    private const float ControlsBandHeight = 860f;
    private const float ControlsLineWidth = 1520f;
    private const float ControlsColumnWidth = 610f;
    private const float ControlsLeftColumnX = -670f;
    private const float ControlsRightColumnX = 60f;
    private const float ControlsFirstRowY = 148f;
    private const float ControlsRowHeight = 68f;
    private const float ControlsNameWidth = 200f;
    private const float ControlsKeysX = 228f;
    private const float KeyCapHeight = 46f;
    private const float KeyCapMinWidth = 50f;
    private const float KeyCapPadding = 24f;
    private const float PartGap = 10f;

    // 확인 창 (타이틀로 · 게임 종료 · 이어서 하기 · 처음부터)
    private const float ConfirmBandHeight = 400f;
    private const float PromptBandHeight = 420f;
    private const float ConfirmLineWidth = 1080f;
    private const float ConfirmCategoryY = 141f;
    private const float ConfirmTitleY = 88f;
    private const float ConfirmBodyY = 10f;
    private const float ConfirmBodyHeight = 76f;
    private const float ConfirmButtonY = -101f;
    private const float ConfirmButtonWidth = 260f;
    private const float PromptButtonWidth = 280f;
    private const float ConfirmButtonHeight = 64f;
    private const float ConfirmButtonGap = 40f;

    // 카운트다운
    private const float RingSize = 300f;

    // 설정
    private const float SettingsBandHeight = 540f;
    private const float SettingsLineWidth = 1320f;
    private const float SettingsRowWidth = 900f;
    private const float SettingsRowHeight = 80f;
    private const float SettingsFirstRowY = 56f;
    private const float SettingsRowGap = 90f;
    private const float SettingsLabelX = -355f;
    private const float SettingsLabelWidth = 190f;
    private const float SettingsDecreaseX = -220f;
    private const float SettingsIncreaseX = 340f;
    private const float SettingsArrowSize = 44f;
    private const float SettingsFirstPipX = -156f;
    private const float SettingsPipGap = 48f;
    private const float SettingsPipCellHeight = 60f;
    private const float SettingsPipSize = 20f;
    private const float SettingsValueX = 405f;
    private const float SettingsHintY = -393f;

    private static readonly Color Gold = new Color(0.788f, 0.639f, 0.369f, 1f);
    private static readonly Color BrightGold = new Color(0.91f, 0.78f, 0.494f, 1f);
    private static readonly Color HeaderColor = new Color(0.922f, 0.875f, 0.769f, 1f);
    private static readonly Color SelectedColor = new Color(0.957f, 0.91f, 0.8f, 1f);
    private static readonly Color NormalColor = new Color(0.882f, 0.839f, 0.745f, 0.55f);
    private static readonly Color SubColor = new Color(0.882f, 0.839f, 0.745f, 0.72f);
    private static readonly Color DangerNormalColor = new Color(0.851f, 0.341f, 0.298f, 0.8f);
    private static readonly Color DangerSelectedColor = new Color(0.961f, 0.443f, 0.38f, 1f);
    private static readonly Color DangerLineColor = new Color(0.722f, 0.282f, 0.247f, 1f);
    private static readonly Color BandColor = new Color(0.024f, 0.024f, 0.035f, 0.94f);
    private static readonly Color DangerBandColor = new Color(0.04f, 0.02f, 0.024f, 0.96f);
    private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.5f);
    private static readonly Color DeepDimColor = new Color(0f, 0f, 0f, 0.68f);
    private static readonly Color VignetteColor = new Color(0f, 0f, 0f, 0.85f);
    private static readonly Color HighlightColor = new Color(0.788f, 0.639f, 0.369f, 0.22f);
    private static readonly Color RowHighlightColor = new Color(0.788f, 0.639f, 0.369f, 0.16f);
    private static readonly Color SeparatorColor = new Color(0.788f, 0.639f, 0.369f, 0.14f);
    private static readonly Color FrameNormalColor = new Color(0.788f, 0.639f, 0.369f, 0.35f);
    private static readonly Color DangerFrameNormalColor = new Color(0.851f, 0.341f, 0.298f, 0.45f);
    private static readonly Color KeyCapColor = new Color(0.788f, 0.639f, 0.369f, 0.8f);
    private static readonly Color KeyTextColor = new Color(0.933f, 0.875f, 0.745f, 1f);
    private static readonly Color RingBackColor = new Color(0.788f, 0.639f, 0.369f, 0.18f);
    private static readonly Color CountdownBackdropColor = new Color(0f, 0f, 0f, 0.7f);
    private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.85f);
    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
    private static readonly Vector2 ShadowDistance = new Vector2(2f, -2f);

    private static readonly string[] PauseLabels = { "계속하기", "조작법", "설정", "타이틀로", "게임 종료" };

    // 조작법 줄: 이름과 내용. 내용 조각은 [키] · {L} 마우스 왼쪽 · {R} 마우스 오른쪽 · {M} 마우스 이동 · 나머지는 글
    private static readonly string[][] BasicControls =
    {
        new[] { "이동", "[W]", "[A]", "[S]", "[D]" },
        new[] { "시점", "{M}", "마우스 이동" },
        new[] { "달리기", "이동 중", "[Shift]" },
        new[] { "대쉬", "이동 중", "[Space]" },
        new[] { "타깃 고정", "[T]", "켜기 · 끄기" },
        new[] { "일시정지", "[ESC]" },
    };

    private static readonly string[][] CombatControls =
    {
        new[] { "공격", "{L}", "좌클릭 · 길게 누르면 강공격" },
        new[] { "가드", "{R}", "우클릭 유지" },
        new[] { "패링", "공격이 닿는 순간 우클릭" },
        new[] { "빨간 공격", "붉은 예고에 맞춰 패링" },
        new[] { "스킬", "[R]" },
        new[] { "쌍검 전환", "[Tab]", "쌍검 게이지가 가득 찼을 때" },
    };

    private static readonly SoundSettingKind[] SettingKinds = { SoundSettingKind.Master, SoundSettingKind.Bgm, SoundSettingKind.Sfx };
    private static readonly string[] SettingLabels = { "마스터", "BGM", "효과음" };

    private class MenuAssets
    {
        public Sprite Band;
        public Sprite Line;
        public Sprite Vignette;
        public Sprite Highlight;
        public Sprite Diamond;
        public Sprite DiamondGlow;
        public Sprite DiamondEmpty;
        public Sprite KeyCap;
        public Sprite Frame;
        public Sprite Chevron;
        public Sprite Ring;
        public Sprite Glow;
        public Sprite Mouse;
        public Sprite MouseLeft;
        public Sprite MouseRight;
        public Font KoreanBold;
        public Font KoreanRegular;
        public Font Latin;
    }

    // 확인 창 하나 (가운데 띠 · 분류 · 제목 · 설명 · 버튼 두 개)
    private class ConfirmPanel
    {
        public RectTransform Panel;
        public UI_MenuList List;
        public UI_MenuItem Cancel;
        public UI_MenuItem Confirm;
        public Text Body;
    }

    [MenuItem("Tools/HUD/일시정지 · 설정 화면 생성")]
    private static void Run()
    {
        MenuAssets assets = CreateAssets();
        GameObject pausePrefab = BuildPausePrefab(assets);
        bool hasTitle = AddTitlePanels(assets);
        bool placed = PlacePauseMenuInScene(pausePrefab);

        string titleText = hasTitle ? "HUD_Title에 설정 화면과 이어서 하기 창을 넣었습니다" : $"{TitlePrefabPath}가 없어 타이틀 창은 넣지 않았습니다 (타이틀 화면 생성을 먼저 실행)";
        string sceneText = placed ? "열린 씬에 일시정지 메뉴와 이어하기(StageProgress)를 두었습니다. 씬을 저장하세요" : "열린 씬이 게임 씬이 아니라 일시정지 메뉴는 두지 않았습니다";
        Debug.Log($"[MenuScreenSetup] 일시정지 메뉴 프리팹을 만들었습니다. {titleText}. {sceneText}.", pausePrefab);
    }

    // 타이틀 화면 생성(TitleScreenSetup)에서도 쓴다. parent(타이틀 캔버스) 아래에 꺼 둔 설정 화면을 만든다
    public static UI_SettingsPanel BuildSettings(Transform parent, CanvasGroup hideWhileOpen)
    {
        return BuildSettings(parent, hideWhileOpen, CreateAssets());
    }

    // 타이틀 화면 생성(TitleScreenSetup)에서도 쓴다. parent(타이틀 캔버스) 아래에 꺼 둔 이어서 하기 창을 만든다
    public static UI_ContinuePrompt BuildContinuePrompt(Transform parent, CanvasGroup hideWhileOpen)
    {
        return BuildContinuePrompt(parent, hideWhileOpen, CreateAssets());
    }

    // ---------------- 그림 · 글꼴 ----------------

    private static MenuAssets CreateAssets()
    {
        EnsureFolder(SpriteFolder);
        return new MenuAssets
        {
            Band = CreateSprite("Menu_Band", 1024, 256, BandAlphaAt, Vector4.zero),
            Line = CreateSprite("Menu_Line", 1024, 16, LineAlphaAt, Vector4.zero),
            Vignette = CreateSprite("Menu_Vignette", 256, 256, VignetteAlphaAt, Vector4.zero),
            Highlight = CreateSprite("Menu_Highlight", 512, 64, HighlightAlphaAt, Vector4.zero),
            Diamond = CreateSprite("Menu_Diamond", 32, 32, DiamondAlphaAt, Vector4.zero),
            DiamondGlow = CreateSprite("Menu_DiamondGlow", 64, 64, DiamondGlowAlphaAt, Vector4.zero),
            DiamondEmpty = CreateSprite("Menu_DiamondEmpty", 32, 32, DiamondEmptyAlphaAt, Vector4.zero),
            KeyCap = CreateSprite("Menu_KeyCap", 64, 64, KeyCapAlphaAt, new Vector4(16f, 16f, 16f, 16f)),
            Frame = CreateSprite("Menu_Frame", 64, 64, FrameAlphaAt, new Vector4(12f, 12f, 12f, 12f)),
            Chevron = CreateSprite("Menu_Chevron", 32, 48, ChevronAlphaAt, Vector4.zero),
            Ring = CreateSprite("Menu_Ring", 256, 256, RingAlphaAt, Vector4.zero),
            Glow = CreateSprite("Menu_Glow", 256, 256, GlowAlphaAt, Vector4.zero),
            Mouse = CreateSprite("Menu_Mouse", 48, 64, (u, v) => MouseAlphaAt(u, v, 0), Vector4.zero),
            MouseLeft = CreateSprite("Menu_MouseLeft", 48, 64, (u, v) => MouseAlphaAt(u, v, -1), Vector4.zero),
            MouseRight = CreateSprite("Menu_MouseRight", 48, 64, (u, v) => MouseAlphaAt(u, v, 1), Vector4.zero),
            KoreanBold = LoadFont(KoreanBoldFontPath),
            KoreanRegular = LoadFont(KoreanRegularFontPath),
            Latin = LoadFont(LatinFontPath),
        };
    }

    private static Sprite CreateSprite(string name, int width, int height, Func<float, float, float> alphaAt, Vector4 border)
    {
        string path = $"{SpriteFolder}/{name}.png";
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
        importer.spriteBorder = border;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // 가운데 띠: 가운데가 진하고 양 끝 · 위아래로 사라진다
    private static float BandAlphaAt(float u, float v)
    {
        float horizontal = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / 0.3f);
        float vertical = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.18f);
        return horizontal * vertical;
    }

    // 금빛 선: 가운데가 가장 밝고 양 끝으로 흐려진다
    private static float LineAlphaAt(float u, float v)
    {
        float horizontal = Mathf.Pow(1f - Mathf.Abs(u * 2f - 1f), 1.6f);
        float vertical = 1f - Mathf.Abs(v * 2f - 1f);
        return horizontal * vertical;
    }

    // 가장자리가 어둡고 가운데가 비어 있다
    private static float VignetteAlphaAt(float u, float v)
    {
        float dx = (u - 0.5f) * 2f;
        float dy = (v - 0.5f) * 2f;
        float distance = Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Sqrt(2f);
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, distance));
    }

    // 고른 칸 뒤의 빛 띠: 가운데가 밝고 양옆 · 위아래로 사라진다
    private static float HighlightAlphaAt(float u, float v)
    {
        float horizontal = Mathf.Pow(1f - Mathf.Abs(u * 2f - 1f), 1.2f);
        float vertical = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.5f);
        return horizontal * vertical;
    }

    private static float DiamondDistance(float u, float v)
    {
        return Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
    }

    // 채운 마름모
    private static float DiamondAlphaAt(float u, float v)
    {
        return Mathf.Clamp01((0.46f - DiamondDistance(u, v)) * 32f);
    }

    // 채운 마름모 + 둘레에 옅게 퍼지는 빛
    private static float DiamondGlowAlphaAt(float u, float v)
    {
        float distance = DiamondDistance(u, v);
        float core = Mathf.Clamp01((0.2f - distance) * 64f);
        float glow = Mathf.Clamp01(1f - (distance - 0.2f) / 0.28f) * 0.5f;
        return Mathf.Max(core, glow * glow);
    }

    // 테두리만 있는 마름모 (빈 칸)
    private static float DiamondEmptyAlphaAt(float u, float v)
    {
        float distance = DiamondDistance(u, v);
        float outer = Mathf.Clamp01((0.44f - distance) * 32f);
        float inner = Mathf.Clamp01((0.34f - distance) * 32f);
        return outer - inner;
    }

    // 키캡: 둥근 사각형. 테두리는 진하고 안쪽은 옅다 (9분할)
    private static float KeyCapAlphaAt(float u, float v)
    {
        const float size = 64f;
        const float radius = 12f;
        const float stroke = 2.2f;
        float inside = RoundedInside(u, v, size, radius);
        float shape = Mathf.Clamp01(inside + 0.5f);
        float border = 1f - Mathf.Clamp01(inside - stroke + 0.5f);
        return shape * Mathf.Lerp(0.3f, 1f, border);
    }

    // 버튼 테두리: 모서리가 살짝 둥근 얇은 테두리 + 아주 옅은 안쪽 (9분할)
    private static float FrameAlphaAt(float u, float v)
    {
        const float size = 64f;
        const float radius = 3f;
        const float stroke = 1.6f;
        float inside = RoundedInside(u, v, size, radius);
        float shape = Mathf.Clamp01(inside + 0.5f);
        float border = 1f - Mathf.Clamp01(inside - stroke + 0.5f);
        return shape * Mathf.Lerp(0.1f, 1f, border);
    }

    // 둥근 사각형 안쪽으로 테두리에서 몇 픽셀 들어왔는지 (밖이면 음수)
    private static float RoundedInside(float u, float v, float size, float radius)
    {
        float x = Mathf.Min(u, 1f - u) * size;
        float y = Mathf.Min(v, 1f - v) * size;
        float cx = Mathf.Max(radius - x, 0f);
        float cy = Mathf.Max(radius - y, 0f);
        return cx > 0f && cy > 0f ? radius - Mathf.Sqrt(cx * cx + cy * cy) : Mathf.Min(x, y);
    }

    // 오른쪽을 가리키는 화살표 (›). 왼쪽 화살표는 좌우를 뒤집어 쓴다
    private static float ChevronAlphaAt(float u, float v)
    {
        var point = new Vector2(u * 32f, v * 48f);
        float distance = Mathf.Min(
            SegmentDistance(point, new Vector2(9f, 6f), new Vector2(23f, 24f)),
            SegmentDistance(point, new Vector2(23f, 24f), new Vector2(9f, 42f)));
        return Mathf.Clamp01(2.2f - distance);
    }

    private static float SegmentDistance(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 line = end - start;
        float t = Mathf.Clamp01(Vector2.Dot(point - start, line) / line.sqrMagnitude);
        return Vector2.Distance(point, start + line * t);
    }

    // 카운트다운 원: 가는 고리
    private static float RingAlphaAt(float u, float v)
    {
        const float size = 256f;
        const float radius = 109f;
        const float halfStroke = 1.6f;
        float dx = (u - 0.5f) * size;
        float dy = (v - 0.5f) * size;
        float distance = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius);
        return Mathf.Clamp01(halfStroke - distance + 0.5f);
    }

    // 가운데가 진하고 둘레로 사라지는 둥근 그림자
    private static float GlowAlphaAt(float u, float v)
    {
        float dx = (u - 0.5f) * 2f;
        float dy = (v - 0.5f) * 2f;
        float distance = Mathf.Sqrt(dx * dx + dy * dy);
        return 1f - Mathf.SmoothStep(0f, 1f, distance);
    }

    // 마우스 그림: 몸통 테두리 + 버튼 경계선. button이 -1이면 왼쪽, 1이면 오른쪽 버튼을 채운다
    private static float MouseAlphaAt(float u, float v, int button)
    {
        const float width = 48f;
        const float height = 64f;
        const float bodyLeft = 5f;
        const float bodyRight = 43f;
        const float bodyTop = 3f;
        const float bodyBottom = 61f;
        const float radius = 19f;
        const float buttonBottom = 27f;
        const float stroke = 1.8f;

        float x = u * width;
        float y = (1f - v) * height;

        // 몸통(아래위가 둥근 사각형) 안쪽으로 들어온 거리
        float cx = Mathf.Clamp(x, bodyLeft + radius, bodyRight - radius);
        float cy = Mathf.Clamp(y, bodyTop + radius, bodyBottom - radius);
        float inside = radius - Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
        float outline = Mathf.Clamp01(stroke - Mathf.Abs(inside) + 0.5f);
        if (inside < -stroke)
            return 0f;

        bool isInside = inside > 0f;
        float centerX = (bodyLeft + bodyRight) / 2f;
        float divider = isInside && y < buttonBottom ? Mathf.Clamp01(stroke / 2f - Mathf.Abs(x - centerX) + 0.5f) : 0f;
        float split = isInside ? Mathf.Clamp01(stroke / 2f - Mathf.Abs(y - buttonBottom) + 0.5f) : 0f;

        float fill = 0f;
        if (isInside && y < buttonBottom && button != 0)
        {
            bool isLeft = x < centerX;
            if ((button < 0 && isLeft) || (button > 0 && !isLeft))
                fill = 1f;
        }

        return Mathf.Max(Mathf.Max(outline, divider), Mathf.Max(split, fill));
    }

    private static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        if (font != null)
            return font;

        Debug.LogWarning($"[MenuScreenSetup] {path} 글꼴이 없어 기본 글꼴을 씁니다.");
        return Resources.GetBuiltinResource<Font>(LegacyFontName);
    }

    // ---------------- 일시정지 프리팹 ----------------

    private static GameObject BuildPausePrefab(MenuAssets assets)
    {
        RectTransform root = CreateRect("HUD_PauseMenu", null);
        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = PauseSortingOrder;
        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = MatchWidthOrHeight;
        root.gameObject.AddComponent<GraphicRaycaster>();

        UI_PauseMenu pauseMenu = root.gameObject.AddComponent<UI_PauseMenu>();
        var serialized = new SerializedObject(pauseMenu);

        // 메뉴
        RectTransform menuPanel = CreatePanel("Menu", root, assets, DimColor, MenuBandHeight, MenuLineWidth, Gold, BandColor);
        AddHeader(menuPanel, assets, "PAUSED", "일시정지", 264f, 200f, 150f, 60, Gold);
        Text lastSave = CreateText(menuPanel, "LastSave", "저장된 진행 없음", assets.KoreanRegular, 19, SubColor, TextAnchor.MiddleCenter, 0f, false);
        Place(lastSave.rectTransform, 0f, LastSaveY, 900f, 30f);

        RectTransform listRect = CreateRect("List", menuPanel);
        Stretch(listRect);
        UI_MenuList list = listRect.gameObject.AddComponent<UI_MenuList>();
        var items = new UI_MenuItem[PauseLabels.Length];
        for (int i = 0; i < PauseLabels.Length; i++)
        {
            bool isDanger = i == PauseLabels.Length - 1;
            items[i] = BuildPauseItem(listRect, assets, PauseLabels[i], MenuFirstItemY - MenuItemGap * i, isDanger);
        }

        SetArray(list, "_items", items);
        AddHint(menuPanel, assets, HintY, "ESC", "닫고 계속하기");

        serialized.FindProperty("_menuPanel").objectReferenceValue = menuPanel.gameObject;
        serialized.FindProperty("_menuList").objectReferenceValue = list;
        serialized.FindProperty("_resumeItem").objectReferenceValue = items[0];
        serialized.FindProperty("_controlsItem").objectReferenceValue = items[1];
        serialized.FindProperty("_settingsItem").objectReferenceValue = items[2];
        serialized.FindProperty("_titleItem").objectReferenceValue = items[3];
        serialized.FindProperty("_quitItem").objectReferenceValue = items[4];
        serialized.FindProperty("_lastSave").objectReferenceValue = lastSave;

        // 조작법
        RectTransform controlsPanel = CreatePanel("Controls", root, assets, DeepDimColor, ControlsBandHeight, ControlsLineWidth, Gold, BandColor);
        UI_PointerTarget controlsBack = controlsPanel.Find("Dim").gameObject.AddComponent<UI_PointerTarget>();
        // 화면 전체를 덮는 칸이라 '메뉴 위' 커서는 쓰지 않는다
        var controlsBackSerialized = new SerializedObject(controlsBack);
        controlsBackSerialized.FindProperty("_showsHoverCursor").boolValue = false;
        controlsBackSerialized.ApplyModifiedPropertiesWithoutUndo();
        AddHeader(controlsPanel, assets, "CONTROLS", "조작법", 380f, 332f, 280f, 52, Gold);
        BuildControlsColumn(controlsPanel, assets, "기본 조작", BasicControls, ControlsLeftColumnX);
        BuildControlsColumn(controlsPanel, assets, "전투", CombatControls, ControlsRightColumnX);
        AddHint(controlsPanel, assets, -377f, "ESC", "일시정지로 돌아가기");

        serialized.FindProperty("_controlsPanel").objectReferenceValue = controlsPanel.gameObject;
        serialized.FindProperty("_controlsBack").objectReferenceValue = controlsBack;

        // 설정 (타이틀과 같은 화면. 메뉴는 UI_PauseMenu가 꺼 두므로 가릴 화면은 없다)
        UI_SettingsPanel settings = BuildSettings(root, null, assets);
        serialized.FindProperty("_settings").objectReferenceValue = settings;

        // 타이틀로 확인 (설명은 실행 중에 저장 상태에 맞춰 채운다)
        ConfirmPanel titlePanel = BuildConfirmPanel(root, assets, "TitleConfirm", "RETURN TO TITLE", "타이틀로 돌아갈까요?",
            "아직 저장된 진행이 없어 다음에는 처음부터 시작합니다.", "계속하기", "타이틀로", false, false, ConfirmBandHeight, ConfirmButtonWidth);
        serialized.FindProperty("_titlePanel").objectReferenceValue = titlePanel.Panel.gameObject;
        serialized.FindProperty("_titleList").objectReferenceValue = titlePanel.List;
        serialized.FindProperty("_titleCancelItem").objectReferenceValue = titlePanel.Cancel;
        serialized.FindProperty("_titleConfirmItem").objectReferenceValue = titlePanel.Confirm;
        serialized.FindProperty("_titleBody").objectReferenceValue = titlePanel.Body;

        // 종료 확인
        ConfirmPanel quitPanel = BuildConfirmPanel(root, assets, "QuitConfirm", "QUIT GAME", "게임을 종료할까요?",
            "아직 저장된 진행이 없어 다음에는 처음부터 시작합니다.", "계속하기", "확인", true, true, ConfirmBandHeight, ConfirmButtonWidth);
        serialized.FindProperty("_quitPanel").objectReferenceValue = quitPanel.Panel.gameObject;
        serialized.FindProperty("_quitList").objectReferenceValue = quitPanel.List;
        serialized.FindProperty("_quitCancelItem").objectReferenceValue = quitPanel.Cancel;
        serialized.FindProperty("_quitConfirmItem").objectReferenceValue = quitPanel.Confirm;
        serialized.FindProperty("_quitBody").objectReferenceValue = quitPanel.Body;

        // 계속하기 카운트다운
        UI_ResumeCountdown countdown = BuildCountdown(root, assets);
        serialized.FindProperty("_countdown").objectReferenceValue = countdown;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // 처음에는 모두 꺼 둔다 (실행하면 UI_PauseMenu가 ESC에 맞춰 켠다)
        menuPanel.gameObject.SetActive(false);
        controlsPanel.gameObject.SetActive(false);
        titlePanel.Panel.gameObject.SetActive(false);
        quitPanel.Panel.gameObject.SetActive(false);
        countdown.gameObject.SetActive(false);

        EnsureFolder(PrefabFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PausePrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    // 화면 전체를 어둡게 덮고 가운데에 띠와 위아래 선을 깐 화면 하나
    private static RectTransform CreatePanel(string name, Transform parent, MenuAssets assets, Color dimColor,
        float bandHeight, float lineWidth, Color lineColor, Color bandColor)
    {
        RectTransform panel = CreateRect(name, parent);
        Stretch(panel);

        RectTransform dim = CreateRect("Dim", panel);
        Stretch(dim);
        Image dimImage = AddImage(dim, null, dimColor);
        dimImage.raycastTarget = true;

        RectTransform vignette = CreateRect("Vignette", panel);
        Stretch(vignette);
        AddImage(vignette, assets.Vignette, VignetteColor);

        RectTransform band = CreateRect("Band", panel);
        band.anchorMin = new Vector2(0f, 0.5f);
        band.anchorMax = new Vector2(1f, 0.5f);
        band.pivot = new Vector2(0.5f, 0.5f);
        band.sizeDelta = new Vector2(0f, bandHeight);
        band.anchoredPosition = Vector2.zero;
        AddImage(band, assets.Band, bandColor);

        RectTransform lineTop = CreateRect("LineTop", panel);
        Place(lineTop, 0f, bandHeight / 2f, lineWidth, 3f);
        AddImage(lineTop, assets.Line, lineColor);

        RectTransform lineBottom = CreateRect("LineBottom", panel);
        Place(lineBottom, 0f, -bandHeight / 2f, lineWidth, 3f);
        AddImage(lineBottom, assets.Line, lineColor);
        return panel;
    }

    // 영문 분류 · 한글 제목 · 장식 선(선 · 마름모 · 선)
    private static void AddHeader(Transform parent, MenuAssets assets, string category, string title,
        float categoryY, float titleY, float ornamentY, int titleSize, Color accent)
    {
        Text categoryText = CreateText(parent, "Category", category, assets.Latin, 20, accent, TextAnchor.MiddleCenter, 12f, true);
        Place(categoryText.rectTransform, 0f, categoryY, 600f, 30f);

        Text titleText = CreateText(parent, "Title", title, assets.KoreanBold, titleSize, HeaderColor, TextAnchor.MiddleCenter, 12f, true);
        Place(titleText.rectTransform, 0f, titleY, 800f, titleSize + 20f);
        AddShadow(titleText.gameObject);

        AddOrnament(parent, assets, ornamentY, 0f, accent);
    }

    // 가운데 마름모와 양옆으로 흐려지는 선. gapHalf만큼 가운데를 비운다(가운데에 글자를 둘 때)
    private static void AddOrnament(Transform parent, MenuAssets assets, float y, float gapHalf, Color color)
    {
        const float lineLength = 120f;
        const float diamondGap = 14f;

        RectTransform left = CreateRect("OrnamentLeft", parent);
        Place(left, -(gapHalf + diamondGap + lineLength / 2f), y, lineLength, 2f);
        AddImage(left, assets.Line, color);

        RectTransform right = CreateRect("OrnamentRight", parent);
        Place(right, gapHalf + diamondGap + lineLength / 2f, y, lineLength, 2f);
        AddImage(right, assets.Line, color);

        if (gapHalf > 0f)
            return;

        RectTransform diamond = CreateRect("OrnamentDiamond", parent);
        Place(diamond, 0f, y, 12f, 12f);
        AddImage(diamond, assets.Diamond, color);
    }

    // 일시정지 메뉴 한 칸: 가운데 맞춘 글자 + 선택 표시(빛 띠 · 글자 양옆 마름모)
    private static UI_MenuItem BuildPauseItem(Transform parent, MenuAssets assets, string text, float y, bool isDanger)
    {
        const float spacing = 6f;
        const float diamondSize = 30f;
        const float diamondGap = 30f;

        RectTransform itemRect = CreateRect($"Item_{text}", parent);
        Place(itemRect, 0f, y, MenuItemWidth, MenuItemHeight);
        Image hitArea = AddImage(itemRect, null, Clear);
        hitArea.raycastTarget = true;

        RectTransform marker = CreateRect("Marker", itemRect);
        Stretch(marker);
        RectTransform highlight = CreateRect("Highlight", marker);
        Stretch(highlight);
        AddImage(highlight, assets.Highlight, isDanger ? new Color(DangerSelectedColor.r, DangerSelectedColor.g, DangerSelectedColor.b, 0.16f) : HighlightColor);

        Text label = CreateText(itemRect, "Label", text, assets.KoreanBold, 34, Color.white, TextAnchor.MiddleCenter, spacing, true);
        Stretch(label.rectTransform);
        AddShadow(label.gameObject);

        float halfWidth = TextWidth(label, text, spacing) / 2f;
        Color diamondColor = isDanger ? DangerSelectedColor : BrightGold;
        for (int side = -1; side <= 1; side += 2)
        {
            RectTransform diamond = CreateRect(side < 0 ? "DiamondLeft" : "DiamondRight", marker);
            Place(diamond, side * (halfWidth + diamondGap), 0f, diamondSize, diamondSize);
            AddImage(diamond, assets.DiamondGlow, diamondColor);
        }

        Color normal = isDanger ? DangerNormalColor : NormalColor;
        Color selected = isDanger ? DangerSelectedColor : SelectedColor;
        return AddMenuItem(itemRect, label, marker, normal, selected);
    }

    // 확인 창 버튼: 늘 보이는 흐린 테두리 + 선택 표시(밝은 테두리 · 안쪽 빛 · 마름모)
    private static UI_MenuItem BuildConfirmButton(Transform parent, MenuAssets assets, string text, float x, float width, bool isDanger)
    {
        const float spacing = 6f;
        const float diamondSize = 24f;
        const float diamondGap = 22f;

        RectTransform buttonRect = CreateRect($"Button_{text}", parent);
        Place(buttonRect, x, ConfirmButtonY, width, ConfirmButtonHeight);
        Image frame = AddImage(buttonRect, assets.Frame, isDanger ? DangerFrameNormalColor : FrameNormalColor);
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = true;

        Color accent = isDanger ? DangerSelectedColor : BrightGold;
        RectTransform marker = CreateRect("Marker", buttonRect);
        Stretch(marker);
        RectTransform glow = CreateRect("Glow", marker);
        Stretch(glow);
        AddImage(glow, assets.Highlight, new Color(accent.r, accent.g, accent.b, 0.2f));
        RectTransform brightFrame = CreateRect("Frame", marker);
        Stretch(brightFrame);
        Image bright = AddImage(brightFrame, assets.Frame, accent);
        bright.type = Image.Type.Sliced;

        Text label = CreateText(buttonRect, "Label", text, assets.KoreanBold, 28, Color.white, TextAnchor.MiddleCenter, spacing, true);
        Stretch(label.rectTransform);

        RectTransform diamond = CreateRect("Diamond", marker);
        Place(diamond, -(TextWidth(label, text, spacing) / 2f + diamondGap), 0f, diamondSize, diamondSize);
        AddImage(diamond, assets.DiamondGlow, accent);

        Color normal = isDanger ? DangerNormalColor : NormalColor;
        Color selected = isDanger ? DangerSelectedColor : SelectedColor;
        return AddMenuItem(buttonRect, label, marker, normal, selected);
    }

    // 확인 창: 가운데 띠(위험하면 붉은 선) · 영문 분류 · 제목 · 설명(두 줄까지, 리치 텍스트) · [취소 쪽] [확인 쪽] 버튼.
    // 처음 선택은 왼쪽(취소 쪽) 버튼이다. isDangerConfirm이면 오른쪽 버튼을 붉게 둔다
    private static ConfirmPanel BuildConfirmPanel(Transform parent, MenuAssets assets, string name, string category, string title,
        string body, string cancelLabel, string confirmLabel, bool isDangerPanel, bool isDangerConfirm, float bandHeight, float buttonWidth)
    {
        Color lineColor = isDangerPanel ? DangerLineColor : Gold;
        Color bandColor = isDangerPanel ? DangerBandColor : BandColor;
        Color categoryColor = isDangerPanel ? DangerSelectedColor : Gold;

        RectTransform panel = CreatePanel(name, parent, assets, DeepDimColor, bandHeight, ConfirmLineWidth, lineColor, bandColor);
        Text categoryText = CreateText(panel, "Category", category, assets.Latin, 18, categoryColor, TextAnchor.MiddleCenter, 12f, true);
        Place(categoryText.rectTransform, 0f, ConfirmCategoryY, 800f, 30f);

        Text titleText = CreateText(panel, "Title", title, assets.KoreanBold, 46, HeaderColor, TextAnchor.MiddleCenter, 6f, true);
        Place(titleText.rectTransform, 0f, ConfirmTitleY, 1000f, 64f);
        AddShadow(titleText.gameObject);

        // 리치 텍스트(금빛 강조)를 쓰므로 자간 · 글자 모양 가운데 맞춤 없이 가운데 정렬만 한다
        Text bodyText = CreateText(panel, "Body", body, assets.KoreanRegular, 21, SubColor, TextAnchor.MiddleCenter, 0f, false);
        bodyText.lineSpacing = 1.2f;
        Place(bodyText.rectTransform, 0f, ConfirmBodyY, 1100f, ConfirmBodyHeight);

        RectTransform listRect = CreateRect("Buttons", panel);
        Stretch(listRect);
        UI_MenuList list = listRect.gameObject.AddComponent<UI_MenuList>();
        float x = (buttonWidth + ConfirmButtonGap) / 2f;
        UI_MenuItem cancel = BuildConfirmButton(listRect, assets, cancelLabel, -x, buttonWidth, false);
        UI_MenuItem confirm = BuildConfirmButton(listRect, assets, confirmLabel, x, buttonWidth, isDangerConfirm);
        SetArray(list, "_items", new[] { cancel, confirm });

        return new ConfirmPanel
        {
            Panel = panel,
            List = list,
            Cancel = cancel,
            Confirm = confirm,
            Body = bodyText,
        };
    }

    private static UI_MenuItem AddMenuItem(RectTransform rect, Text label, RectTransform marker, Color normal, Color selected)
    {
        UI_MenuItem item = rect.gameObject.AddComponent<UI_MenuItem>();
        var serialized = new SerializedObject(item);
        serialized.FindProperty("_label").objectReferenceValue = label;
        serialized.FindProperty("_marker").objectReferenceValue = marker.gameObject;
        serialized.FindProperty("_normalColor").colorValue = normal;
        serialized.FindProperty("_selectedColor").colorValue = selected;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        // 처음 모습은 선택 안 됨. 실행하면 UI_MenuList가 다시 정한다
        marker.gameObject.SetActive(false);
        label.color = normal;
        return item;
    }

    // 조작법 한 단: 분류 이름 + 줄마다 이름 · 키캡 · 마우스 그림 · 설명
    private static void BuildControlsColumn(Transform parent, MenuAssets assets, string heading, string[][] rows, float left)
    {
        RectTransform column = CreateRect($"Column_{heading}", parent);
        Place(column, left + ControlsColumnWidth / 2f, 0f, ControlsColumnWidth, ReferenceHeight);

        Text headingText = CreateText(column, "Heading", heading, assets.KoreanBold, 20, Gold, TextAnchor.MiddleLeft, 6f, false);
        PlaceLeft(headingText.rectTransform, Overhang(heading, 6f), ControlsFirstRowY + 50f, ControlsColumnWidth, 30f);

        for (int i = 0; i < rows.Length; i++)
        {
            float y = ControlsFirstRowY - ControlsRowHeight * i;
            string[] row = rows[i];

            RectTransform rowRect = CreateRect($"Row_{row[0]}", column);
            PlaceLeft(rowRect, 0f, y, ControlsColumnWidth, ControlsRowHeight);

            Text name = CreateText(rowRect, "Name", row[0], assets.KoreanBold, 26, HeaderColor, TextAnchor.MiddleLeft, 3f, false);
            PlaceLeft(name.rectTransform, Overhang(row[0], 3f), 0f, ControlsNameWidth, ControlsRowHeight);

            float x = ControlsKeysX;
            for (int part = 1; part < row.Length; part++)
                x = AddControlPart(rowRect, assets, row[part], x) + PartGap;

            RectTransform separator = CreateRect("Separator", rowRect);
            PlaceLeft(separator, 0f, -ControlsRowHeight / 2f, ControlsColumnWidth, 1f);
            AddImage(separator, null, SeparatorColor);
        }
    }

    // 조작법 내용 조각 하나를 x에 두고, 오른쪽 끝 x를 돌려준다
    private static float AddControlPart(Transform row, MenuAssets assets, string part, float x)
    {
        if (part.StartsWith("[") && part.EndsWith("]"))
            return AddKeyCap(row, assets, part.Substring(1, part.Length - 2), x);

        if (part.StartsWith("{") && part.EndsWith("}"))
        {
            const float mouseWidth = 34f;
            const float mouseHeight = 46f;
            Sprite sprite = part == "{L}" ? assets.MouseLeft : part == "{R}" ? assets.MouseRight : assets.Mouse;
            RectTransform mouse = CreateRect("Mouse", row);
            PlaceLeft(mouse, x, 0f, mouseWidth, mouseHeight);
            AddImage(mouse, sprite, Gold);
            return x + mouseWidth;
        }

        Text text = CreateText(row, "Text", part, assets.KoreanRegular, 19, SubColor, TextAnchor.MiddleLeft, 0f, false);
        float width = text.preferredWidth;
        PlaceLeft(text.rectTransform, x, 0f, width + 4f, ControlsRowHeight);
        return x + width;
    }

    private static float AddKeyCap(Transform parent, MenuAssets assets, string key, float x)
    {
        RectTransform cap = CreateRect($"Key_{key}", parent);
        Text label = CreateText(cap, "Label", key, assets.Latin, 20, KeyTextColor, TextAnchor.MiddleCenter, 0f, true);
        float width = Mathf.Max(KeyCapMinWidth, label.preferredWidth + KeyCapPadding);
        PlaceLeft(cap, x, 0f, width, KeyCapHeight);
        Image image = AddImage(cap, assets.KeyCap, KeyCapColor);
        image.type = Image.Type.Sliced;
        Stretch(label.rectTransform);
        return x + width;
    }

    // 화면 아래 가운데 안내: 키캡 + 글. 묶음 전체를 가운데에 맞춘다
    private static RectTransform AddHint(Transform parent, MenuAssets assets, float y, string key, string text)
    {
        const float gap = 14f;
        RectTransform hint = CreateRect("Hint", parent);

        Text label = CreateText(hint, "Text", text, assets.KoreanRegular, 20, SubColor, TextAnchor.MiddleLeft, 0f, false);
        float textWidth = label.preferredWidth;

        RectTransform capRect = CreateRect($"Key_{key}", hint);
        Text keyLabel = CreateText(capRect, "Label", key, assets.Latin, 17, KeyTextColor, TextAnchor.MiddleCenter, 0f, true);
        float capWidth = Mathf.Max(54f, keyLabel.preferredWidth + 20f);
        float total = capWidth + gap + textWidth;

        Place(hint, 0f, y, total, 40f);
        Image hitArea = AddImage(hint, null, Clear);
        hitArea.raycastTarget = true;

        PlaceLeft(capRect, 0f, 0f, capWidth, 34f);
        Image cap = AddImage(capRect, assets.KeyCap, KeyCapColor);
        cap.type = Image.Type.Sliced;
        Stretch(keyLabel.rectTransform);

        PlaceLeft(label.rectTransform, capWidth + gap, 0f, textWidth + 4f, 40f);
        return hint;
    }

    private static UI_ResumeCountdown BuildCountdown(Transform parent, MenuAssets assets)
    {
        const float ringRadius = 128f;
        const float stepGap = 44f;
        string[] steps = { "3", "2", "1" };

        RectTransform root = CreateRect("Countdown", parent);
        Stretch(root);
        root.gameObject.AddComponent<CanvasGroup>();

        RectTransform backdrop = CreateRect("Backdrop", root);
        Place(backdrop, 0f, -40f, 1040f, 760f);
        AddImage(backdrop, assets.Glow, CountdownBackdropColor);

        RectTransform ringBack = CreateRect("RingBack", root);
        Place(ringBack, 0f, 0f, RingSize, RingSize);
        AddImage(ringBack, assets.Ring, RingBackColor);

        RectTransform ringRect = CreateRect("Ring", root);
        Place(ringRect, 0f, 0f, RingSize, RingSize);
        Image ring = AddImage(ringRect, assets.Ring, BrightGold);
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        ring.fillClockwise = true;
        ring.fillAmount = 1f;

        RectTransform diamond = CreateRect("RingDiamond", root);
        Place(diamond, 0f, ringRadius, 16f, 16f);
        AddImage(diamond, assets.Diamond, BrightGold);

        Text number = CreateText(root, "Number", "3", assets.Latin, 150, SelectedColor, TextAnchor.MiddleCenter, 0f, true);
        Place(number.rectTransform, 0f, 0f, RingSize, RingSize);
        AddShadow(number.gameObject);

        Text caption = CreateText(root, "Caption", "곧 다시 시작합니다", assets.KoreanBold, 30, HeaderColor, TextAnchor.MiddleCenter, 8f, true);
        Place(caption.rectTransform, 0f, -201f, 800f, 44f);
        AddShadow(caption.gameObject);

        var stepTexts = new Text[steps.Length];
        for (int i = 0; i < steps.Length; i++)
        {
            stepTexts[i] = CreateText(root, $"Step_{steps[i]}", steps[i], assets.Latin, 22, NormalColor, TextAnchor.MiddleCenter, 0f, true);
            Place(stepTexts[i].rectTransform, (i - 1) * stepGap, -245f, 40f, 32f);
        }

        UI_ResumeCountdown countdown = root.gameObject.AddComponent<UI_ResumeCountdown>();
        var serialized = new SerializedObject(countdown);
        serialized.FindProperty("_number").objectReferenceValue = number;
        serialized.FindProperty("_ring").objectReferenceValue = ring;
        serialized.FindProperty("_seconds").intValue = steps.Length;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        SetArray(countdown, "_steps", stepTexts);
        return countdown;
    }

    // ---------------- 설정 화면 ----------------

    private static UI_SettingsPanel BuildSettings(Transform parent, CanvasGroup hideWhileOpen, MenuAssets assets)
    {
        RectTransform panel = CreatePanel(SettingsName, parent, assets, DimColor, SettingsBandHeight, SettingsLineWidth, Gold, BandColor);

        Text title = CreateText(panel, "Title", "SETTINGS", assets.Latin, 44, SelectedColor, TextAnchor.MiddleCenter, 12f, true);
        Place(title.rectTransform, 0f, 203f, 800f, 60f);
        AddShadow(title.gameObject);

        Text group = CreateText(panel, "Group", "사운드", assets.KoreanBold, 19, Gold, TextAnchor.MiddleCenter, 8f, true);
        Place(group.rectTransform, 0f, 152f, 300f, 30f);
        AddOrnament(panel, assets, 152f, TextWidth(group, "사운드", 8f) / 2f, Gold);

        var rows = new UI_VolumeRow[SettingKinds.Length];
        for (int i = 0; i < SettingKinds.Length; i++)
            rows[i] = BuildVolumeRow(panel, assets, SettingKinds[i], SettingLabels[i], SettingsFirstRowY - SettingsRowGap * i);

        RectTransform hint = AddHint(panel, assets, SettingsHintY, "ESC", "돌아가기");
        UI_PointerTarget back = hint.gameObject.AddComponent<UI_PointerTarget>();

        UI_SettingsPanel settings = panel.gameObject.AddComponent<UI_SettingsPanel>();
        SetArray(settings, "_rows", rows);
        var serialized = new SerializedObject(settings);
        serialized.FindProperty("_back").objectReferenceValue = back;
        serialized.FindProperty("_hideWhileOpen").objectReferenceValue = hideWhileOpen;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        panel.gameObject.SetActive(false);
        return settings;
    }

    // 소리 크기 한 줄: 이름(오른쪽 정렬) · ‹ · 마름모 10칸 · › · 숫자
    private static UI_VolumeRow BuildVolumeRow(Transform parent, MenuAssets assets, SoundSettingKind kind, string text, float y)
    {
        const float labelSpacing = 4f;

        RectTransform row = CreateRect($"Row_{kind}", parent);
        Place(row, 0f, y, SettingsRowWidth, SettingsRowHeight);
        Image hitArea = AddImage(row, null, Clear);
        hitArea.raycastTarget = true;

        RectTransform highlight = CreateRect("Highlight", row);
        Stretch(highlight);
        AddImage(highlight, assets.Highlight, RowHighlightColor);

        bool isLatin = text == "BGM";
        Text label = CreateText(row, "Label", text, isLatin ? assets.Latin : assets.KoreanBold, 30, NormalColor, TextAnchor.MiddleRight, labelSpacing, false);
        Place(label.rectTransform, SettingsLabelX - Overhang(text, labelSpacing), 0f, SettingsLabelWidth, SettingsRowHeight);
        SetVerticalCenter(label);

        UI_PointerTarget decrease = BuildArrow(row, assets, "Decrease", SettingsDecreaseX, true, out Image decreaseIcon);
        UI_PointerTarget increase = BuildArrow(row, assets, "Increase", SettingsIncreaseX, false, out Image increaseIcon);

        var pips = new Image[SoundSettings.MaxLevel];
        var pipTargets = new UI_PointerTarget[SoundSettings.MaxLevel];
        for (int i = 0; i < SoundSettings.MaxLevel; i++)
        {
            RectTransform cell = CreateRect($"Pip_{i + 1}", row);
            Place(cell, SettingsFirstPipX + SettingsPipGap * i, 0f, SettingsPipGap, SettingsPipCellHeight);
            Image cellImage = AddImage(cell, null, Clear);
            cellImage.raycastTarget = true;
            pipTargets[i] = cell.gameObject.AddComponent<UI_PointerTarget>();

            RectTransform pip = CreateRect("Diamond", cell);
            Place(pip, 0f, 0f, SettingsPipSize, SettingsPipSize);
            pips[i] = AddImage(pip, assets.Diamond, BrightGold);
        }

        Text value = CreateText(row, "Value", SoundSettings.MaxLevel.ToString(), assets.Latin, 26, NormalColor, TextAnchor.MiddleCenter, 0f, true);
        Place(value.rectTransform, SettingsValueX, 0f, 60f, SettingsRowHeight);

        UI_VolumeRow volumeRow = row.gameObject.AddComponent<UI_VolumeRow>();
        var serialized = new SerializedObject(volumeRow);
        serialized.FindProperty("_kind").enumValueIndex = (int)kind;
        serialized.FindProperty("_label").objectReferenceValue = label;
        serialized.FindProperty("_value").objectReferenceValue = value;
        serialized.FindProperty("_highlight").objectReferenceValue = highlight.gameObject;
        serialized.FindProperty("_decrease").objectReferenceValue = decrease;
        serialized.FindProperty("_increase").objectReferenceValue = increase;
        serialized.FindProperty("_filledSprite").objectReferenceValue = assets.Diamond;
        serialized.FindProperty("_emptySprite").objectReferenceValue = assets.DiamondEmpty;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        SetArray(volumeRow, "_pips", pips);
        SetArray(volumeRow, "_pipTargets", pipTargets);
        SetArray(volumeRow, "_arrows", new Graphic[] { decreaseIcon, increaseIcon });

        highlight.gameObject.SetActive(false);
        return volumeRow;
    }

    private static UI_PointerTarget BuildArrow(Transform parent, MenuAssets assets, string name, float x, bool isLeft, out Image icon)
    {
        RectTransform arrow = CreateRect(name, parent);
        Place(arrow, x, 0f, SettingsArrowSize, SettingsArrowSize);
        Image hitArea = AddImage(arrow, null, Clear);
        hitArea.raycastTarget = true;

        RectTransform iconRect = CreateRect("Icon", arrow);
        Place(iconRect, 0f, 0f, 16f, 24f);
        iconRect.localScale = new Vector3(isLeft ? -1f : 1f, 1f, 1f);
        icon = AddImage(iconRect, assets.Chevron, Gold);
        return arrow.gameObject.AddComponent<UI_PointerTarget>();
    }

    // 이어서 하기 창 (타이틀 START): "이어서 하시겠습니까?" → [이어서 하기] [처음부터], 처음부터면 "처음부터 다시 할까요?" → [돌아가기] [처음부터]
    private static UI_ContinuePrompt BuildContinuePrompt(Transform parent, CanvasGroup hideWhileOpen, MenuAssets assets)
    {
        RectTransform root = CreateRect(ContinuePromptName, parent);
        Stretch(root);

        ConfirmPanel prompt = BuildConfirmPanel(root, assets, "Prompt", "CONTINUE", "이어서 하시겠습니까?",
            "마지막 저장", "이어서 하기", "처음부터", false, false, PromptBandHeight, PromptButtonWidth);
        RectTransform hint = AddHint(prompt.Panel, assets, SettingsHintY, "ESC", "타이틀로 돌아가기");
        hint.GetComponent<Image>().raycastTarget = false;

        ConfirmPanel confirm = BuildConfirmPanel(root, assets, "NewGameConfirm", "NEW GAME", "처음부터 다시 할까요?",
            "저장된 진행이 지워집니다.", "돌아가기", "처음부터", true, true, ConfirmBandHeight, ConfirmButtonWidth);

        UI_ContinuePrompt continuePrompt = root.gameObject.AddComponent<UI_ContinuePrompt>();
        var serialized = new SerializedObject(continuePrompt);
        serialized.FindProperty("_promptPanel").objectReferenceValue = prompt.Panel.gameObject;
        serialized.FindProperty("_promptList").objectReferenceValue = prompt.List;
        serialized.FindProperty("_continueItem").objectReferenceValue = prompt.Cancel;
        serialized.FindProperty("_newGameItem").objectReferenceValue = prompt.Confirm;
        serialized.FindProperty("_summary").objectReferenceValue = prompt.Body;
        serialized.FindProperty("_confirmPanel").objectReferenceValue = confirm.Panel.gameObject;
        serialized.FindProperty("_confirmList").objectReferenceValue = confirm.List;
        serialized.FindProperty("_confirmCancelItem").objectReferenceValue = confirm.Cancel;
        serialized.FindProperty("_confirmNewGameItem").objectReferenceValue = confirm.Confirm;
        serialized.FindProperty("_confirmBody").objectReferenceValue = confirm.Body;
        serialized.FindProperty("_hideWhileOpen").objectReferenceValue = hideWhileOpen;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        prompt.Panel.gameObject.SetActive(false);
        confirm.Panel.gameObject.SetActive(false);
        root.gameObject.SetActive(false);
        return continuePrompt;
    }

    // HUD_Title 프리팹 안의 설정 화면과 이어서 하기 창을 새로 만들어 넣고 TitleFlow에 연결한다
    private static bool AddTitlePanels(MenuAssets assets)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(TitlePrefabPath) == null)
            return false;

        GameObject root = PrefabUtility.LoadPrefabContents(TitlePrefabPath);
        try
        {
            RemoveChild(root.transform, SettingsName);
            RemoveChild(root.transform, ContinuePromptName);

            Transform content = root.transform.Find(TitleContentName);
            CanvasGroup contentGroup = content != null ? content.GetComponent<CanvasGroup>() : null;
            UI_SettingsPanel settings = BuildSettings(root.transform, contentGroup, assets);
            UI_ContinuePrompt continuePrompt = BuildContinuePrompt(root.transform, contentGroup, assets);

            // 화면을 태우는 덮개(START)보다는 아래에 그린다
            Transform burn = root.transform.Find(TitleBurnName);
            if (burn != null)
            {
                settings.transform.SetSiblingIndex(burn.GetSiblingIndex());
                continuePrompt.transform.SetSiblingIndex(burn.GetSiblingIndex());
            }

            TitleFlow flow = root.GetComponent<TitleFlow>();
            if (flow != null)
            {
                Wire(flow, "_settings", settings);
                Wire(flow, "_continuePrompt", continuePrompt);
            }

            PrefabUtility.SaveAsPrefabAsset(root, TitlePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return true;
    }

    private static void RemoveChild(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null)
            Object.DestroyImmediate(child.gameObject);
    }

    // ---------------- 씬 ----------------

    // 열린 씬이 게임 씬이면(타이틀 화면이 없으면) 일시정지 메뉴를 둔다. 이미 있으면 그것을 쓴다
    private static bool PlacePauseMenuInScene(GameObject prefab)
    {
        if (Object.FindAnyObjectByType<TitleFlow>(FindObjectsInactive.Include) != null)
            return false;

        UI_PauseMenu pauseMenu = Object.FindAnyObjectByType<UI_PauseMenu>(FindObjectsInactive.Include);
        if (pauseMenu == null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "Pause Menu Setup");
            pauseMenu = instance.GetComponent<UI_PauseMenu>();
        }

        var blocking = new List<Canvas>();
        UI_EndingScreen ending = Object.FindAnyObjectByType<UI_EndingScreen>(FindObjectsInactive.Include);
        if (ending != null && ending.TryGetComponent(out Canvas endingCanvas))
            blocking.Add(endingCanvas);

        Undo.RecordObject(pauseMenu, "Pause Menu Setup");
        SetArray(pauseMenu, "_blockingCanvases", blocking.ToArray());

        EnsureEventSystem();
        EnsureStageProgress();
        EditorSceneManager.MarkSceneDirty(pauseMenu.gameObject.scene);
        Selection.activeGameObject = pauseMenu.gameObject;
        return true;
    }

    // 이어하기 저장 · 불러오기. 연결 칸은 실행할 때 씬에서 찾는다
    private static void EnsureStageProgress()
    {
        if (Object.FindAnyObjectByType<StageProgress>(FindObjectsInactive.Include) != null)
            return;

        var progress = new GameObject(nameof(StageProgress));
        progress.AddComponent<StageProgress>();
        Undo.RegisterCreatedObjectUndo(progress, "Pause Menu Setup");
    }

    // 마우스로 고르려면 EventSystem이 있어야 한다
    private static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null)
            return;

        var eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<InputSystemUIInputModule>();
        Undo.RegisterCreatedObjectUndo(eventSystem, "Pause Menu Setup");
    }

    // ---------------- 공통 ----------------

    // 글자를 만든다. center면 그려지는 글자 모양 기준으로 가로 · 세로 가운데에 맞춘다
    private static Text CreateText(Transform parent, string name, string text, Font font, int size, Color color,
        TextAnchor alignment, float spacing, bool center)
    {
        RectTransform rect = CreateRect(name, parent);
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.alignment = alignment;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.color = color;
        label.text = text;

        if (center || !Mathf.Approximately(spacing, 0f))
        {
            UI_LetterSpacing letterSpacing = rect.gameObject.AddComponent<UI_LetterSpacing>();
            var serialized = new SerializedObject(letterSpacing);
            serialized.FindProperty("_spacing").floatValue = spacing;
            serialized.FindProperty("_centerHorizontally").boolValue = center;
            serialized.FindProperty("_centerVertically").boolValue = center;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        return label;
    }

    // 왼쪽 · 오른쪽 정렬 글자도 세로는 글자 모양 기준으로 가운데에 맞춘다
    private static void SetVerticalCenter(Text label)
    {
        UI_LetterSpacing letterSpacing = label.GetComponent<UI_LetterSpacing>();
        if (letterSpacing == null)
            letterSpacing = label.gameObject.AddComponent<UI_LetterSpacing>();

        var serialized = new SerializedObject(letterSpacing);
        serialized.FindProperty("_centerVertically").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // 자간까지 더한 글자 폭. UI_LetterSpacing은 공백을 글자로 세지 않는다
    private static float TextWidth(Text label, string text, float spacing)
    {
        int glyphs = text.Replace(" ", string.Empty).Length;
        return label.preferredWidth + spacing * Mathf.Max(0, glyphs - 1);
    }

    // UI_LetterSpacing은 가운데를 기준으로 벌리므로, 왼쪽 · 오른쪽 정렬 글자는 끝 글자가 이만큼 밀려난다
    private static float Overhang(string text, float spacing)
    {
        int glyphs = text.Replace(" ", string.Empty).Length;
        return Mathf.Max(0, glyphs - 1) * spacing / 2f;
    }

    // 자간보다 뒤에 붙여야 그림자도 같이 벌어진다
    private static void AddShadow(GameObject target)
    {
        Shadow shadow = target.AddComponent<Shadow>();
        shadow.effectColor = ShadowColor;
        shadow.effectDistance = ShadowDistance;
    }

    private static Image AddImage(RectTransform rect, Sprite sprite, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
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
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 부모 가운데를 기준으로 가운데를 맞춰 놓는다
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        var center = new Vector2(0.5f, 0.5f);
        rect.anchorMin = center;
        rect.anchorMax = center;
        rect.pivot = center;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    // 부모 왼쪽 끝(세로 가운데)에서 x만큼 들어간 곳에 왼쪽 끝을 맞춰 놓는다
    private static void PlaceLeft(RectTransform rect, float x, float y, float width, float height)
    {
        var anchor = new Vector2(0f, 0.5f);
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

    private static void SetArray(Object target, string field, IReadOnlyList<Object> values)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
