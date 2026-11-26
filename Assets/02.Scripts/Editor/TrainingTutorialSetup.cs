using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// 훈련장 튜토리얼을 만들고 지금 열린 씬에 연결하는 에디터 전용 도구.
// 메뉴: Tools > Stage > 훈련장 튜토리얼 생성 + 씬 연결
// - 더미 프리팹(03.Prefabs/Stage/TrainingDummy): 잡몹 프리팹을 풀어 모델 · 애니메이터 · 충돌체 · NormalMonsterAnimation만 남기고
//   TrainingDummy와 TrainingDummyAnimationRelay를 붙인다. 예고 이펙트와 위치는 잡몹 설정을 그대로 가져온다. 없을 때만 만든다
// - 메뉴: Tools > Stage > 훈련장 더미 최신화 (잡몹 효과 · 소리)
//   잡몹 프리팹의 최신 연출을 더미 프리팹에 다시 가져온다 (씬 · 튜토리얼 문구는 건드리지 않는다. 더미를 처음 만들 때도 한다)
//   · 컴포넌트: 피(NormalMonsterBloodEffect) · 몸 섬광(NormalMonsterBodyFlash) · 할퀴기 궤적(NormalMonsterClawTrail). 잡몹 안을 가리키던 참조는 더미 안의 같은 자리로 바꾼다
//   · TrainingDummy 값: 피격음 · 피격 섬광(NormalMonsterHealth), 예고음 · 휘두르는 소리 · 예고 이펙트와 위치(NormalMonsterAttack),
//     예고 시간(NormalMonsterStat._attackTelegraphDuration)
// - 그림: 안내 띠 · 팝업 띠 · 금빛 선 · 가장자리 어둠 · 키캡 · 마름모 · 막대 (04.Images/UI/Tutorial, 코드로 그린다)
//   글꼴: 08.Fonts/NanumMyeongjo (나눔명조, SIL OFL)
// - 씬: TrainingTutorial 오브젝트 아래에 안내 · 팝업 캔버스와 더미를 만들고 훈련장 구역 · 플레이어와 연결한다.
//   캔버스는 다시 실행할 때마다 지우고 새로 만든다. 단계 문구도 기본값으로 되돌린다.
//   더미는 훈련장 시작 위치 앞 6m 바닥에 둔다 (씬 뷰에서 옮겨도 된다). 더미가 이미 있으면 그대로 둔다
// 게임 빌드에는 포함되지 않는다.
public static class TrainingTutorialSetup
{
    private const string NormalMonsterPrefabPath = "Assets/03.Prefabs/NormalMonster/NormalMonster.prefab";
    private const string DummyPrefabPath = "Assets/03.Prefabs/Stage/TrainingDummy.prefab";

    // 더미에 잡몹 것을 그대로 붙이는 연출 컴포넌트
    private static readonly Type[] CopiedEffectTypes =
    {
        typeof(NormalMonsterBloodEffect),
        typeof(NormalMonsterBodyFlash),
        typeof(NormalMonsterClawTrail),
    };
    private const string RootName = "TrainingTutorial";
    private const string CanvasName = "Tutorial_Canvas";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string RegularFontPath = "Assets/08.Fonts/NanumMyeongjo/NanumMyeongjo-Regular.ttf";
    private const string BoldFontPath = "Assets/08.Fonts/NanumMyeongjo/NanumMyeongjo-Bold.ttf";
    private const string SpriteFolder = "Assets/04.Images/UI/Tutorial";
    private const string UiLayerName = "UI";

    // HUD(10)보다 위, 화면 전환(타이틀 · 로딩)보다 아래
    private const int CanvasSortingOrder = 20;

    // 더미를 둘 위치: 훈련장 시작 위치에서 앞으로 이만큼 (m)
    private const float DummyDistance = 6f;
    private const float GroundRayHeight = 5f;
    private const float GroundRayDistance = 20f;

    // 배치 (1080p 기준)
    private const float PromptY = 150f;
    private const float PromptWidth = 900f;
    private const float PromptHeight = 290f;
    private const float PromptPadding = 64f;
    private const float PopupWidth = 1100f;
    private const float PopupBodyWidth = 920f;

    // 정화 보상 화면 · HUD와 같은 색 계열: 어두운 띠, 바랜 금빛, 따뜻한 흰색
    private static readonly Color BandColor = new Color(0.02f, 0.016f, 0.016f, 1f);
    private static readonly Color GoldColor = new Color(0.91f, 0.8f, 0.55f, 1f);
    private static readonly Color BrightGoldColor = new Color(1f, 0.86f, 0.5f, 1f);
    private static readonly Color SubGoldColor = new Color(0.72f, 0.62f, 0.46f, 1f);
    private static readonly Color BodyColor = new Color(0.9f, 0.86f, 0.8f, 1f);
    private static readonly Color SubColor = new Color(0.66f, 0.61f, 0.56f, 1f);
    private static readonly Color KeyColor = new Color(0.91f, 0.8f, 0.55f, 0.85f);
    private static readonly Color KeyTextColor = new Color(0.98f, 0.94f, 0.86f, 1f);
    private static readonly Color ShadowColor = new Color(0.02f, 0.016f, 0.016f, 0.9f);

