using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Timeline;
using UnityEngine.UI;

// 지금 열린 씬에 연출 관리자와 엘리트 등장 연출을 연결하는 에디터 전용 도구.
// 메뉴: Tools/Stage/연출 관리자 + 엘리트 등장 연출 연결
// - "Cinematics" 오브젝트에 CinematicManager · EliteIntroDirector · EliteIntroCinematicTrigger를 붙인다 (이미 있으면 그것)
// - EliteIntroDirector에는 엘리트 담당이 만든 연출 리그 · Timeline 2개 · 연출용 잡몹 프리팹을 넣는다 (비어 있는 칸만)
// - 슬로모션 · 히트 스톱용 GameTimeController가 없으면 만든다
// - 연출 건너뛰기 화면(우하단 "[ESC] 스킵하기" 안내 + 화면 전체 검은 막) 프리팹을 03.Prefabs/UI/Cinematic/HUD_CinematicSkip으로 만들고
//   (다시 실행하면 덮어쓴다, GUID 유지) "Cinematics" 아래에 두어 CinematicManager에 연결한다 (씬에 이미 있으면 그것을 연결)
// - 씬의 구역(BattleZone)이 쓰는 웨이브 설정(StageWaveData)의 엘리트 등장 조건을 "남은 잡몹 0"으로 맞춘다 (잡몹을 모두 잡으면 엘리트가 나온다)
// - 구역과 그 웨이브 설정을 EliteIntroCinematicTrigger에 적어 둔다 (엘리트 단독 웨이브 앞 화면 전환이 다음 웨이브를 미리 알아야 한다)
//   이것만 다시 하려면: Tools/Stage/엘리트 단독 웨이브 구역 연결
// 엘리트 담당 파일은 고치지 않는다. 게임 빌드에는 포함되지 않는다.
public static class CinematicSetup
{
    private const string ObjectName = "Cinematics";
    private const string RigPrefabPath = "Assets/03.Prefabs/Elite/Intro/EliteIntroRig.prefab";
    private const string LeapTimelinePath = "Assets/07.Animations/Elite/Intro/TL_EliteIntro_Leap.playable";
    private const string ShortTimelinePath = "Assets/07.Animations/Elite/Intro/TL_EliteIntro_Short.playable";
    private const string MobPrefabPath = "Assets/03.Prefabs/NormalMonster/NormalMonster.prefab";

    // 건너뛰기 화면 (안내는 일시정지 메뉴의 키 안내와 같은 그림 · 글꼴 · 색)
    private const string SkipPromptFolder = "Assets/03.Prefabs/UI/Cinematic";
    private const string SkipPromptPath = SkipPromptFolder + "/HUD_CinematicSkip.prefab";
    private const string KeyCapSpritePath = "Assets/04.Images/UI/Menu/Menu_KeyCap.png";
    private const string KoreanFontPath = "Assets/08.Fonts/NanumMyeongjo/NanumMyeongjo-Regular.ttf";
    private const string LatinFontPath = "Assets/08.Fonts/LiberationSerif/LiberationSerif-Regular.ttf";

    // 엘리트 등장 레터박스(500)보다 위, 보스 연출 화면(1000)보다 아래
    private const int SkipPromptSortingOrder = 600;
    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float SkipPromptRight = 64f;
    private const float SkipPromptBottom = 56f;
    private const float KeyCapMinWidth = 54f;
    private const float KeyCapHeight = 34f;
    private const float KeyCapPadding = 20f;
    private const float KeyLabelGap = 14f;

