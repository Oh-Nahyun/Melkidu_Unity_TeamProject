using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;

// 스테이지 클리어 분위기 연출 생성기 (에디터 전용).
// 1. 에셋 생성: 텍스처 설정, 머티리얼, 분위기 프리셋 3개, Volume 프로필, 파티클·횃불 불꽃 프리팹, 애니메이션 클립, Timeline, 연출 리그 프리팹.
//    다시 실행하면 같은 경로의 에셋을 새 값으로 덮어쓴다(GUID는 유지).
// 2. 현재 씬에 배치: 열린 씬에 연출 리그를 놓고 씬 조명·반사·플레이어·HUD를 연결한다. 씬 오브젝트는 수정하지 않는다.
// 3. 횃불 불꽃 배치: 열린 씬의 SM_Torch* 오브젝트마다 불꽃 프리팹을 자식으로 붙인다. 횃불 원본 에셋은 건드리지 않는다.
public static class AtmosphereBuilder
{
    private const string ImageDir = "Assets/04.Images/Environment/Atmosphere";
    private const string MaterialDir = "Assets/09.Materials/Environment/Atmosphere";
    private const string PrefabDir = "Assets/03.Prefabs/Environment/Atmosphere";
    private const string AnimDir = "Assets/07.Animations/Environment/Atmosphere";
    private const string DataDir = "Assets/11.ScriptableObjects/Atmosphere";

    private const string RigName = "ENV_StageClearRig";
    private const string FireName = "FX_TorchFire";
    private const string TorchPrefix = "SM_Torch";
    private const string FollowTargetName = "Player_HUDTest";
    private const string HudCanvasName = "HUD_Canvas";
    private const string EmissionRate = "EmissionModule.rateOverTime.scalar";

    private const string SkyShader = "ENV/Night Sky";
    private const string AdditiveShader = "ENV/Particle Additive";
    private const string AlphaShader = "ENV/Particle Alpha";

    // 연출 길이(초). 마지막 적 처치 = 0초
    private const float Duration = 8f;

    // 처음 보는 방향 기준으로 달을 왼쪽 위에 둔다
    private const float MoonYawFromView = -22f;

    // 달 크기(라디안)와 달무리 크기: 하늘에서 혼자 고고하게 빛나도록 조금 크게
    private const float MoonRadius = 0.06f;
    private const float MoonHaloSize = 0.5f;

    // 보스 등장에서 핏빛이 달에서부터 번지기 시작해 하늘을 다 덮는 시각(초)
    private const float BossSpreadStart = 1f;
    private const float BossSpreadEnd = 4.6f;

    // 보스 등장에서 하늘을 다 덮은 뒤, 덮인 아래의 하늘 비율을 전투로 바꾸는 시각(초)과 바꾸는 데 걸리는 시간
    private const float BossSpreadSettle = 4.7f;
    private const float BossSkySwapTime = 0.05f;

    // 번짐이 달에서 출발하는 첫 속도: 고르게 번질 때의 몇 배로 시작할지(클수록 처음에 빠르고 끝에서 느리다)
    private const float BloodSpreadStartSpeed = 2f;

    // Volume 우선순위: 씬 기본 Volume(0) 위에 전투 → 클리어 → 처치 순간 순서로 덮는다
    private const float CombatPriority = 50f;
    private const float CalmPriority = 51f;
    private const float BeatPriority = 52f;

    private static string RigPrefabPath => $"{PrefabDir}/{RigName}.prefab";
    private static string FirePrefabPath => $"{PrefabDir}/{FireName}.prefab";

    // 횃불 종류별 불꽃 위치(위에서부터 높이 비율)와 크기
    private static readonly TorchType[] TorchTypes =
    {
        new TorchType("SM_TorchLarge", 0.14f, 1.6f),
        new TorchType("SM_Torch_C", 0.06f, 1f),
        new TorchType("SM_Torch_b", 0.06f, 1f),
    };

    private static readonly TorchType DefaultTorch = new TorchType(TorchPrefix, 0.06f, 1f);

    [MenuItem("Tools/Atmosphere/1. 클리어 연출 에셋 생성")]
    private static void BuildAssets()
    {
        EnsureFolder(MaterialDir);
        EnsureFolder(PrefabDir);
        EnsureFolder(AnimDir);
        EnsureFolder(DataDir);

        Textures tex = ConfigureTextures();
        Materials mats = BuildMaterials(tex);
        States states = BuildStates();
        GameObject firePrefab = BuildTorchFire(mats);
        AssetDatabase.SaveAssets();

        TimelineAsset clearTimeline = BuildTimeline("TL_StageClear", BuildClips(), out List<AnimationTrack> clearTracks);
        TimelineAsset bossTimeline = BuildTimeline("TL_BossEntry", BuildBossEntryClips(), out List<AnimationTrack> bossTracks);
        BuildRig(mats, states, clearTimeline, bossTimeline, clearTracks.Concat(bossTracks).ToList());

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[AtmosphereBuilder] 클리어 연출 에셋을 만들었습니다. 리그: {RigPrefabPath}, 횃불 불꽃: {AssetDatabase.GetAssetPath(firePrefab)}");
    }

