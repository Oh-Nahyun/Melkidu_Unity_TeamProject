using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Tools → HUD → 잡몹 체력바 생성 · 연결.
// 1) 03.Prefabs/UI/HUD/HUD_EnemyBar 프리팹을 만든다 (월드 공간 캔버스 + 체력바 + 누적 데미지, UI_EnemyHealthBar)
// 2) 잡몹 프리팹(NormalMonster) 루트에 그 프리팹을 자식으로 넣는다. 이미 있으면 새로 바꿔 넣는다
//    (테스트 씬의 MonsterPool_Stage도 원본 NormalMonster를 쓰므로 원본 하나만 고친다)
// 체력바는 엘리트 바의 트랙 · 채움 그림을 작게 쓰고, 둘레에 어두운 테두리(옅은 금빛 외곽선)를 두른다.
// 지연 감소 잔상은 누런색이다(흰 그림 HUD_EnemyWhite에 색을 입힌다. 없으면 만든다). 이름 · 칭호 · 그로기 칸은 없다.
// 다시 실행하면 같은 경로의 프리팹을 덮어쓴다(GUID 유지).
public static class EnemyBarSetup
{
    private const string SpriteRoot = "Assets/04.Images/UI/HUD/";
    private const string PrefabPath = "Assets/03.Prefabs/UI/HUD/HUD_EnemyBar.prefab";
    private const string DefaultMaterialPath = "Assets/09.Materials/UI/HUD/HUD_Default.mat";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string UiLayerName = "UI";
    private const string BarObjectName = "HUD_EnemyBar";
    private const string WhiteSpritePath = "Assets/04.Images/UI/HUD/Enemy/HUD_EnemyWhite.png";
    private const int WhiteSpriteSize = 4;

    private static readonly string[] MonsterPrefabPaths =
    {
        "Assets/03.Prefabs/NormalMonster/NormalMonster.prefab"
    };

    // 캔버스 단위(px). 실제 크기는 UI_EnemyHealthBar._worldScale(기본 0.008 m/px)을 곱한다 → 바 폭 약 0.77m, 두께 약 2cm
    private const float BarWidth = 96f;
    private const float BarHeight = 2.5f;
    private const float DamageGap = 2f;
    private const float DamageWidth = 100f;
    private const float DamageHeight = 16f;
    private const int DamageFontSize = 12;
    private const float CanvasPixelsPerUnit = 4f;

    // 테두리: 바보다 이만큼(px) 바깥으로 넓힌 어두운 판 + 외곽선
    private const float FramePadding = 1f;
    private const float FrameOutlineDistance = 0.75f;
    private static readonly Color FrameColor = new Color(0.04f, 0.03f, 0.03f, 0.9f);
    private static readonly Color FrameOutlineColor = new Color(0.62f, 0.52f, 0.36f, 0.85f);

    // 지연 감소 잔상 (누런색)
    private static readonly Color ChipColor = new Color(0.86f, 0.72f, 0.32f, 1f);

    private static readonly Color DamageColor = new Color(0.9f, 0.84f, 0.74f, 1f);

