using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 빛무리 길 안내를 만들고 지금 열린 씬에 연결하는 에디터 전용 도구 (「길찾기 (빛무리 안내) 세부 기획서」).
public static class LightSwarmSetup
{
    private const string TexturePath = "Assets/04.Images/Stage/T_LightSwarmDot.png";
    private const string MaterialPath = "Assets/09.Materials/Stage/M_LightSwarm.mat";
    private const string PrefabPath = "Assets/03.Prefabs/Stage/LightSwarm.prefab";
    private const string ParticleShaderName = "Universal Render Pipeline/Particles/Unlit";
    private const string GuideObjectName = "LightSwarmGuide";
    private const int TextureSize = 64;

    // 옅은 금빛 (샴페인 골드)
    private static readonly Color CoreColor = new Color(1f, 0.98f, 0.94f);
    private static readonly Color SparkColor = new Color(1f, 0.918f, 0.753f);
    private static readonly Color GlowColor = new Color(0.953f, 0.843f, 0.604f, 0.3f);
    private static readonly Color LightColor = new Color(1f, 0.941f, 0.824f);

    [MenuItem("Tools/Stage/빛무리 길 안내 생성 + 씬 연결")]
    private static void Run()
    {
        Texture2D texture = CreateDotTexture();
        Material material = CreateMaterial(texture);
        GameObject prefab = BuildPrefab(material);
        SetupScene(prefab);
    }