    [MenuItem("Tools/Atmosphere/2. 현재 씬에 클리어 연출 배치")]
    private static void PlaceInScene()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("클리어 연출", "먼저 '1. 클리어 연출 에셋 생성'을 실행하세요.", "확인");
            return;
        }

        var old = GameObject.Find(RigName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);

        var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(rig, "클리어 연출 배치");

        var directional = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(l => l.type == LightType.Directional && !l.transform.IsChildOf(rig.transform))
            .OrderByDescending(l => l.intensity)
            .ToList();
        ReflectionProbe[] probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Transform follow = FindFollowTarget();
        Canvas hud = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.name == HudCanvasName);

        var atmosphere = new SerializedObject(rig.GetComponent<StageAtmosphere>());
        atmosphere.FindProperty("_moonLight").objectReferenceValue = directional.FirstOrDefault();
        SetArray(atmosphere.FindProperty("_silencedLights"), directional.Skip(1).Cast<Object>().ToArray());
        SetArray(atmosphere.FindProperty("_reflectionProbes"), probes.Cast<Object>().ToArray());
        atmosphere.FindProperty("_followTarget").objectReferenceValue = follow;
        Camera viewCamera = follow != null ? follow.GetComponentInChildren<Camera>(true) : null;
        if (viewCamera != null)
            atmosphere.FindProperty("_moonAzimuth").floatValue = viewCamera.transform.eulerAngles.y + MoonYawFromView;
        atmosphere.ApplyModifiedProperties();

        var calm = new SerializedObject(rig.GetComponent<UI_HudCalm>());
        calm.FindProperty("_hudCanvas").objectReferenceValue = hud;
        calm.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(rig.scene);
        Selection.activeGameObject = rig;
        Debug.Log($"[AtmosphereBuilder] 배치 완료. 달빛: {Name(directional.FirstOrDefault())}, 끈 조명 {directional.Count - 1}개, 반사 {probes.Length}개, " +
                  $"따라갈 대상: {Name(follow)}, HUD: {Name(hud)}. Play 후 C = 클리어 연출, X = 전투로 되돌리기");
    }

    [MenuItem("Tools/Atmosphere/3. 현재 씬 횃불에 불꽃 배치")]
    private static void PlaceTorchFires()
    {
        GameObject firePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FirePrefabPath);
        if (firePrefab == null)
        {
            EditorUtility.DisplayDialog("횃불 불꽃", "먼저 '1. 클리어 연출 에셋 생성'을 실행하세요.", "확인");
            return;
        }

        int placed = 0;
        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Transform torch in all)
        {
            if (!IsTorchRoot(torch))
                continue;

            RemoveOldFires(torch);
            if (!TryGetBounds(torch, out Bounds bounds))
                continue;

            TorchType type = TorchTypes.FirstOrDefault(t => torch.name.StartsWith(t.Prefix));
            if (type.Prefix == null)
                type = DefaultTorch;

            var fire = (GameObject)PrefabUtility.InstantiatePrefab(firePrefab, torch);
            Undo.RegisterCreatedObjectUndo(fire, "횃불 불꽃 배치");
            fire.name = FireName;
            fire.transform.SetPositionAndRotation(
                new Vector3(bounds.center.x, bounds.max.y - bounds.size.y * type.TopOffset, bounds.center.z),
                Quaternion.identity);
            Vector3 parentScale = torch.lossyScale;
            fire.transform.localScale = new Vector3(
                type.Scale / Mathf.Max(Mathf.Abs(parentScale.x), 1e-4f),
                type.Scale / Mathf.Max(Mathf.Abs(parentScale.y), 1e-4f),
                type.Scale / Mathf.Max(Mathf.Abs(parentScale.z), 1e-4f));
            placed++;
        }

        if (placed > 0)
            EditorSceneManager.MarkSceneDirty(SceneManagerActiveScene());
        Debug.Log($"[AtmosphereBuilder] 횃불 {placed}개에 불꽃을 붙였습니다. 다시 실행하면 기존 불꽃을 지우고 새로 붙입니다.");
    }

    // ---------------- 텍스처 · 머티리얼 ----------------

    private static Textures ConfigureTextures()
    {
        var t = new Textures
        {
            Cloud = ConfigureTexture($"{ImageDir}/ENV_CloudNoise.png", true, TextureWrapMode.Repeat),
            Flame = ConfigureTexture($"{ImageDir}/FX_FlameSheet.png", false, TextureWrapMode.Clamp),
            Smoke = ConfigureTexture($"{ImageDir}/FX_SmokePuff.png", false, TextureWrapMode.Clamp),
            Dot = ConfigureTexture($"{ImageDir}/FX_SoftDot.png", false, TextureWrapMode.Clamp),
        };
        return t;
    }

    private static Texture2D ConfigureTexture(string path, bool isData, TextureWrapMode wrap)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError($"[AtmosphereBuilder] 텍스처가 없습니다: {path}");
            return null;
        }

        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = !isData;
        importer.alphaIsTransparency = !isData;
        importer.wrapMode = wrap;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Materials BuildMaterials(Textures tex)
    {
        Material sky = LoadOrCreateMaterial("MAT_NightSky", SkyShader);
        sky.SetTexture("_CloudTex", tex.Cloud);
        sky.SetFloat("_MoonSize", MoonRadius);
        sky.SetFloat("_HaloSize", MoonHaloSize);

        var m = new Materials
        {
            Sky = sky,
            Flame = ParticleMaterial("MAT_FX_Flame", AdditiveShader, tex.Flame, 1.4f, 0.15f),
            Ember = ParticleMaterial("MAT_FX_Ember", AdditiveShader, tex.Dot, 2.2f, 0.1f),
            Dust = ParticleMaterial("MAT_FX_Dust", AdditiveShader, tex.Dot, 1f, 0.2f),
            Ash = ParticleMaterial("MAT_FX_Ash", AlphaShader, tex.Dot, 1f, 0.1f),
            Smoke = ParticleMaterial("MAT_FX_Smoke", AlphaShader, tex.Smoke, 1f, 0.4f),
            Mist = ParticleMaterial("MAT_FX_GroundMist", AlphaShader, tex.Smoke, 1f, 2.5f),
        };
        EditorUtility.SetDirty(sky);
        return m;
    }

    private static Material ParticleMaterial(string name, string shader, Texture texture, float intensity, float softDistance)
    {
        Material mat = LoadOrCreateMaterial(name, shader);
        mat.SetTexture("_MainTex", texture);
        mat.SetFloat("_Intensity", intensity);
        mat.SetFloat("_SoftDistance", softDistance);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreateMaterial(string name, string shaderName)
    {
        string path = $"{MaterialDir}/{name}.mat";
        var shader = Shader.Find(shaderName);
        if (shader == null)
            Debug.LogError($"[AtmosphereBuilder] 셰이더를 찾지 못했습니다: {shaderName}");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.shader = shader;
        return mat;
    }

    // ---------------- 분위기 프리셋 · Volume 프로필 ----------------

    private static States BuildStates()
    {
        VolumeProfile combatProfile = BuildProfile("VP_Combat_RedNight", p =>
        {
            ColorAdjustments c = p.Add<ColorAdjustments>();
            c.postExposure.Override(0.5f);
            c.contrast.Override(6f);
            c.colorFilter.Override(new Color(1f, 0.88f, 0.86f));
            c.saturation.Override(-15f);
            Vignette v = p.Add<Vignette>();
            v.intensity.Override(0.3f);
            v.smoothness.Override(0.5f);
            Bloom b = p.Add<Bloom>();
            b.threshold.Override(1f);
            b.intensity.Override(0.5f);
            b.scatter.Override(0.65f);
            NoScreenFlare(p);
        });
        VolumeProfile blueProfile = BuildProfile("VP_Calm_BlueMoon", p => CalmProfile(p, new Color(0.82f, 0.9f, 1f), -35f, -18f, Color.white));
        VolumeProfile goldProfile = BuildProfile("VP_Calm_GoldMoon", p => CalmProfile(p, new Color(0.84f, 0.9f, 1f), -30f, -12f, new Color(1f, 0.93f, 0.8f)));
        BuildProfile("VP_ClearBeat", p =>
        {
            ColorAdjustments c = p.Add<ColorAdjustments>();
            c.saturation.Override(-85f);
            c.contrast.Override(10f);
        });

        var s = new States
        {
            // 전투 밤: 위는 짙은 남보라, 지평선 쪽 구름이 주홍빛으로 불타고, 달은 밝은 호박빛으로 고고히 빛난다
            Combat = BuildState("ATM_Combat_RedNight", combatProfile, new StateValues
            {
                Zenith = new Color(0.035f, 0.025f, 0.075f),
                Horizon = new Color(0.5f, 0.12f, 0.08f),
                CloudDark = new Color(0.09f, 0.04f, 0.09f),
                CloudLit = new Color(1f, 0.36f, 0.12f),
                CloudHorizonLit = 0.9f,
                CloudCoverage = 0.44f,
                Moon = new Color(1f, 0.64f, 0.32f),
                MoonIntensity = 2.4f,
                Halo = 0.45f,
                Stars = 0.25f,
                Light = new Color(1f, 0.58f, 0.45f),
                LightIntensity = 1.6f,
                AmbientSky = new Color(0.46f, 0.26f, 0.34f),
                AmbientEquator = new Color(0.34f, 0.16f, 0.15f),
                AmbientGround = new Color(0.13f, 0.06f, 0.06f),
                Reflection = 0.2f,
                Fog = new Color(0.2f, 0.07f, 0.09f),
                FogDensity = 0.0035f,
            }),
            Blue = BuildState("ATM_Calm_BlueMoon", blueProfile, CalmValues(new Color(0.7f, 0.86f, 1f), 1.8f, new Color(0.7f, 0.86f, 1f), 0.45f, new Color(0.55f, 0.68f, 1f))),
            Gold = BuildState("ATM_Calm_GoldMoon", goldProfile, CalmValues(new Color(1f, 0.8f, 0.22f), 1.25f, new Color(1f, 0.82f, 0.4f), 0.18f, new Color(0.72f, 0.74f, 0.85f))),
        };
        return s;
    }

    private static void CalmProfile(VolumeProfile p, Color filter, float saturation, float temperature, Color bloomTint)
    {
        ColorAdjustments c = p.Add<ColorAdjustments>();
        c.postExposure.Override(0.6f);
        c.contrast.Override(4f);
        c.colorFilter.Override(filter);
        c.saturation.Override(saturation);
        WhiteBalance w = p.Add<WhiteBalance>();
        w.temperature.Override(temperature);
        Vignette v = p.Add<Vignette>();
        v.intensity.Override(0.2f);
        v.smoothness.Override(0.5f);
        Bloom b = p.Add<Bloom>();
        b.threshold.Override(0.95f);
        b.intensity.Override(0.9f);
        b.scatter.Override(0.75f);
        b.tint.Override(bloomTint);
        NoScreenFlare(p);
    }

    private static void NoScreenFlare(VolumeProfile p)
    {
        ScreenSpaceLensFlare flare = p.Add<ScreenSpaceLensFlare>();
        flare.intensity.Override(0f);
    }

    private static StateValues CalmValues(Color moon, float moonIntensity, Color cloudLit, float halo, Color light)
    {
        return new StateValues
        {
            Zenith = new Color(0.008f, 0.016f, 0.045f),
            Horizon = new Color(0.05f, 0.085f, 0.16f),
            CloudDark = new Color(0.025f, 0.035f, 0.07f),
            CloudLit = cloudLit,
            CloudHorizonLit = 0.15f,
            CloudCoverage = 0.6f,
            Moon = moon,
            MoonIntensity = moonIntensity,
            Halo = halo,
            Stars = 1f,
            Light = light,
            LightIntensity = 1.9f,
            AmbientSky = new Color(0.46f, 0.56f, 0.78f),
            AmbientEquator = new Color(0.32f, 0.38f, 0.52f),
            AmbientGround = new Color(0.15f, 0.17f, 0.23f),
            Reflection = 0.3f,
            Fog = new Color(0.05f, 0.08f, 0.14f),
            FogDensity = 0.003f,
        };
    }

    private static VolumeProfile BuildProfile(string name, System.Action<VolumeProfile> fill)
    {
        VolumeProfile profile = LoadOrCreate<VolumeProfile>($"{DataDir}/{name}.asset");
        foreach (VolumeComponent component in profile.components)
            Object.DestroyImmediate(component, true);
        profile.components.Clear();

        fill(profile);
        foreach (VolumeComponent component in profile.components)
        {
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
        }

        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static AtmosphereState BuildState(string name, VolumeProfile profile, StateValues v)
    {
        AtmosphereState state = LoadOrCreate<AtmosphereState>($"{DataDir}/{name}.asset");
        var so = new SerializedObject(state);
        so.FindProperty("_zenithColor").colorValue = v.Zenith;
        so.FindProperty("_horizonColor").colorValue = v.Horizon;
        so.FindProperty("_cloudDarkColor").colorValue = v.CloudDark;
        so.FindProperty("_cloudLitColor").colorValue = v.CloudLit;
        so.FindProperty("_cloudHorizonLit").floatValue = v.CloudHorizonLit;
        so.FindProperty("_cloudCoverage").floatValue = v.CloudCoverage;
        so.FindProperty("_moonColor").colorValue = v.Moon;
        so.FindProperty("_moonIntensity").floatValue = v.MoonIntensity;
        so.FindProperty("_haloStrength").floatValue = v.Halo;
        so.FindProperty("_starStrength").floatValue = v.Stars;
        so.FindProperty("_lightColor").colorValue = v.Light;
        so.FindProperty("_lightIntensity").floatValue = v.LightIntensity;
        so.FindProperty("_ambientSkyColor").colorValue = v.AmbientSky;
        so.FindProperty("_ambientEquatorColor").colorValue = v.AmbientEquator;
        so.FindProperty("_ambientGroundColor").colorValue = v.AmbientGround;
        so.FindProperty("_reflectionIntensity").floatValue = v.Reflection;
        so.FindProperty("_fogColor").colorValue = v.Fog;
        so.FindProperty("_fogDensity").floatValue = v.FogDensity;
        so.FindProperty("_volumeProfile").objectReferenceValue = profile;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(state);
        return state;
    }

    // ---------------- 파티클 ----------------

    private static GameObject BuildTorchFire(Materials m)
    {
        // 예전 방식(파티클에 붙인 빛)은 이 프로젝트에서 빛이 켜지지 않아 실제 Point Light로 바꿨다. 남은 옛 프리팹은 지운다
        AssetDatabase.DeleteAsset($"{PrefabDir}/FX_TorchLight.prefab");

        var root = new GameObject(FireName);

        ParticleSystem flame = AddParticle(root, "Flame", m.Flame, false, 40);
        ParticleSystem.MainModule main = flame.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.62f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        main.startColor = new Color(1f, 0.88f, 0.75f);
        SetRate(flame, 22f);
        ConeUp(flame, 6f, 0.05f);
        SizeOverLife(flame, 0.6f, 1f, 0.3f);
        ColorOverLife(flame, new Color(1f, 0.95f, 0.85f), new Color(1f, 0.6f, 0.4f), new Color(0.8f, 0.3f, 0.15f), 0.15f, 0.6f, 0.8f);
        ParticleSystem.TextureSheetAnimationModule sheet = flame.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 4;
        sheet.numTilesY = 4;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        Noise(flame, 0.1f, 1.5f);

        ParticleSystem sparks = AddParticle(root, "Sparks", m.Ember, true, 30);
        main = sparks.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.025f);
        main.startColor = new Color(1f, 0.55f, 0.18f);
        main.gravityModifier = -0.1f;
        SetRate(sparks, 3f);
        ConeUp(sparks, 15f, 0.05f);
        ColorOverLife(sparks, Color.white, Color.white, new Color(1f, 0.4f, 0.1f), 0.05f, 0.6f, 1f);
        Noise(sparks, 0.4f, 1f);
        Stretch(sparks, 0.08f);

        ParticleSystem smoke = AddParticle(root, "Smoke", m.Smoke, true, 20);
        smoke.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        main = smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.08f, 0.07f, 0.07f, 0.35f);
        SetRate(smoke, 2.5f);
        ConeUp(smoke, 10f, 0.05f);
        SizeOverLife(smoke, 0.6f, 1.1f, 1.6f);
        ColorOverLife(smoke, Color.white, Color.white, Color.white, 0.15f, 0.5f, 0.6f);

        // 불빛: 주변 벽·바닥을 비추는 Point Light (그림자 없음)
        var glow = new GameObject("Glow");
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0f, 0.25f, 0f);
        Light glowLight = glow.AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = new Color(1f, 0.55f, 0.25f);
        glowLight.range = 7f;
        glowLight.intensity = 3f;
        glowLight.shadows = LightShadows.None;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, FirePrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void BuildAtmosphereParticles(Transform parent, Materials m)
    {
        GameObject root = parent.gameObject;

        // 전투: 떠오르는 불씨
        ParticleSystem embers = AddParticle(root, "Embers", m.Ember, true, 600);
        ParticleSystem.MainModule main = embers.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.12f), new Color(1f, 0.72f, 0.28f));
        main.gravityModifier = -0.03f;
        main.prewarm = true;
        SetRate(embers, 60f);
        BoxUp(embers, new Vector3(40f, 40f, 2f), new Vector3(0f, 0.5f, 0f));
        ColorOverLife(embers, Color.white, Color.white, Color.white, 0.1f, 0.7f, 1f);
        Noise(embers, 0.5f, 0.3f);
        Stretch(embers, 0.06f);

        // 처치 후: 식은 재가 천천히 떨어진다
        ParticleSystem ash = AddParticle(root, "Ash", m.Ash, true, 400);
        main = ash.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        main.startColor = new Color(0.55f, 0.53f, 0.5f, 0.8f);
        main.gravityModifier = 0.03f;
        SetRate(ash, 0f);
        BoxUp(ash, new Vector3(30f, 30f, 1f), new Vector3(0f, 7f, 0f));
        ColorOverLife(ash, Color.white, Color.white, Color.white, 0.15f, 0.8f, 1f);
        Noise(ash, 0.6f, 0.4f);

        // 고요한 밤: 달빛을 받은 먼지
        ParticleSystem dust = AddParticle(root, "Dust", m.Dust, true, 200);
        main = dust.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
        main.startColor = new Color(0.85f, 0.9f, 1f, 0.5f);
        SetRate(dust, 0f);
        BoxUp(dust, new Vector3(24f, 24f, 5f), new Vector3(0f, 2.5f, 0f));
        ColorOverLife(dust, Color.white, Color.white, Color.white, 0.2f, 0.8f, 1f);
        Noise(dust, 0.15f, 0.2f);

        // 고요한 밤: 땅에 낮게 깔린 안개
        ParticleSystem mist = AddParticle(root, "GroundMist", m.Mist, true, 200);
        main = mist.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.04f);
        main.startSize = new ParticleSystem.MinMaxCurve(8f, 14f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.55f, 0.62f, 0.75f, 0.1f);
        SetRate(mist, 0f);
        BoxUp(mist, new Vector3(60f, 60f, 0.5f), new Vector3(0f, 0.6f, 0f));
        ColorOverLife(mist, Color.white, Color.white, Color.white, 0.25f, 0.7f, 1f);
        ParticleSystem.RotationOverLifetimeModule spin = mist.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
    }

    private static ParticleSystem AddParticle(GameObject parent, string name, Material material, bool worldSpace, int maxParticles)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.playOnAwake = true;
        main.maxParticles = maxParticles;
        main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    private static void SetRate(ParticleSystem ps, float rate)
    {
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;
    }

    private static void ConeUp(ParticleSystem ps, float angle, float radius)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = radius;
        shape.rotation = new Vector3(-90f, 0f, 0f);
    }

    // Box는 로컬 +Z로 뿜으므로 -90도 눕혀 위로 뿜게 한다(scale의 z가 높이)
    private static void BoxUp(ParticleSystem ps, Vector3 scale, Vector3 position)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = scale;
        shape.position = position;
        shape.rotation = new Vector3(-90f, 0f, 0f);
    }

    private static void SizeOverLife(ParticleSystem ps, float start, float mid, float end)
    {
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        var curve = new AnimationCurve(new Keyframe(0f, start), new Keyframe(0.35f, mid), new Keyframe(1f, end));
        size.size = new ParticleSystem.MinMaxCurve(Mathf.Max(start, Mathf.Max(mid, end)), Normalize(curve));
    }

    private static AnimationCurve Normalize(AnimationCurve curve)
    {
        float max = curve.keys.Max(k => k.value);
        Keyframe[] keys = curve.keys.Select(k => new Keyframe(k.time, k.value / max)).ToArray();
        return new AnimationCurve(keys);
    }

    // 나타남(fadeIn) → 유지 → 사라짐. 색은 처음·중간·끝 세 단계
    private static void ColorOverLife(ParticleSystem ps, Color start, Color mid, Color end, float fadeIn, float fadeOutStart, float peakAlpha)
    {
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(mid, 0.5f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, fadeIn), new GradientAlphaKey(peakAlpha, fadeOutStart), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    private static void Noise(ParticleSystem ps, float strength, float frequency)
    {
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = strength;
        noise.frequency = frequency;
        noise.scrollSpeed = 0.2f;
        noise.quality = ParticleSystemNoiseQuality.Medium;
    }

    private static void Stretch(ParticleSystem ps, float velocityScale)
    {
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = velocityScale;
        renderer.lengthScale = 1.5f;
    }

    // ---------------- 애니메이션 클립 · Timeline ----------------

    private static Dictionary<string, AnimationClip> BuildClips()
    {
        var clips = new Dictionary<string, AnimationClip>
        {
            ["시간"] = Clip("ANIM_Clear_Time",
                Field<StageClearSequence>("_timeScale", 0f, 0.3f, 0.45f, 0.3f, 0.8f, 1f)),
            // HUD는 사라지지 않는다. 처치 순간 잠깐 잿빛으로 식었다가 원래 색으로 돌아온다
            ["HUD"] = Clip("ANIM_Clear_Hud",
                Field<UI_HudCalm>("_desaturate", 0f, 0f, 0.4f, 0.7f, 1.2f, 0.7f, 3.5f, 0f),
                Field<UI_HudCalm>("_alpha", 0f, 1f)),
            ["하늘"] = Clip("ANIM_Clear_Sky",
                Field<StageAtmosphere>("_skyBlend", 0f, 0f, 0.5f, 0f, 4.5f, 1f),
                Field<StageAtmosphere>("_bloodSpread", 0f, 0f)),
            ["달빛·주변광"] = Clip("ANIM_Clear_Light",
                Field<StageAtmosphere>("_lightBlend", 0f, 0f, 0.8f, 0f, 4f, 1f)),
            ["안개"] = Clip("ANIM_Clear_Fog",
                Field<StageAtmosphere>("_fogBlend", 0f, 0f, 0.5f, 0f, 5f, 1f)),
            ["후처리"] = Clip("ANIM_Clear_Post",
                Field<StageAtmosphere>("_postBlend", 0f, 0f, 0.5f, 0f, 6f, 1f),
                Field<StageAtmosphere>("_beatWeight", 0f, 0f, 0.08f, 1f, 0.5f, 1f, 1.2f, 0f)),
            ["입자"] = Clip("ANIM_Clear_Particles",
                Emission("Particles/Embers", 0f, 60f, 0.5f, 60f, 1f, 0f),
                Emission("Particles/Ash", 0f, 0f, 0.5f, 0f, 0.8f, 35f, 2.5f, 35f, 3.5f, 0f),
                Emission("Particles/Dust", 0f, 0f, 3.5f, 0f, 6f, 14f),
                Emission("Particles/GroundMist", 0f, 0f, 3f, 0f, 6f, 6f)),
        };
        return clips;
    }

    // 보스 등장: 클리어의 반대. 핏빛이 달에서부터 멈추지 않고 하늘 전체로 번진다(1~4.6초). 달이 가장 먼저 물든다.
    // 땅(달빛·안개·후처리)은 하늘보다 조금 늦게 따라 물든다. 먼지·안개가 걷히며 불씨가 다시 날린다.
    // 하늘을 다 덮은 뒤(4.7초) 덮인 아래의 하늘 비율을 전투(0)로 바꿔 둔다 → 화면은 그대로이고,
    // 다음 클리어 Timeline이 0초에 번짐을 0으로 돌려도 같은 전투 하늘이 이어진다.
    private static Dictionary<string, AnimationClip> BuildBossEntryClips()
    {
        var clips = new Dictionary<string, AnimationClip>
        {
            ["시간"] = Clip("ANIM_Boss_Time",
                Field<StageClearSequence>("_timeScale", 0f, 1f)),
            ["HUD"] = Clip("ANIM_Boss_Hud",
                Field<UI_HudCalm>("_desaturate", 0f, 0f),
                Field<UI_HudCalm>("_alpha", 0f, 1f)),
            ["하늘"] = Clip("ANIM_Boss_Sky",
                Field<StageAtmosphere>("_skyBlend", 0f, 1f, BossSpreadSettle, 1f, BossSpreadSettle + BossSkySwapTime, 0f),
                FieldCurve<StageAtmosphere>("_bloodSpread", BloodSpreadCurve())),
            ["달빛·주변광"] = Clip("ANIM_Boss_Light",
                Field<StageAtmosphere>("_lightBlend", 0f, 1f, 2.4f, 1f, 4.8f, 0f)),
            ["안개"] = Clip("ANIM_Boss_Fog",
                Field<StageAtmosphere>("_fogBlend", 0f, 1f, 2.6f, 1f, 5f, 0f)),
            ["후처리"] = Clip("ANIM_Boss_Post",
                Field<StageAtmosphere>("_postBlend", 0f, 1f, 2.4f, 1f, 5f, 0f),
                Field<StageAtmosphere>("_beatWeight", 0f, 0f)),
            ["입자"] = Clip("ANIM_Boss_Particles",
                Emission("Particles/Embers", 0f, 0f, 3.6f, 0f, 4.8f, 60f),
                Emission("Particles/Ash", 0f, 0f),
                Emission("Particles/Dust", 0f, 14f, 2f, 0f),
                Emission("Particles/GroundMist", 0f, 6f, 3f, 0f)),
        };
        return clips;
    }

    // 번짐은 달에서 바로 빠르게 출발해 점점 느려지며 하늘을 다 덮는다(시작에서 머뭇거리지 않게 처음 접선을 세운다)
    private static AnimationCurve BloodSpreadCurve()
    {
        float startSlope = BloodSpreadStartSpeed / (BossSpreadEnd - BossSpreadStart);
        return new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(BossSpreadStart, 0f, 0f, startSlope),
            new Keyframe(BossSpreadEnd, 1f, 0f, 0f),
            new Keyframe(Duration, 1f, 0f, 0f));
    }

    private static CurveEntry Field<T>(string field, params float[] timeValue) where T : Component
    {
        return FieldCurve<T>(field, Ease(timeValue));
    }

    // 직접 만든 곡선을 컴포넌트 필드에 건다(키 사이를 부드럽게 잇는 Ease로 표현할 수 없는 곡선용)
    private static CurveEntry FieldCurve<T>(string field, AnimationCurve curve) where T : Component
    {
        return new CurveEntry(EditorCurveBinding.FloatCurve(string.Empty, typeof(T), field), curve);
    }

    private static CurveEntry Emission(string path, params float[] timeValue)
    {
        return new CurveEntry(EditorCurveBinding.FloatCurve(path, typeof(ParticleSystem), EmissionRate), Ease(timeValue));
    }

    // (시간, 값) 쌍을 받아 키마다 접선을 평평하게 둔다 → 키 사이가 부드럽게 들어가고 나온다. 끝은 연출 길이까지 유지
    private static AnimationCurve Ease(float[] timeValue)
    {
        var keys = new List<Keyframe>();
        for (int i = 0; i + 1 < timeValue.Length; i += 2)
            keys.Add(new Keyframe(timeValue[i], timeValue[i + 1], 0f, 0f));
        keys.Add(new Keyframe(Duration, keys[keys.Count - 1].value, 0f, 0f));
        return new AnimationCurve(keys.ToArray());
    }

    private static AnimationClip Clip(string name, params CurveEntry[] curves)
    {
        var clip = new AnimationClip { name = name, frameRate = 60f };
        foreach (CurveEntry entry in curves)
            AnimationUtility.SetEditorCurve(clip, entry.Binding, entry.Curve);

        string path = $"{AnimDir}/{name}.anim";
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        EditorUtility.CopySerialized(clip, existing);
        existing.name = name;
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static TimelineAsset BuildTimeline(string name, Dictionary<string, AnimationClip> clips, out List<AnimationTrack> tracks)
    {
        string path = $"{AnimDir}/{name}.playable";
        TimelineAsset timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
        if (timeline == null)
        {
            timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, path);
        }

        foreach (TrackAsset old in timeline.GetRootTracks().ToList())
            timeline.DeleteTrack(old);

        tracks = new List<AnimationTrack>();
        foreach (KeyValuePair<string, AnimationClip> pair in clips)
        {
            AnimationTrack track = timeline.CreateTrack<AnimationTrack>(null, pair.Key);
            TimelineClip clip = track.CreateClip(pair.Value);
            clip.start = 0d;
            clip.duration = Duration;
            clip.displayName = pair.Key;
            tracks.Add(track);
        }

        timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
        timeline.fixedDuration = Duration;
        EditorUtility.SetDirty(timeline);
        return timeline;
    }

    // ---------------- 연출 리그 프리팹 ----------------

    private static void BuildRig(Materials m, States s, TimelineAsset clearTimeline, TimelineAsset bossTimeline, List<AnimationTrack> tracks)
    {
        var root = new GameObject(RigName);
        Animator animator = root.AddComponent<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        PlayableDirector director = root.AddComponent<PlayableDirector>();
        StageAtmosphere atmosphere = root.AddComponent<StageAtmosphere>();
        StageClearSequence sequence = root.AddComponent<StageClearSequence>();
        UI_HudCalm hudCalm = root.AddComponent<UI_HudCalm>();

        Transform volumes = new GameObject("Volumes").transform;
        volumes.SetParent(root.transform, false);
        Volume combat = AddVolume(volumes, "Combat", CombatPriority, 1f);
        Volume calm = AddVolume(volumes, "Calm", CalmPriority, 0f);
        Volume beat = AddVolume(volumes, "ClearBeat", BeatPriority, 0f);
        beat.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{DataDir}/VP_ClearBeat.asset");

        Transform particles = new GameObject("Particles").transform;
        particles.SetParent(root.transform, false);
        BuildAtmosphereParticles(particles, m);

        // 두 Timeline 트랙을 모두 같은 Animator에 묶어 두고, 재생할 때 StageClearSequence가 Timeline만 바꿔 끼운다
        director.playableAsset = clearTimeline;
        director.playOnAwake = false;
        director.extrapolationMode = DirectorWrapMode.Hold;
        director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
        foreach (AnimationTrack track in tracks)
            director.SetGenericBinding(track, animator);

        var so = new SerializedObject(atmosphere);
        so.FindProperty("_combatState").objectReferenceValue = s.Combat;
        so.FindProperty("_calmState").objectReferenceValue = s.Gold;
        so.FindProperty("_skyMaterial").objectReferenceValue = m.Sky;
        so.FindProperty("_particleRoot").objectReferenceValue = particles;
        so.FindProperty("_combatVolume").objectReferenceValue = combat;
        so.FindProperty("_calmVolume").objectReferenceValue = calm;
        so.FindProperty("_beatVolume").objectReferenceValue = beat;
        so.ApplyModifiedPropertiesWithoutUndo();

        var seq = new SerializedObject(sequence);
        seq.FindProperty("_director").objectReferenceValue = director;
        seq.FindProperty("_clearTimeline").objectReferenceValue = clearTimeline;
        seq.FindProperty("_bossEntryTimeline").objectReferenceValue = bossTimeline;
        seq.FindProperty("_hudCalm").objectReferenceValue = hudCalm;
        seq.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, RigPrefabPath);
        Object.DestroyImmediate(root);
    }

    private static Volume AddVolume(Transform parent, string name, float priority, float weight)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = priority;
        volume.weight = weight;
        return volume;
    }

    // ---------------- 씬 도우미 ----------------

    private static Transform FindFollowTarget()
    {
        var player = GameObject.Find(FollowTargetName);
        if (player != null)
            return player.transform;

        Camera cam = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c => c.isActiveAndEnabled);
        return cam != null ? cam.transform : null;
    }

    private static bool IsTorchRoot(Transform t)
    {
        if (!t.name.StartsWith(TorchPrefix))
            return false;

        return t.parent == null || !t.parent.name.StartsWith(TorchPrefix);
    }

    private static void RemoveOldFires(Transform torch)
    {
        for (int i = torch.childCount - 1; i >= 0; i--)
        {
            Transform child = torch.GetChild(i);
            if (child.name == FireName)
                Undo.DestroyObjectImmediate(child.gameObject);
        }
    }

    private static bool TryGetBounds(Transform torch, out Bounds bounds)
    {
        Renderer[] renderers = torch.GetComponentsInChildren<Renderer>(true)
            .Where(r => !(r is ParticleSystemRenderer))
            .ToArray();
        bounds = default;
        if (renderers.Length == 0)
            return false;

        bounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
            bounds.Encapsulate(r.bounds);
        return true;
    }

    private static UnityEngine.SceneManagement.Scene SceneManagerActiveScene()
    {
        return UnityEngine.SceneManagement.SceneManager.GetActiveScene();
    }

    private static void SetArray(SerializedProperty property, Object[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static string Name(Object obj)
    {
        return obj != null ? obj.name : "(없음)";
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null)
            return asset;

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private readonly struct TorchType
    {
        public readonly string Prefix;
        public readonly float TopOffset;
        public readonly float Scale;

        public TorchType(string prefix, float topOffset, float scale)
        {
            Prefix = prefix;
            TopOffset = topOffset;
            Scale = scale;
        }
    }

    private readonly struct CurveEntry
    {
        public readonly EditorCurveBinding Binding;
        public readonly AnimationCurve Curve;

        public CurveEntry(EditorCurveBinding binding, AnimationCurve curve)
        {
            Binding = binding;
            Curve = curve;
        }
    }

    private struct Textures
    {
        public Texture2D Cloud;
        public Texture2D Flame;
        public Texture2D Smoke;
        public Texture2D Dot;
    }

    private struct Materials
    {
        public Material Sky;
        public Material Flame;
        public Material Ember;
        public Material Dust;
        public Material Ash;
        public Material Smoke;
        public Material Mist;
    }

    private struct States
    {
        public AtmosphereState Combat;
        public AtmosphereState Blue;
        public AtmosphereState Gold;
    }

    private struct StateValues
    {
        public Color Zenith;
        public Color Horizon;
        public Color CloudDark;
        public Color CloudLit;
        public float CloudHorizonLit;
        public float CloudCoverage;
        public Color Moon;
        public float MoonIntensity;
        public float Halo;
        public float Stars;
        public Color Light;
        public float LightIntensity;
        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;
        public float Reflection;
        public Color Fog;
        public float FogDensity;
    }
}