    [MenuItem("Tools/Stage/훈련장 튜토리얼 생성 + 씬 연결")]
    private static void Run()
    {
        GameObject dummyPrefab = GetOrBuildDummyPrefab();
        if (dummyPrefab == null)
            return;

        SetupScene(dummyPrefab);
    }

    // ---------------- 더미 프리팹 ----------------

    private static GameObject GetOrBuildDummyPrefab()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
        if (existing != null)
            return existing;

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(NormalMonsterPrefabPath);
        if (source == null)
        {
            Debug.LogError($"[TrainingTutorialSetup] {NormalMonsterPrefabPath}가 없습니다.");
            return null;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        instance.name = "TrainingDummy";

        // 잡몹의 예고 이펙트 설정을 먼저 읽어 둔다 (컴포넌트를 지우기 전에)
        Object telegraphPrefab = null;
        Object telegraphAnchor = null;
        NormalMonsterAttack attack = instance.GetComponent<NormalMonsterAttack>();
        if (attack != null)
        {
            var serializedAttack = new SerializedObject(attack);
            telegraphPrefab = serializedAttack.FindProperty("_telegraphEffectPrefab").objectReferenceValue;
            telegraphAnchor = serializedAttack.FindProperty("_telegraphAnchor").objectReferenceValue;
        }

        RemoveMonsterComponents(instance);

        TrainingDummy dummy = instance.AddComponent<TrainingDummy>();
        var serializedDummy = new SerializedObject(dummy);
        serializedDummy.FindProperty("_telegraphEffectPrefab").objectReferenceValue = telegraphPrefab;
        serializedDummy.FindProperty("_telegraphAnchor").objectReferenceValue = telegraphAnchor;
        serializedDummy.ApplyModifiedPropertiesWithoutUndo();

        Animator animator = instance.GetComponentInChildren<Animator>(true);
        if (animator != null)
            animator.gameObject.AddComponent<TrainingDummyAnimationRelay>();

        EnsureFolder(Path.GetDirectoryName(DummyPrefabPath)?.Replace('\\', '/'));
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(instance, DummyPrefabPath);
        Object.DestroyImmediate(instance);

        Debug.Log($"[TrainingTutorialSetup] 더미 프리팹을 만들었습니다: {DummyPrefabPath}", prefab);
        RefreshDummyPrefab();
        return prefab;
    }

    [MenuItem("Tools/Stage/훈련장 더미 최신화 (잡몹 효과 · 소리)")]
    private static void RefreshDummyMenu()
    {
        if (RefreshDummyPrefab())
            Debug.Log($"[TrainingTutorialSetup] 더미 프리팹에 잡몹의 최신 효과 · 소리를 가져왔습니다: {DummyPrefabPath}");
    }