    private static readonly Color KeyCapColor = new Color(0.788f, 0.639f, 0.369f, 0.8f);
    private static readonly Color KeyTextColor = new Color(0.933f, 0.875f, 0.745f, 1f);
    private static readonly Color LabelColor = new Color(0.882f, 0.839f, 0.745f, 0.85f);
    private static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.85f);

    [MenuItem("Tools/Stage/연출 관리자 + 엘리트 등장 연출 연결")]
    private static void Run()
    {
        CinematicManager manager = Object.FindAnyObjectByType<CinematicManager>(FindObjectsInactive.Include);
        GameObject host = manager != null ? manager.gameObject : CreateHost();

        if (manager == null)
            manager = Undo.AddComponent<CinematicManager>(host);

        EliteIntroDirector director = Object.FindAnyObjectByType<EliteIntroDirector>(FindObjectsInactive.Include);
        if (director == null)
            director = Undo.AddComponent<EliteIntroDirector>(host);

        LinkDirector(director);

        EliteIntroCinematicTrigger trigger = Object.FindAnyObjectByType<EliteIntroCinematicTrigger>(FindObjectsInactive.Include);
        if (trigger == null)
        {
            trigger = Undo.AddComponent<EliteIntroCinematicTrigger>(host);
            var serialized = new SerializedObject(trigger);
            serialized.FindProperty("_director").objectReferenceValue = director;
            serialized.ApplyModifiedProperties();
        }

        int zoneCount = LinkZoneWaves(trigger);

        if (Object.FindAnyObjectByType<GameTimeController>(FindObjectsInactive.Include) == null)
            Undo.AddComponent<GameTimeController>(host);

        LinkSkipPrompt(manager, BuildSkipPromptPrefab());

        int changedWaves = SetEliteAfterAllMobs();

        EditorSceneManager.MarkSceneDirty(host.scene);
        Selection.activeGameObject = host;
        Debug.Log($"[CinematicSetup] 연출 관리자 · 엘리트 등장 연출 · 건너뛰기 안내를 연결했습니다. 엘리트 등장 조건을 바꾼 웨이브 {changedWaves}개, 웨이브 설정을 적은 구역 {zoneCount}개. 씬을 저장하세요.", host);
    }

    private static GameObject CreateHost()
    {
        var host = new GameObject(ObjectName);
        Undo.RegisterCreatedObjectUndo(host, "Cinematic Setup");
        return host;
    }

    // ---------------- 건너뛰기 안내 ----------------

    // 화면 전체 검은 막(Fade) + 화면 우하단의 [ESC] 키 그림과 "스킵하기"(Hint). 처음에는 둘 다 보이지 않는다 (UI_CinematicSkipPrompt가 띄운다)
    private static GameObject BuildSkipPromptPrefab()
    {
        var root = new GameObject("HUD_CinematicSkip", typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SkipPromptSortingOrder;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = 0.5f;
        UI_CinematicSkipPrompt prompt = root.AddComponent<UI_CinematicSkipPrompt>();

        // 검은 막 (안내보다 뒤)
        var fadeRect = (RectTransform)new GameObject("Fade", typeof(RectTransform)).transform;
        fadeRect.SetParent(root.transform, false);
        Stretch(fadeRect);
        Image fade = fadeRect.gameObject.AddComponent<Image>();
        fade.color = new Color(0f, 0f, 0f, 0f);
        fade.raycastTarget = false;
        fade.enabled = false;

        Font korean = LoadFont(KoreanFontPath);
        Font latin = LoadFont(LatinFontPath);

        var hint = (RectTransform)new GameObject("Hint", typeof(RectTransform)).transform;
        hint.SetParent(root.transform, false);
        CanvasGroup hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0f;
        hintGroup.interactable = false;
        hintGroup.blocksRaycasts = false;

        Text label = CreateText(hint, "Text", "스킵하기", korean, 22, LabelColor, TextAnchor.MiddleLeft);
        var keyCap = (RectTransform)new GameObject("Key_ESC", typeof(RectTransform)).transform;
        keyCap.SetParent(hint, false);
        Text key = CreateText(keyCap, "Label", "ESC", latin, 17, KeyTextColor, TextAnchor.MiddleCenter);

        float keyWidth = Mathf.Max(KeyCapMinWidth, key.preferredWidth + KeyCapPadding);
        float labelWidth = label.preferredWidth + 4f;

        // 화면 오른쪽 아래 모서리 기준
        hint.anchorMin = new Vector2(1f, 0f);
        hint.anchorMax = new Vector2(1f, 0f);
        hint.pivot = new Vector2(1f, 0f);
        hint.anchoredPosition = new Vector2(-SkipPromptRight, SkipPromptBottom);
        hint.sizeDelta = new Vector2(keyWidth + KeyLabelGap + labelWidth, 40f);

        PlaceLeft(keyCap, 0f, keyWidth, KeyCapHeight);
        Image cap = keyCap.gameObject.AddComponent<Image>();
        cap.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(KeyCapSpritePath);
        cap.type = Image.Type.Sliced;
        cap.color = KeyCapColor;
        cap.raycastTarget = false;
        keyCap.SetAsFirstSibling();
        Stretch(key.rectTransform);

        PlaceLeft(label.rectTransform, keyWidth + KeyLabelGap, labelWidth, 40f);

        var serialized = new SerializedObject(prompt);
        serialized.FindProperty("_hint").objectReferenceValue = hintGroup;
        serialized.FindProperty("_fade").objectReferenceValue = fade;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EnsureFolder(SkipPromptFolder);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, SkipPromptPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // 관리자에 건너뛰기 화면을 연결한다. 씬에 이미 있으면 그것을, 없으면 "Cinematics" 아래에 새로 둔다
    private static void LinkSkipPrompt(CinematicManager manager, GameObject prefab)
    {
        var serialized = new SerializedObject(manager);
        SerializedProperty property = serialized.FindProperty("_skipPrompt");
        if (property.objectReferenceValue != null || prefab == null)
            return;

        UI_CinematicSkipPrompt prompt = Object.FindAnyObjectByType<UI_CinematicSkipPrompt>(FindObjectsInactive.Include);
        if (prompt == null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, manager.transform);
            Undo.RegisterCreatedObjectUndo(instance, "Cinematic Setup");
            prompt = instance.GetComponent<UI_CinematicSkipPrompt>();
        }

        property.objectReferenceValue = prompt;
        serialized.ApplyModifiedProperties();
    }

    private static Text CreateText(Transform parent, string name, string content, Font font, int size, Color color, TextAnchor alignment)
    {
        var textObject = new GameObject(name, typeof(RectTransform));
        textObject.transform.SetParent(parent, false);

        Text text = textObject.AddComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectColor = ShadowColor;
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    // 부모 왼쪽 가운데에 붙인다
    private static void PlaceLeft(RectTransform rect, float x, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        if (font != null)
            return font;

        Debug.LogWarning($"[CinematicSetup] {path} 글꼴이 없어 기본 글꼴을 씁니다.");
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }

    // ---------------- 엘리트 등장 연출 ----------------

    // 비어 있는 칸만 채운다 (엘리트 담당이 인스펙터에서 바꾼 값은 지킨다)
    private static void LinkDirector(EliteIntroDirector director)
    {
        var serialized = new SerializedObject(director);
        SetIfEmpty(serialized, "_rigPrefab", AssetDatabase.LoadAssetAtPath<EliteIntroRig>(RigPrefabPath));
        SetIfEmpty(serialized, "_leapTimeline", AssetDatabase.LoadAssetAtPath<TimelineAsset>(LeapTimelinePath));
        SetIfEmpty(serialized, "_shortTimeline", AssetDatabase.LoadAssetAtPath<TimelineAsset>(ShortTimelinePath));
        SetIfEmpty(serialized, "_fallbackVictimPrefab", AssetDatabase.LoadAssetAtPath<NormalMonster>(MobPrefabPath));
        serialized.ApplyModifiedProperties();
    }

    private static void SetIfEmpty(SerializedObject serialized, string field, Object value)
    {
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
        {
            Debug.LogWarning($"[CinematicSetup] EliteIntroDirector.{field} 칸을 찾지 못했습니다.");
            return;
        }

        if (property.objectReferenceValue == null)
            property.objectReferenceValue = value;
    }

    // 구역 · 웨이브 설정만 다시 적는다. 다른 연결(건너뛰기 화면 프리팹 등)은 건드리지 않는다
    [MenuItem("Tools/Stage/엘리트 단독 웨이브 구역 연결")]
    private static void RunZoneWavesOnly()
    {
        EliteIntroCinematicTrigger trigger = Object.FindAnyObjectByType<EliteIntroCinematicTrigger>(FindObjectsInactive.Include);
        if (trigger == null)
        {
            Debug.LogWarning("[CinematicSetup] EliteIntroCinematicTrigger가 없습니다. '연출 관리자 + 엘리트 등장 연출 연결'을 먼저 실행하세요.");
            return;
        }

        int zoneCount = LinkZoneWaves(trigger);
        EditorSceneManager.MarkSceneDirty(trigger.gameObject.scene);
        Debug.Log($"[CinematicSetup] 웨이브 설정을 적은 구역 {zoneCount}개. 씬을 저장하세요.", trigger);
    }

    // 씬의 구역마다 그 구역의 웨이브 설정을 트리거에 적는다 (다시 실행하면 새로 채운다)
    private static int LinkZoneWaves(EliteIntroCinematicTrigger trigger)
    {
        var serialized = new SerializedObject(trigger);
        SerializedProperty entries = serialized.FindProperty("_zoneWaves");
        entries.ClearArray();
        foreach (BattleZone zone in Object.FindObjectsByType<BattleZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Object waveData = new SerializedObject(zone).FindProperty("_waveData").objectReferenceValue;
            if (waveData == null)
                continue;

            int index = entries.arraySize;
            entries.InsertArrayElementAtIndex(index);
            SerializedProperty entry = entries.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("Zone").objectReferenceValue = zone;
            entry.FindPropertyRelative("WaveData").objectReferenceValue = waveData;
        }

        serialized.ApplyModifiedProperties();
        return entries.arraySize;
    }

    // 씬의 구역이 쓰는 웨이브 설정에서, 엘리트가 나오는 웨이브의 등장 조건을 "남은 잡몹 0"으로 바꾼다
    private static int SetEliteAfterAllMobs()
    {
        int changed = 0;
        foreach (BattleZone zone in Object.FindObjectsByType<BattleZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Object waveData = new SerializedObject(zone).FindProperty("_waveData").objectReferenceValue;
            if (waveData == null)
                continue;

            var serialized = new SerializedObject(waveData);
            SerializedProperty waves = serialized.FindProperty("_waves");
            for (int i = 0; i < waves.arraySize; i++)
            {
                SerializedProperty elite = waves.GetArrayElementAtIndex(i).FindPropertyRelative("_elite");
                SerializedProperty trigger = elite.FindPropertyRelative("_remainingMobsToTrigger");
                if (!elite.FindPropertyRelative("_enabled").boolValue || trigger.intValue == 0)
                    continue;

                trigger.intValue = 0;
                changed++;
            }

            if (serialized.ApplyModifiedProperties())
                EditorUtility.SetDirty(waveData);
        }

        AssetDatabase.SaveAssets();
        return changed;
    }
}