    // 가운데가 밝고 가장자리로 부드럽게 사라지는 흰 점
    private static Texture2D CreateDotTexture()
    {
        EnsureFolder(Path.GetDirectoryName(TexturePath).Replace('\\', '/'));

        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        var pixels = new Color32[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float u = (x + 0.5f) / TextureSize * 2f - 1f;
                float v = (y + 0.5f) / TextureSize * 2f - 1f;
                float falloff = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                byte alpha = (byte)Mathf.RoundToInt(falloff * falloff * byte.MaxValue);
                pixels[y * TextureSize + x] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, alpha);
            }
        }

        texture.SetPixels32(pixels);
        File.WriteAllBytes(TexturePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
    }

    // URP 파티클 Unlit, 투명 + 더하기 섞기 (겹칠수록 밝아진다)
    private static Material CreateMaterial(Texture2D texture)
    {
        EnsureFolder(Path.GetDirectoryName(MaterialPath).Replace('\\', '/'));

        var shader = Shader.Find(ParticleShaderName);
        if (shader == null)
        {
            Debug.LogError($"[LightSwarmSetup] {ParticleShaderName} 셰이더를 찾지 못했습니다.");
            return null;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        material.shader = shader;
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static GameObject BuildPrefab(Material material)
    {
        EnsureFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));

        var root = new GameObject("LightSwarm");
        LightSwarm swarm = root.AddComponent<LightSwarm>();

        ParticleSystem motes = CreateMotes(root.transform, material);
        ParticleSystem glow = CreateGlow(root.transform, material);
        ParticleSystem burst = CreateBurst(root.transform, material);
        Light light = CreateLight(root.transform);

        var serialized = new SerializedObject(swarm);
        SerializedProperty particles = serialized.FindProperty("_particles");
        particles.arraySize = 2;
        particles.GetArrayElementAtIndex(0).objectReferenceValue = motes;
        particles.GetArrayElementAtIndex(1).objectReferenceValue = glow;
        serialized.FindProperty("_disperseBurst").objectReferenceValue = burst;
        serialized.FindProperty("_light").objectReferenceValue = light;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // 빛 알갱이 무리
    private static ParticleSystem CreateMotes(Transform parent, Material material)
    {
        ParticleSystem particle = CreateParticle("Motes", parent, material);

        ParticleSystem.MainModule main = particle.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
        main.startColor = new ParticleSystem.MinMaxGradient(CoreColor, SparkColor);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.02f;
        main.maxParticles = 300;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.rateOverTime = 45f;

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;

        SetFadeInOut(particle, 0.2f);

        ParticleSystem.SizeOverLifetimeModule size = particle.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.3f)));

        ParticleSystem.NoiseModule noise = particle.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.8f;
        noise.scrollSpeed = 0.3f;

        return particle;
    }

    // 무리 가운데의 은은한 빛 (무리를 따라다닌다)
    private static ParticleSystem CreateGlow(Transform parent, Material material)
    {
        ParticleSystem particle = CreateParticle("Glow", parent, material);

        ParticleSystem.MainModule main = particle.main;
        main.startLifetime = 0.6f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1f);
        main.startColor = GlowColor;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 20;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.rateOverTime = 10f;

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.enabled = false;

        SetFadeInOut(particle, 0.4f);
        return particle;
    }

    // 흩어질 때 한 번에 퍼지는 알갱이
    private static ParticleSystem CreateBurst(Transform parent, Material material)
    {
        ParticleSystem particle = CreateParticle("DisperseBurst", parent, material);

        ParticleSystem.MainModule main = particle.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
        main.startColor = new ParticleSystem.MinMaxGradient(CoreColor, SparkColor);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 100;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = particle.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f;

        SetFadeInOut(particle, 0.05f);
        return particle;
    }

    private static ParticleSystem CreateParticle(string name, Transform parent, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem particle = go.AddComponent<ParticleSystem>();
        particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particle.main;
        main.loop = true;
        main.playOnAwake = true;
        main.duration = 1f;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return particle;
    }

    // 나타날 때 fadeIn 비율 동안 밝아지고, 끝으로 갈수록 사라진다
    private static void SetFadeInOut(ParticleSystem particle, float fadeIn)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0f, 1f) });

        ParticleSystem.ColorOverLifetimeModule color = particle.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(gradient);
    }

    private static Light CreateLight(Transform parent)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(parent, false);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = LightColor;
        light.intensity = 2.5f;
        light.range = 7f;
        light.shadows = LightShadows.None;
        return light;
    }

    private static void SetupScene(GameObject prefab)
    {
        LightSwarmGuide guide = Object.FindAnyObjectByType<LightSwarmGuide>(FindObjectsInactive.Include);
        if (guide == null)
        {
            var guideObject = new GameObject(GuideObjectName);
            Undo.RegisterCreatedObjectUndo(guideObject, "빛무리 길 안내 추가");
            guide = guideObject.AddComponent<LightSwarmGuide>();
        }

        LightSwarm swarm = Object.FindAnyObjectByType<LightSwarm>(FindObjectsInactive.Include);
        if (swarm == null && prefab != null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, guide.transform);
            Undo.RegisterCreatedObjectUndo(instance, "빛무리 배치");
            swarm = instance.GetComponent<LightSwarm>();
        }

        var routes = new List<GuideRoute>();
        AddTrainingRoute(routes, guide.transform);
        AddRoute(routes, guide.transform, StageZoneId.Stage1, StageZoneId.Stage2);
        AddRoute(routes, guide.transform, StageZoneId.Stage2, StageZoneId.Boss);

        var serialized = new SerializedObject(guide);
        SerializedProperty routeArray = serialized.FindProperty("_routes");
        routeArray.arraySize = routes.Count;
        for (int i = 0; i < routes.Count; i++)
            routeArray.GetArrayElementAtIndex(i).objectReferenceValue = routes[i];

        serialized.FindProperty("_swarm").objectReferenceValue = swarm;
        serialized.FindProperty("_rewardPanel").objectReferenceValue = Object.FindAnyObjectByType<UI_PurifyRewardPanel>(FindObjectsInactive.Include);
        serialized.FindProperty("_playerHealth").objectReferenceValue = Object.FindAnyObjectByType<PlayerHealth>(FindObjectsInactive.Include);
        serialized.FindProperty("_playerCamera").objectReferenceValue = Object.FindAnyObjectByType<PlayerCamera>(FindObjectsInactive.Include);
        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(guide.gameObject.scene);
        Selection.activeGameObject = guide.gameObject;

        if (routes.Count < 3)
            Debug.LogWarning($"[LightSwarmSetup] 길을 {routes.Count}개만 만들었습니다. 훈련장·스테이지 1·2·보스 구역(StageZone)과 스테이지 1·2 웨이브 시작 영역이 씬에 있는지 확인하세요.");

        if (serialized.FindProperty("_rewardPanel").objectReferenceValue == null)
            Debug.LogWarning("[LightSwarmSetup] 정화 보상 화면을 찾지 못했습니다. 정화한 뒤 정해진 시간만 기다렸다가 빛무리를 띄웁니다.");

        Debug.Log("[LightSwarmSetup] 빛무리 길 안내를 만들고 씬에 연결했습니다. 길(GuideRoute)을 선택해 경유점을 이동 길을 따라 다듬고 씬을 저장하세요.");
    }

    // from 구역을 정화하면 to 구역까지 안내하는 길
    private static void AddRoute(List<GuideRoute> routes, Transform parent, StageZoneId from, StageZoneId to)
    {
        WaveStartArea area = FindWaveStartArea(from);
        StageZone destination = FindZone(to);
        if (area == null || destination == null)
        {
            Debug.LogWarning($"[LightSwarmSetup] {from} → {to} 길: 웨이브 시작 영역 또는 다음 구역을 찾지 못해 건너뜁니다.");
            return;
        }

        GuideRoute route = FindOrCreateRoute(parent, $"GuideRoute_{from}_to_{to}", existing => existing.ClearedArea == area, out bool isNew);
        var serialized = new SerializedObject(route);
        serialized.FindProperty("_startTrigger").enumValueIndex = (int)GuideRoute.StartTrigger.ZoneCleared;
        serialized.FindProperty("_clearedArea").objectReferenceValue = area;
        serialized.FindProperty("_destination").objectReferenceValue = destination;
        if (isNew)
            serialized.FindProperty("_focusCamera").boolValue = true;

        serialized.ApplyModifiedProperties();
        FillDraftIfEmpty(route, isNew);
        routes.Add(route);
    }

    // 훈련장 밖으로 나가면 스테이지 1까지 안내하는 길
    private static void AddTrainingRoute(List<GuideRoute> routes, Transform parent)
    {
        StageZone training = FindZone(StageZoneId.Tutorial);
        StageZone destination = FindZone(StageZoneId.Stage1);
        if (training == null || destination == null)
        {
            Debug.LogWarning("[LightSwarmSetup] 훈련장 → 스테이지 1 길: 훈련장 또는 스테이지 1 구역을 찾지 못해 건너뜁니다.");
            return;
        }

        GuideRoute route = FindOrCreateRoute(parent, "GuideRoute_Tutorial_to_Stage1", existing => existing.LeftZone == training, out bool isNew);
        var serialized = new SerializedObject(route);
        serialized.FindProperty("_startTrigger").enumValueIndex = (int)GuideRoute.StartTrigger.LeaveZone;
        serialized.FindProperty("_leftZone").objectReferenceValue = training;
        serialized.FindProperty("_clearedArea").objectReferenceValue = null;
        serialized.FindProperty("_destination").objectReferenceValue = destination;
        if (isNew)
            serialized.FindProperty("_focusCamera").boolValue = false;

        serialized.ApplyModifiedProperties();
        FillDraftIfEmpty(route, isNew);
        routes.Add(route);
    }

    private static GuideRoute FindOrCreateRoute(Transform parent, string objectName, System.Predicate<GuideRoute> match, out bool isNew)
    {
        foreach (GuideRoute existing in Object.FindObjectsByType<GuideRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (match(existing))
            {
                isNew = false;
                return existing;
            }
        }

        var routeObject = new GameObject(objectName);
        Undo.RegisterCreatedObjectUndo(routeObject, "빛무리 길 추가");
        routeObject.transform.SetParent(parent, false);
        isNew = true;
        return routeObject.AddComponent<GuideRoute>();
    }

    // 새 길이거나 경유점이 모자라면 초안을 넣는다
    private static void FillDraftIfEmpty(GuideRoute route, bool isNew)
    {
        if (!isNew && route.IsValid)
            return;

        List<Vector3> draft = GuideRouteEditor.BuildDraft(route);
        if (draft == null)
            return;

        var serialized = new SerializedObject(route);
        SerializedProperty points = serialized.FindProperty("_points");
        points.arraySize = draft.Count;
        for (int i = 0; i < draft.Count; i++)
            points.GetArrayElementAtIndex(i).vector3Value = draft[i];

        serialized.ApplyModifiedProperties();
    }

    private static WaveStartArea FindWaveStartArea(StageZoneId zoneId)
    {
        foreach (WaveStartArea area in Object.FindObjectsByType<WaveStartArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (area.Zone != null && area.Zone.ZoneId == zoneId)
                return area;
        }

        return null;
    }

    private static StageZone FindZone(StageZoneId zoneId)
    {
        foreach (StageZone zone in Object.FindObjectsByType<StageZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (zone.ZoneId == zoneId)
                return zone;
        }

        return null;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