    [MenuItem("Tools/HUD/잡몹 체력바 생성 · 연결")]
    private static void Setup()
    {
        GameObject barPrefab = BuildPrefab();
        if (barPrefab == null)
            return;

        int count = 0;
        foreach (string path in MonsterPrefabPaths)
        {
            if (AttachTo(path, barPrefab))
                count++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[EnemyBarSetup] {PrefabPath} 를 만들고 잡몹 프리팹 {count}개에 연결했습니다.");
    }

    private static GameObject BuildPrefab()
    {
        Sprite track = LoadSprite("Elite/HUD_EliteTrack.png");
        Sprite fill = LoadSprite("Elite/HUD_EliteFill.png");
        Sprite white = EnsureWhiteSprite();
        Material material = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
        if (track == null || fill == null || white == null)
        {
            Debug.LogError("[EnemyBarSetup] 엘리트 체력바 그림을 찾지 못했습니다. Assets/04.Images/UI/HUD/Elite 를 확인하세요.");
            return null;
        }

        RectTransform root = CreateRect(BarObjectName, null);
        root.sizeDelta = new Vector2(BarWidth, BarHeight + DamageGap + DamageHeight);
        root.pivot = new Vector2(0.5f, 0f);
        root.localScale = Vector3.one * 0.008f;

        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = CanvasPixelsPerUnit;
        CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // 바: 위쪽 가운데
        RectTransform barRect = CreateRect("Bar", root);
        barRect.anchorMin = new Vector2(0.5f, 1f);
        barRect.anchorMax = new Vector2(0.5f, 1f);
        barRect.pivot = new Vector2(0.5f, 1f);
        barRect.sizeDelta = new Vector2(BarWidth, BarHeight);
        barRect.anchoredPosition = Vector2.zero;

        // 테두리 (바 뒤)
        Image frame = AddImage(barRect, "Frame", white, material, false);
        frame.rectTransform.offsetMin = new Vector2(-FramePadding, -FramePadding);
        frame.rectTransform.offsetMax = new Vector2(FramePadding, FramePadding);
        frame.color = FrameColor;
        Outline outline = frame.gameObject.AddComponent<Outline>();
        outline.effectColor = FrameOutlineColor;
        outline.effectDistance = new Vector2(FrameOutlineDistance, FrameOutlineDistance);
        outline.useGraphicAlpha = true;

        AddImage(barRect, "Track", track, material, false);
        Image chipImage = AddImage(barRect, "Chip", white, material, true);
        chipImage.color = ChipColor;
        Image fillImage = AddImage(barRect, "Fill", fill, material, true);

        UI_ResourceBar resourceBar = barRect.gameObject.AddComponent<UI_ResourceBar>();
        Wire(resourceBar, "_fill", fillImage);
        Wire(resourceBar, "_chip", chipImage);

        // 누적 데미지: 바 오른쪽 끝 아래, 오른쪽 정렬
        RectTransform damageRect = CreateRect("DamageCounter", root);
        damageRect.anchorMin = new Vector2(1f, 1f);
        damageRect.anchorMax = new Vector2(1f, 1f);
        damageRect.pivot = new Vector2(1f, 1f);
        damageRect.sizeDelta = new Vector2(DamageWidth, DamageHeight);
        damageRect.anchoredPosition = new Vector2(0f, -(BarHeight + DamageGap));

        Text text = damageRect.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>(LegacyFontName);
        text.fontSize = DamageFontSize;
        text.alignment = TextAnchor.UpperRight;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.material = material;
        text.text = string.Empty;
        text.color = new Color(DamageColor.r, DamageColor.g, DamageColor.b, 0f);
        text.enabled = false;
        DamageTextStyle.Apply(text);

        UI_DamageCounter counter = damageRect.gameObject.AddComponent<UI_DamageCounter>();
        Wire(counter, "_text", text);

        UI_EnemyHealthBar enemyBar = root.gameObject.AddComponent<UI_EnemyHealthBar>();
        Wire(enemyBar, "_bar", resourceBar);
        Wire(enemyBar, "_damageCounter", counter);
        Wire(enemyBar, "_group", group);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    // 잡몹 프리팹 루트에 체력바를 자식(중첩 프리팹)으로 넣는다. 예전 것은 지운다
    private static bool AttachTo(string monsterPath, GameObject barPrefab)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(monsterPath) == null)
            return false;

        GameObject root = PrefabUtility.LoadPrefabContents(monsterPath);
        try
        {
            if (root.GetComponent<NormalMonster>() == null)
            {
                Debug.LogWarning($"[EnemyBarSetup] {monsterPath} 루트에 NormalMonster가 없어 건너뜁니다.");
                return false;
            }

            foreach (UI_EnemyHealthBar old in root.GetComponentsInChildren<UI_EnemyHealthBar>(true))
                Object.DestroyImmediate(old.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(barPrefab, root.transform);
            instance.name = BarObjectName;
            PrefabUtility.SaveAsPrefabAsset(root, monsterPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Image AddImage(Transform parent, string name, Sprite sprite, Material material, bool isFilled)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.material = material;
        image.raycastTarget = false;
        if (isFilled)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.fillAmount = 1f;
        }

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

    // 색을 입혀 쓰는 흰 그림 (테두리 · 잔상). 없으면 만들어 Sprite로 가져온다
    private static Sprite EnsureWhiteSprite()
    {
        if (!File.Exists(WhiteSpritePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(WhiteSpritePath));
            var texture = new Texture2D(WhiteSpriteSize, WhiteSpriteSize, TextureFormat.RGBA32, false);
            var pixels = new Color[WhiteSpriteSize * WhiteSpriteSize];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.white;

            texture.SetPixels(pixels);
            File.WriteAllBytes(WhiteSpritePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(WhiteSpritePath);
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath(WhiteSpritePath);
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
    }

    private static Sprite LoadSprite(string relativePath)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpriteRoot + relativePath);
    }

    private static void Wire(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
        {
            Debug.LogError($"[EnemyBarSetup] {target.GetType().Name}.{field} 필드를 찾지 못했습니다.");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