    // 잡몹 프리팹의 연출 컴포넌트와 값을 더미 프리팹에 다시 가져온다. 더미 프리팹 안의 기존 오브젝트 · 컴포넌트는 지우지 않는다
    private static bool RefreshDummyPrefab()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(NormalMonsterPrefabPath);
        if (source == null || AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath) == null)
        {
            Debug.LogWarning($"[TrainingTutorialSetup] {NormalMonsterPrefabPath} 또는 {DummyPrefabPath}가 없어 더미를 최신화하지 못했습니다.");
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(DummyPrefabPath);
        try
        {
            foreach (Type type in CopiedEffectTypes)
                CopyComponent(source.transform, root.transform, type);

            TrainingDummy dummy = root.GetComponent<TrainingDummy>();
            if (dummy != null)
                CopyDummySettings(source, root.transform, dummy);

            PrefabUtility.SaveAsPrefabAsset(root, DummyPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return true;
    }

    // 잡몹의 컴포넌트를 더미의 같은 자리(같은 경로의 오브젝트)에 붙이고 값을 복사한다
    private static void CopyComponent(Transform sourceRoot, Transform dummyRoot, Type type)
    {
        Component from = sourceRoot.GetComponentInChildren(type, true);
        if (from == null)
            return;

        Transform host = FindSamePath(from.transform, sourceRoot, dummyRoot);
        if (host == null)
        {
            Debug.LogWarning($"[TrainingTutorialSetup] 더미에서 {type.Name}를 붙일 자리를 찾지 못했습니다.");
            return;
        }

        Component to = host.GetComponent(type);
        if (to == null)
            to = host.gameObject.AddComponent(type);

        EditorUtility.CopySerialized(from, to);
        RemapReferences(to, sourceRoot, dummyRoot);
    }

    // 복사한 값 중 잡몹 프리팹 안을 가리키는 참조(렌더러 · 궤적 · 충돌체 등)를 더미 안의 같은 경로로 바꾼다
    private static void RemapReferences(Component component, Transform sourceRoot, Transform dummyRoot)
    {
        var serialized = new SerializedObject(component);
        SerializedProperty property = serialized.GetIterator();
        while (property.Next(true))
        {
            if (property.propertyType != SerializedPropertyType.ObjectReference || property.name.StartsWith("m_", StringComparison.Ordinal))
                continue;

            property.objectReferenceValue = MapReference(property.objectReferenceValue, sourceRoot, dummyRoot);
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // 잡몹 프리팹 안의 오브젝트 · 컴포넌트면 더미 안의 같은 것으로, 그 밖(에셋 등)이면 그대로 돌려준다
    private static Object MapReference(Object value, Transform sourceRoot, Transform dummyRoot)
    {
        Transform target = value is Component component ? component.transform : value is GameObject gameObject ? gameObject.transform : null;
        if (target == null || !target.IsChildOf(sourceRoot))
            return value;

        Transform mapped = FindSamePath(target, sourceRoot, dummyRoot);
        if (mapped == null)
            return null;

        return value is GameObject ? mapped.gameObject : mapped.GetComponent(value.GetType());
    }

    private static Transform FindSamePath(Transform target, Transform sourceRoot, Transform dummyRoot)
    {
        string path = AnimationUtility.CalculateTransformPath(target, sourceRoot);
        return string.IsNullOrEmpty(path) ? dummyRoot : dummyRoot.Find(path);
    }

    // 피격음 · 피격 섬광 · 예고음 · 휘두르는 소리 · 예고 이펙트와 위치 · 예고 시간을 잡몹과 같게 맞춘다
    private static void CopyDummySettings(GameObject source, Transform dummyRoot, TrainingDummy dummy)
    {
        var serializedDummy = new SerializedObject(dummy);

        NormalMonsterHealth health = source.GetComponent<NormalMonsterHealth>();
        if (health != null)
            CopyProperties(new SerializedObject(health), serializedDummy, "_hitSoundCue", "_hitFlashColor", "_hitFlashFill", "_hitFlashDuration");

        NormalMonsterAttack attack = source.GetComponent<NormalMonsterAttack>();
        if (attack != null)
        {
            var serializedAttack = new SerializedObject(attack);
            CopyProperties(serializedAttack, serializedDummy, "_telegraphSoundCue", "_swingSoundCue", "_telegraphEffectPrefab");
            Object anchor = serializedAttack.FindProperty("_telegraphAnchor").objectReferenceValue;
            serializedDummy.FindProperty("_telegraphAnchor").objectReferenceValue = MapReference(anchor, source.transform, dummyRoot);
        }

        NormalMonster monster = source.GetComponent<NormalMonster>();
        Object stat = monster != null ? new SerializedObject(monster).FindProperty("_stat").objectReferenceValue : null;
        if (stat != null)
        {
            SerializedProperty duration = new SerializedObject(stat).FindProperty("_attackTelegraphDuration");
            if (duration != null)
                serializedDummy.FindProperty("_telegraphDuration").floatValue = duration.floatValue;
        }

        serializedDummy.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CopyProperties(SerializedObject from, SerializedObject to, params string[] names)
    {
        foreach (string name in names)
        {
            SerializedProperty property = from.FindProperty(name);
            if (property != null)
                to.CopyFromSerializedProperty(property);
            else
                Debug.LogWarning($"[TrainingTutorialSetup] {from.targetObject.GetType().Name}.{name} 칸을 찾지 못했습니다.");
        }
    }

    // 잡몹 기능(AI · 이동 · 체력 · 공격 · 웨이브 · 소리 · 이펙트 · 길찾기)을 지운다. 모델 · 애니메이터 · 충돌체 · NormalMonsterAnimation만 남긴다.
    // 다른 컴포넌트가 필요로 하는(RequireComponent) 것은 그 컴포넌트가 지워진 뒤에 지운다
    private static void RemoveMonsterComponents(GameObject root)
    {
        var targets = new List<Component>();
        foreach (Component component in root.GetComponentsInChildren<Component>(true))
        {
            if (component == null || component is NormalMonsterAnimation)
                continue;

            if (component is MonoBehaviour || component is NavMeshAgent)
                targets.Add(component);
        }

        bool removedAny = true;
        while (targets.Count > 0 && removedAny)
        {
            removedAny = false;
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                Component component = targets[i];
                if (component == null)
                {
                    targets.RemoveAt(i);
                    continue;
                }

                if (IsRequiredByOthers(component))
                    continue;

                Object.DestroyImmediate(component);
                targets.RemoveAt(i);
                removedAny = true;
            }
        }

        if (targets.Count > 0)
            Debug.LogWarning($"[TrainingTutorialSetup] 지우지 못한 잡몹 컴포넌트가 {targets.Count}개 있습니다.");
    }

    private static bool IsRequiredByOthers(Component target)
    {
        Type targetType = target.GetType();
        foreach (Component other in target.GetComponents<Component>())
        {
            if (other == null || other == target)
                continue;

            foreach (RequireComponent require in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
            {
                if (IsRequiredType(require.m_Type0, targetType)
                    || IsRequiredType(require.m_Type1, targetType)
                    || IsRequiredType(require.m_Type2, targetType))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsRequiredType(Type required, Type target)
    {
        return required != null && required.IsAssignableFrom(target);
    }

    // ---------------- 씬 ----------------

    private static void SetupScene(GameObject dummyPrefab)
    {
        TrainingTutorial tutorial = Object.FindAnyObjectByType<TrainingTutorial>(FindObjectsInactive.Include);
        GameObject root;
        if (tutorial != null)
        {
            root = tutorial.gameObject;
        }
        else
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Training Tutorial Setup");
            tutorial = root.AddComponent<TrainingTutorial>();
        }

        StageZone trainingZone = FindTrainingZone();
        PlayerHealth player = Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);

        TutorialSprites sprites = CreateSprites();
        Font regular = LoadFont(RegularFontPath);
        Font bold = LoadFont(BoldFontPath);

        Transform canvas = RebuildCanvas(root.transform);
        UI_TutorialPrompt prompt = CreatePrompt(canvas, sprites, regular, bold);
        UI_TutorialPopup popup = CreatePopup(canvas, sprites, regular, bold);
        TrainingDummy dummy = FindOrCreateDummy(root.transform, dummyPrefab, trainingZone);

        // 단계 문구 · 조작 키를 새 기본값으로 (인스펙터에서 고친 문구는 다시 고쳐야 한다)
        Undo.RecordObject(tutorial, "Training Tutorial Setup");
        tutorial.ResetStepsToDefault();

        var serialized = new SerializedObject(tutorial);
        serialized.FindProperty("_player").objectReferenceValue = player != null ? player.transform : null;
        serialized.FindProperty("_trainingZone").objectReferenceValue = trainingZone;
        serialized.FindProperty("_dummy").objectReferenceValue = dummy;
        serialized.FindProperty("_prompt").objectReferenceValue = prompt;
        serialized.FindProperty("_popup").objectReferenceValue = popup;
        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;

        string zoneText = trainingZone != null ? trainingZone.name : "훈련장 구역을 찾지 못함";
        string playerText = player != null ? player.name : "플레이어를 찾지 못함";
        Debug.Log($"[TrainingTutorialSetup] 훈련장 튜토리얼을 연결했습니다 (구역: {zoneText}, 플레이어: {playerText}). 씬을 저장하세요.", root);
    }

    private static StageZone FindTrainingZone()
    {
        foreach (StageZone zone in Object.FindObjectsByType<StageZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (zone.ZoneId == StageZoneId.Tutorial)
                return zone;
        }

        return null;
    }

    private static TrainingDummy FindOrCreateDummy(Transform root, GameObject prefab, StageZone trainingZone)
    {
        TrainingDummy existing = Object.FindAnyObjectByType<TrainingDummy>(FindObjectsInactive.Include);
        if (existing != null)
            return existing;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
        Undo.RegisterCreatedObjectUndo(instance, "Training Tutorial Setup");

        if (trainingZone != null)
        {
            Transform spawn = trainingZone.SpawnPoint;
            Vector3 forward = spawn.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > Mathf.Epsilon ? forward.normalized : Vector3.forward;

            Vector3 position = SnapToGround(spawn.position + forward * DummyDistance);
            instance.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-forward));
        }

        return instance.GetComponent<TrainingDummy>();
    }

    private static Vector3 SnapToGround(Vector3 position)
    {
        int mask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;
        Vector3 origin = position + Vector3.up * GroundRayHeight;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundRayDistance, mask, QueryTriggerInteraction.Ignore))
            return hit.point;

        return position;
    }

    // ---------------- 그림 ----------------

    // 튜토리얼 UI 그림을 코드로 그려 스프라이트로 가져온다. 흰색에 투명도만 다르고, 색은 Image 색으로 입힌다
    private static TutorialSprites CreateSprites()
    {
        EnsureFolder(SpriteFolder);
        return new TutorialSprites
        {
            PromptBand = CreateSprite("T_TutorialPromptBand", 512, 128, PromptBandAlphaAt, Vector4.zero),
            Band = CreateSprite("T_TutorialBand", 1024, 256, BandAlphaAt, Vector4.zero),
            Line = CreateSprite("T_TutorialLine", 1024, 16, LineAlphaAt, Vector4.zero),
            LeftLine = CreateSprite("T_TutorialLeftLine", 512, 8, LeftLineAlphaAt, Vector4.zero),
            Vignette = CreateSprite("T_TutorialVignette", 256, 256, VignetteAlphaAt, Vector4.zero),
            KeyCap = CreateSprite("T_TutorialKeyCap", 64, 64, KeyCapAlphaAt, new Vector4(16f, 16f, 16f, 16f)),
            Diamond = CreateSprite("T_TutorialDiamond", 32, 32, DiamondAlphaAt, Vector4.zero),
            Bar = CreateSprite("T_TutorialBar", 256, 8, BarAlphaAt, Vector4.zero),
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

    // 안내 띠: 왼쪽(화면 끝)은 진하고 오른쪽으로 옅어진다. 위아래도 부드럽게
    private static float PromptBandAlphaAt(float u, float v)
    {
        float horizontal = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, u));
        float vertical = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.22f);
        return horizontal * vertical;
    }

    // 팝업 띠: 가운데가 진하고 양 끝 · 위아래로 사라진다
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

    // 안내 선: 왼쪽이 밝고 오른쪽으로 흐려진다
    private static float LeftLineAlphaAt(float u, float v)
    {
        float horizontal = Mathf.Pow(1f - u, 1.4f) * Mathf.SmoothStep(0f, 1f, u / 0.04f);
        float vertical = 1f - Mathf.Abs(v * 2f - 1f);
        return horizontal * vertical;
    }

    // 가장자리가 어둡고 가운데가 옅다
    private static float VignetteAlphaAt(float u, float v)
    {
        float dx = (u - 0.5f) * 2f;
        float dy = (v - 0.5f) * 2f;
        float distance = Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Sqrt(2f);
        return Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 1f, distance)));
    }

    // 키캡: 둥근 사각형. 테두리는 진하고 안쪽은 옅다 (9분할)
    private static float KeyCapAlphaAt(float u, float v)
    {
        const float size = 64f;
        const float radius = 12f;
        const float stroke = 2.2f;
        float x = Mathf.Min(u, 1f - u) * size;
        float y = Mathf.Min(v, 1f - v) * size;

        // 모서리 원 중심에서의 거리로 바깥 테두리까지의 거리를 구한다
        float cx = Mathf.Max(radius - x, 0f);
        float cy = Mathf.Max(radius - y, 0f);
        float inside = cx > 0f && cy > 0f ? radius - Mathf.Sqrt(cx * cx + cy * cy) : Mathf.Min(x, y);

        float shape = Mathf.Clamp01(inside + 0.5f);
        float border = 1f - Mathf.Clamp01(inside - stroke + 0.5f);
        return shape * Mathf.Lerp(0.28f, 1f, border);
    }

    // 마름모 점
    private static float DiamondAlphaAt(float u, float v)
    {
        float distance = Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f);
        return Mathf.Clamp01((0.46f - distance) * 32f);
    }

    // 진행 막대: 위아래만 살짝 부드럽게
    private static float BarAlphaAt(float u, float v)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.35f);
    }

    private static Font LoadFont(string path)
    {
        Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
        if (font != null)
            return font;

        Debug.LogWarning($"[TrainingTutorialSetup] {path} 글꼴이 없어 기본 글꼴을 씁니다.");
        return Resources.GetBuiltinResource<Font>(LegacyFontName);
    }

    // ---------------- UI ----------------

    // 예전 캔버스가 있으면 지우고 새로 만든다 (디자인을 바꾸면 다시 실행해 갱신)
    private static Transform RebuildCanvas(Transform root)
    {
        Transform existing = root.Find(CanvasName);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing.gameObject);

        var canvasObject = new GameObject(CanvasName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Training Tutorial Setup");
        canvasObject.transform.SetParent(root, false);
        canvasObject.layer = LayerMask.NameToLayer(UiLayerName);

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvasObject.transform;
    }

    // 화면 왼쪽, 가운데보다 조금 위. 왼쪽 끝에서 옅어지는 띠 위에
    // 분류 · 단계 점 / 제목 · 완료 / 할 일 / 조작 키 / 진행 막대 · 진행도
    private static UI_TutorialPrompt CreatePrompt(Transform canvas, TutorialSprites sprites, Font regular, Font bold)
    {
        RectTransform panel = CreateRect("Prompt", canvas);
        panel.anchorMin = new Vector2(0f, 0.5f);
        panel.anchorMax = new Vector2(0f, 0.5f);
        panel.pivot = new Vector2(0f, 0.5f);
        panel.anchoredPosition = new Vector2(0f, PromptY);
        panel.sizeDelta = new Vector2(PromptWidth, PromptHeight);
        panel.gameObject.AddComponent<CanvasGroup>();

        RectTransform band = CreateRect("Band", panel);
        Stretch(band);
        AddImage(band.gameObject, sprites.PromptBand, BandColor, 0.9f);

        RectTransform content = CreateRect("Content", panel);
        Stretch(content);

        Image accent = AddImage(CreateRect("Accent", content).gameObject, sprites.LeftLine, GoldColor, 0.75f);
        PlaceTopLeft(accent.rectTransform, PromptPadding - 24f, -37f, 520f, 3f);
        accent.rectTransform.pivot = new Vector2(0f, 0.5f);

        Image bottomLine = AddImage(CreateRect("BottomLine", content).gameObject, sprites.LeftLine, GoldColor, 0.35f);
        PlaceTopLeft(bottomLine.rectTransform, PromptPadding - 24f, -(PromptHeight - 18f), 460f, 2f);

        Text category = CreateText("Category", content, regular, 19, SubGoldColor, TextAnchor.MiddleLeft, false);
        PlaceTopLeft(category.rectTransform, PromptPadding, -6f, 200f, 26f);

        RectTransform dotRow = CreateRect("Dots", content);
        PlaceTopLeft(dotRow, PromptPadding + 112f, -8f, 300f, 22f);
        HorizontalLayoutGroup dotLayout = dotRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        ConfigureRow(dotLayout, 9f, TextAnchor.MiddleLeft, false);
        Image dotTemplate = AddImage(CreateRect("DotTemplate", dotRow).gameObject, sprites.Diamond, Color.white, 1f);
        dotTemplate.rectTransform.sizeDelta = new Vector2(12f, 12f);
        dotTemplate.gameObject.SetActive(false);

        Text title = CreateText("Title", content, bold, 42, GoldColor, TextAnchor.MiddleLeft, true);
        PlaceTopLeft(title.rectTransform, PromptPadding, -44f, 520f, 56f);

        Text task = CreateText("Task", content, regular, 25, BodyColor, TextAnchor.UpperLeft, true);
        task.lineSpacing = 1.15f;
        PlaceTopLeft(task.rectTransform, PromptPadding, -110f, 600f, 70f);

        UI_TutorialKeyRow keys = CreateKeyRow(content, sprites, bold, regular, TextAnchor.MiddleLeft);
        PlaceTopLeft((RectTransform)keys.transform, PromptPadding, -188f, 600f, 38f);

        RectTransform barBack = CreateRect("ProgressBack", content);
        PlaceTopLeft(barBack, PromptPadding, -246f, 360f, 5f);
        AddImage(barBack.gameObject, sprites.Bar, BodyColor, 0.16f);

        Image barFill = AddImage(CreateRect("Fill", barBack).gameObject, sprites.Bar, GoldColor, 1f);
        Stretch(barFill.rectTransform);
        barFill.type = Image.Type.Filled;
        barFill.fillMethod = Image.FillMethod.Horizontal;
        barFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        barFill.fillAmount = 0f;

        Text progress = CreateText("Progress", content, regular, 20, SubColor, TextAnchor.MiddleLeft, true);
        PlaceTopLeft(progress.rectTransform, PromptPadding + 380f, -232f, 300f, 32f);

        // 완료: 진행도 글자 자리(막대 오른쪽, 아래 선 안쪽)에 떠오른다. 왼쪽 끝 기준으로 커졌다 줄어든다
        RectTransform completeRect = CreateRect("Complete", content);
        PlaceTopLeft(completeRect, PromptPadding + 380f, -230f, 200f, 36f);
        completeRect.pivot = new Vector2(0f, 0.5f);
        completeRect.anchoredPosition = new Vector2(PromptPadding + 380f, -248f);
        CanvasGroup complete = completeRect.gameObject.AddComponent<CanvasGroup>();
        Text completeText = CreateText("Label", completeRect, bold, 24, BrightGoldColor, TextAnchor.MiddleLeft, true);
        Stretch(completeText.rectTransform);
        completeText.text = "◆ 완료";

        UI_TutorialPrompt prompt = panel.gameObject.AddComponent<UI_TutorialPrompt>();
        var serialized = new SerializedObject(prompt);
        serialized.FindProperty("_content").objectReferenceValue = content;
        serialized.FindProperty("_category").objectReferenceValue = category;
        serialized.FindProperty("_title").objectReferenceValue = title;
        serialized.FindProperty("_task").objectReferenceValue = task;
        serialized.FindProperty("_keys").objectReferenceValue = keys;
        serialized.FindProperty("_dotRow").objectReferenceValue = dotRow;
        serialized.FindProperty("_dotTemplate").objectReferenceValue = dotTemplate;
        serialized.FindProperty("_progressFill").objectReferenceValue = barFill;
        serialized.FindProperty("_progress").objectReferenceValue = progress;
        serialized.FindProperty("_complete").objectReferenceValue = complete;
        serialized.FindProperty("_accentLine").objectReferenceValue = accent;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return prompt;
    }

    // 가장자리가 어두운 화면 위, 가운데에 가로로 긴 어두운 띠와 금빛 선.
    // 내용은 세로 정렬: 분류 / 제목 / 장식 / 그림 / 조작 키 / 설명 / 닫기 안내
    private static UI_TutorialPopup CreatePopup(Transform canvas, TutorialSprites sprites, Font regular, Font bold)
    {
        RectTransform root = CreateRect("Popup", canvas);
        Stretch(root);
        root.gameObject.AddComponent<CanvasGroup>();

        RectTransform dim = CreateRect("Dim", root);
        Stretch(dim);
        AddImage(dim.gameObject, sprites.Vignette, Color.black, 0.85f);

        RectTransform column = CreateRect("Column", root);
        column.anchorMin = new Vector2(0.5f, 0.5f);
        column.anchorMax = new Vector2(0.5f, 0.5f);
        column.pivot = new Vector2(0.5f, 0.5f);
        column.anchoredPosition = new Vector2(0f, 20f);
        column.sizeDelta = new Vector2(PopupWidth, 400f);

        VerticalLayoutGroup layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 70, 64);
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = column.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // 띠와 선은 세로 정렬에서 빠지고, 내용 높이를 따라 늘어난다
        RectTransform band = CreateRect("Band", column);
        band.anchorMin = new Vector2(0.5f, 0f);
        band.anchorMax = new Vector2(0.5f, 1f);
        band.pivot = new Vector2(0.5f, 0.5f);
        band.anchoredPosition = Vector2.zero;
        band.sizeDelta = new Vector2(1920f, 120f);
        AddImage(band.gameObject, sprites.Band, BandColor, 0.94f);
        IgnoreLayout(band);
        band.SetAsFirstSibling();

        RectTransform topLine = CreatePopupLine("TopLine", column, sprites.Line, 1f, -26f);
        RectTransform bottomLine = CreatePopupLine("BottomLine", column, sprites.Line, 0f, 26f);

        Text category = CreateText("Category", column, regular, 20, SubGoldColor, TextAnchor.MiddleCenter, false);
        SetPopupSize(category.rectTransform, PopupWidth);
        AddLetterSpacing(category, 10f);

        Text title = CreateText("Title", column, bold, 60, GoldColor, TextAnchor.MiddleCenter, true);
        SetPopupSize(title.rectTransform, PopupWidth);
        AddLetterSpacing(title, 14f);
        title.horizontalOverflow = HorizontalWrapMode.Overflow;

        RectTransform ornament = CreateRect("Ornament", column);
        ornament.sizeDelta = new Vector2(PopupWidth, 14f);
        CreateOrnament(ornament, sprites);
        AddFixedHeight(ornament, 14f);

        Image picture = AddImage(CreateRect("Picture", column).gameObject, null, Color.white, 1f);
        picture.preserveAspect = true;
        picture.rectTransform.sizeDelta = new Vector2(720f, 300f);
        AddFixedHeight(picture.rectTransform, 300f);
        picture.gameObject.SetActive(false);

        UI_TutorialKeyRow keys = CreateKeyRow(column, sprites, bold, regular, TextAnchor.MiddleCenter);
        ((RectTransform)keys.transform).sizeDelta = new Vector2(PopupWidth, 54f);
        AddFixedHeight((RectTransform)keys.transform, 54f);

        Text body = CreateText("Body", column, regular, 28, BodyColor, TextAnchor.UpperCenter, true);
        body.lineSpacing = 1.3f;
        SetPopupSize(body.rectTransform, PopupBodyWidth);

        RectTransform spacer = CreateRect("Spacer", column);
        spacer.sizeDelta = new Vector2(10f, 8f);
        AddFixedHeight(spacer, 8f);

        Text hint = CreateText("Hint", column, regular, 20, SubColor, TextAnchor.MiddleCenter, false);
        hint.text = "아무 키나 눌러 계속";
        SetPopupSize(hint.rectTransform, PopupWidth);
        AddLetterSpacing(hint, 4f);

        UI_TutorialPopup popup = root.gameObject.AddComponent<UI_TutorialPopup>();
        var serialized = new SerializedObject(popup);
        serialized.FindProperty("_column").objectReferenceValue = column;
        serialized.FindProperty("_category").objectReferenceValue = category;
        serialized.FindProperty("_title").objectReferenceValue = title;
        serialized.FindProperty("_picture").objectReferenceValue = picture;
        serialized.FindProperty("_keys").objectReferenceValue = keys;
        serialized.FindProperty("_body").objectReferenceValue = body;
        serialized.FindProperty("_hint").objectReferenceValue = hint;
        SerializedProperty lines = serialized.FindProperty("_lines");
        lines.arraySize = 2;
        lines.GetArrayElementAtIndex(0).objectReferenceValue = topLine;
        lines.GetArrayElementAtIndex(1).objectReferenceValue = bottomLine;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return popup;
    }

    // anchorY: 1 = 내용 위쪽, 0 = 아래쪽. y: 그 기준에서의 위치
    private static RectTransform CreatePopupLine(string name, Transform column, Sprite sprite, float anchorY, float y)
    {
        RectTransform line = CreateRect(name, column);
        line.anchorMin = new Vector2(0.5f, anchorY);
        line.anchorMax = new Vector2(0.5f, anchorY);
        line.pivot = new Vector2(0.5f, 0.5f);
        line.anchoredPosition = new Vector2(0f, y);
        line.sizeDelta = new Vector2(1400f, 5f);
        AddImage(line.gameObject, sprite, GoldColor, 1f);
        IgnoreLayout(line);
        return line;
    }

    // 제목 아래 장식: 양옆으로 흐려지는 짧은 선과 가운데 마름모
    private static void CreateOrnament(RectTransform parent, TutorialSprites sprites)
    {
        RectTransform line = CreateRect("Line", parent);
        line.anchorMin = new Vector2(0.5f, 0.5f);
        line.anchorMax = new Vector2(0.5f, 0.5f);
        line.sizeDelta = new Vector2(360f, 2f);
        AddImage(line.gameObject, sprites.Line, GoldColor, 0.8f);

        RectTransform diamond = CreateRect("Diamond", parent);
        diamond.anchorMin = new Vector2(0.5f, 0.5f);
        diamond.anchorMax = new Vector2(0.5f, 0.5f);
        diamond.sizeDelta = new Vector2(14f, 14f);
        AddImage(diamond.gameObject, sprites.Diamond, BrightGoldColor, 1f);
    }

    // 키캡 칸과 기호 칸 원본을 가진 가로 줄
    private static UI_TutorialKeyRow CreateKeyRow(Transform parent, TutorialSprites sprites, Font bold, Font regular, TextAnchor alignment)
    {
        RectTransform row = CreateRect("Keys", parent);
        HorizontalLayoutGroup rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        ConfigureRow(rowLayout, 8f, alignment, true);

        Image keyTemplate = AddImage(CreateRect("KeyTemplate", row).gameObject, sprites.KeyCap, KeyColor, 1f);
        keyTemplate.type = Image.Type.Sliced;
        HorizontalLayoutGroup keyLayout = keyTemplate.gameObject.AddComponent<HorizontalLayoutGroup>();
        keyLayout.padding = new RectOffset(14, 14, 3, 3);
        ConfigureRow(keyLayout, 0f, TextAnchor.MiddleCenter, true);
        LayoutElement keyMin = keyTemplate.gameObject.AddComponent<LayoutElement>();
        keyMin.minWidth = 38f;
        keyMin.minHeight = 34f;
        Text keyLabel = CreateText("Label", keyTemplate.transform, bold, 19, KeyTextColor, TextAnchor.MiddleCenter, false);
        keyLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        keyTemplate.gameObject.SetActive(false);

        Text separator = CreateText("SeparatorTemplate", row, regular, 22, SubColor, TextAnchor.MiddleCenter, false);
        separator.horizontalOverflow = HorizontalWrapMode.Overflow;
        separator.gameObject.SetActive(false);

        UI_TutorialKeyRow keyRow = row.gameObject.AddComponent<UI_TutorialKeyRow>();
        var serialized = new SerializedObject(keyRow);
        serialized.FindProperty("_keyTemplate").objectReferenceValue = keyTemplate.gameObject;
        serialized.FindProperty("_separatorTemplate").objectReferenceValue = separator.gameObject;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return keyRow;
    }

    private static void ConfigureRow(HorizontalLayoutGroup layout, float spacing, TextAnchor alignment, bool controlSize)
    {
        layout.spacing = spacing;
        layout.childAlignment = alignment;
        layout.childControlWidth = controlSize;
        layout.childControlHeight = controlSize;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
    }

    private static void SetPopupSize(RectTransform rect, float width)
    {
        rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
    }

    private static void AddFixedHeight(RectTransform rect, float height)
    {
        LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
        element.minHeight = height;
        element.preferredHeight = height;
    }

    private static void IgnoreLayout(RectTransform rect)
    {
        LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
        element.ignoreLayout = true;
    }

    // 가운데 정렬 한 줄 글에만 쓴다 (UI_LetterSpacing은 가운데 기준으로 벌린다)
    private static void AddLetterSpacing(Text label, float spacing)
    {
        UI_LetterSpacing letterSpacing = label.gameObject.AddComponent<UI_LetterSpacing>();
        var serialized = new SerializedObject(letterSpacing);
        serialized.FindProperty("_spacing").floatValue = spacing;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 부모 왼쪽 위 기준. y는 위에서 내려온 거리(음수)
    private static void PlaceTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static Image AddImage(GameObject target, Sprite sprite, Color color, float alpha)
    {
        Image image = target.AddComponent<Image>();
        image.sprite = sprite;
        image.color = new Color(color.r, color.g, color.b, alpha);
        image.raycastTarget = false;
        return image;
    }

    private static Text CreateText(string name, Transform parent, Font font, int size, Color color, TextAnchor alignment, bool hasShadow)
    {
        RectTransform rect = CreateRect(name, parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.supportRichText = true;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        if (hasShadow)
        {
            Shadow shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        return text;
    }

    private struct TutorialSprites
    {
        public Sprite PromptBand;
        public Sprite Band;
        public Sprite Line;
        public Sprite LeftLine;
        public Sprite Vignette;
        public Sprite KeyCap;
        public Sprite Diamond;
        public Sprite Bar;
    }

    private static void EnsureFolder(string path)
    {
        if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
