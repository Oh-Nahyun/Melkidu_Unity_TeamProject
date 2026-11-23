using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

// 엘리트 등장 연출 프로토타입 생성기 (에디터 전용).
// 1. 에셋 생성: 연출 리그·포효 파동 프리팹, 리그 애니메이션 클립 2개, 이벤트를 뺀 엘리트 클립 복사본, Timeline 2개(도약·짧은 버전).
//    이미 있는 에셋은 손으로 다듬었을 수 있으므로 건너뛴다. 처음부터 다시 만들려면 「에셋 다시 만들기」를 쓴다.
// 2. 테스트 씬 생성: EliteTestScene을 복사해 엘리트를 빼고 디렉터·테스터·GameTimeController를 넣는다.
// 3. 실제 맵 테스트 씬 생성: Real_Test_Map을 통째로 복사해 같은 것들을 넣는다(원본은 건드리지 않는다).
// 연출 좌표는 리그 로컬 공간이다. 원점 = 밟힐 잡몹의 처음 위치, +Z = 플레이어 쪽.
public static class EliteIntroBuilder
{
    private const string PrefabDir = "Assets/03.Prefabs/Elite/Intro";
    private const string AnimationDir = "Assets/07.Animations/Elite/Intro";
    private const string RigPrefabPath = PrefabDir + "/EliteIntroRig.prefab";

    private const string SourceScenePath = "Assets/01.Scenes/Test/HYC/EliteTestScene.unity";
    private const string TestScenePath = "Assets/01.Scenes/Test/HYC/EliteIntroTest.unity";

    private const string ElitePrefabPath = "Assets/03.Prefabs/Elite/EliteMonster.prefab";
    private const string MobPrefabPath = "Assets/03.Prefabs/NormalMonster/NormalMonster.prefab";
    private const string JumpClipPath = "Assets/07.Animations/Elite/@anim_sword_Jump.FBX";
    private const string RunClipPath = "Assets/07.Animations/Elite/@anim_sword_run.FBX";
    private const string RageClipPath = "Assets/07.Animations/Elite/@anim_sword_rage.FBX";
    private const string IdleClipPath = "Assets/07.Animations/Elite/@anim_sword_idle_1.FBX";

    // 포효 파동: 셰이더는 10.Shaders/EliteRoarShockwave.shader
    private const string MaterialDir = "Assets/09.Materials/Elite";
    private const string ShockwaveShaderName = "Melkidu/VFX/EliteRoarShockwave";
    private const string ShockwaveMaterialPath = MaterialDir + "/M_EliteRoarShockwave.mat";
    private const string ShockwavePrefabPath = PrefabDir + "/VFX_EliteRoarShockwave.prefab";
    private const string LightShakePath = "Assets/11.ScriptableObjects/CameraShake/CS_Light.asset";
    private const string HeavyShakePath = "Assets/11.ScriptableObjects/CameraShake/CS_Heavy.asset";
    private const string StompSoundPath = "Assets/06.Sounds/Elite/Cues/Cue_Elite_SlamGround.asset";
    private const string RoarSoundPath = "Assets/06.Sounds/Elite/Cues/Cue_Elite_RageRoar.asset";
    private const string StompVfxPath = "Assets/03.Prefabs/Elite/VFX/VFX_EliteLandingDust.prefab";
    private const string LandingDustMaterialPath = "Assets/09.Materials/Elite/M_EliteSlashDust.mat";

    // 착지 먼지: 바닥을 따라 퍼지는 고리 + 위로 피어오르는 뭉게 연기
    private const int LandingRingCount = 40;
    private const float LandingRingRadius = 0.6f;
    private const int LandingPuffCount = 12;
    private const float LandingDustDuration = 1f;
    private const float LandingDustDampen = 0.2f;
    private const float LandingDustGravity = -0.04f;
    private static readonly Vector2 LandingRingLifetime = new Vector2(0.7f, 1.2f);
    private static readonly Vector2 LandingRingSpeed = new Vector2(4f, 7f);
    private static readonly Vector2 LandingRingSize = new Vector2(0.8f, 1.6f);
    private static readonly Vector2 LandingPuffLifetime = new Vector2(1f, 1.5f);
    private static readonly Vector2 LandingPuffSpeed = new Vector2(1f, 2.5f);
    private static readonly Vector2 LandingPuffSize = new Vector2(0.8f, 1.4f);
    private static readonly Color LandingDustColor = new Color(0.55f, 0.45f, 0.38f, 0.45f);
    private const float LandingDustStartScale = 0.6f;
    private const float LandingDustEndScale = 1.4f;
    private const float LandingDustFadeInEnd = 0.1f;

    // 파티클 모양 회전: 고리는 바닥에 눕히고, 뭉게 연기는 위를 향하게 한다
    private static readonly Vector3 FlatShapeRotation = new Vector3(90f, 0f, 0f);
    private static readonly Vector3 UpShapeRotation = new Vector3(-90f, 0f, 0f);

    private const string RealMapSourcePath = "Assets/01.Scenes/Test/SJY/Real_Test_Map.unity";
    private const string RealMapScenePath = "Assets/01.Scenes/Test/HYC/EliteIntroTest_RealMap.unity";
    private const string RealMapPlayerName = "Player_Stage";
    private const string RealMapHudTesterName = "HUD_TestRig";

    private const string EliteSceneObjectName = "EliteMonster";
    private const string PlayerSceneObjectName = "Player";

    private const string EliteAnchorName = "EliteAnchor";
    private const string VictimAnchorName = "VictimAnchor";
    private const string CamerasName = "Cameras";
    private const string CamLow = "Cam_Low";
    private const string CamFeet = "Cam_Feet";
    private const string CamRoar = "Cam_Roar";
    private const string CamShort = "Cam_Short";

    // 연출 카메라는 Timeline이 켤 때만 보이도록 플레이어 카메라(우선순위 0)보다 낮게 둔다.
    private const int HiddenCameraPriority = -100;

    // 레터박스 캔버스가 HUD보다 위에 그려지는 정렬 순서
    private const int LetterboxSortingOrder = 500;

    // 카메라가 대상을 늦게 따라가는 정도(초). 0이면 딱딱하게 붙는다.
    private const float ComposerDamping = 0.25f;

    // 낙하 곡선을 몇 개의 키로 나눌지
    private const int FallKeyCount = 8;

    private const float LeapDuration = 6.3f;
    private const float ShortDuration = 2.4f;

    // 잡몹이 플레이어 쪽으로 도망치는 거리(m). 이 지점이 착지 지점이다.
    private const float FleeDistance = 4f;

    private const float FleeStartTime = 0.35f;
    private const float StompTime = 1.9f;

    // 도약 버전 샷 순서: 무대 로우앵글(도망·추격·도약·밟기) → 엘리트 발치에서 플레이어 쪽(디졸브) → 플레이어 쪽 정면(포효)
    // 밟는 순간은 무대 샷에서 보여 주고, 히트 스톱이 끝나자마자 발치 샷으로 자른다.
    // 발치 샷은 밟힌 잡몹이 다 사라질 때까지 이어 간다. 잡몹 디졸브 시간(NormalMonster 프리팹 EnemyDissolve._duration, 2초)에 맞춘 값이다.
    private const float FeetShotDelay = 0.05f;
    private const float FeetShotTime = StompTime + FeetShotDelay;
    private const float VictimDissolveDuration = 2f;
    private const float LeapRoarShotTime = StompTime + VictimDissolveDuration + FeetShotDelay;

    // 포효 샷으로 넘어간 뒤 엘리트가 숨을 들이켜고 소리를 지르기까지의 틈(초)
    private const float RoarDelay = 0.15f;
    private const float LeapRoarTime = LeapRoarShotTime + RoarDelay;

    private const float ShotEaseOut = 0.6f;
    private const float AnimationBlend = 0.3f;
    private const float LetterboxIn = 0.35f;
    private const float LetterboxOut = 0.5f;

    private const float ShortStompTime = 0.55f;
    private const float ShortRoarTime = 0.85f;
    private const float ShortEaseIn = 0.3f;
    private const float ShortLetterboxIn = 0.2f;

    // 슬로모션 신호: 착지 몇 초 전에 걸지, 속도, 실제 시간 길이
    private const float LeapSlowLead = 0.2f;
    private const float LeapSlowScale = 0.3f;
    private const float LeapSlowDuration = 0.35f;
    private const float ShortSlowLead = 0.1f;
    private const float ShortSlowScale = 0.35f;
    private const float ShortSlowDuration = 0.2f;

    // 잡몹이 착지 지점에 닿을 때의 속도를 평균 속도의 몇 배로 할지 (점점 빨라지는 느낌)
    private const float FleeArrivalSpeedRatio = 1.5f;

    // 마커가 쓰지 않는 슬로모션 값 자리
    private const float UnusedSlowScale = 1f;
    private const float UnusedSlowDuration = 0f;

    private static readonly Vector3 CamLowPosition = new Vector3(0.8f, 0.6f, 8.5f);

    // 발치 샷: 엘리트 오른발(리그 로컬 약 (0.2, 0, 3.66)) 1.1m 뒤, 바닥 가까이에서 오른발을 겨눈다.
    // 밟힌 잡몹은 EliteIntroRig가 오른발 아래 화면 가로 방향으로 눕혀 두므로, 발을 중심으로 잡몹이 화면을 가로로 채운다.
    // 카메라를 발보다 조금 오른쪽(X 0.6)에 두어 멀리 선 플레이어(리그 +Z)가 엘리트 몸에 가리지 않고 화면 오른쪽 위에 작게 남는다.
    // 샷이 길어 정지 화면처럼 보이지 않도록 디졸브 동안 발 쪽으로 아주 조금 다가간다. 고정 방향이라 따라가지 않는다.
    private static readonly Vector3 CamFeetPosition = new Vector3(0.6f, 0.35f, 2.55f);
    private static readonly Vector3 CamFeetEnd = new Vector3(0.55f, 0.33f, 2.7f);
    private static readonly Vector3 FeetLookPoint = new Vector3(0.2f, 0.15f, 3.66f);

    // 포효 샷: 플레이어 쪽(앞 왼쪽) 바닥 가까이에서 올려다보며 천천히 다가간다. 게임 카메라와 같은 방향이라 복귀가 짧다.
    private static readonly Vector3 CamRoarStart = new Vector3(-1.4f, 0.4f, 8.8f);
    private static readonly Vector3 CamRoarEnd = new Vector3(-1.1f, 0.4f, 7.6f);
    private static readonly Vector3 CamShortPosition = new Vector3(3f, 1.2f, 7f);

    // 카메라가 기준점의 어디(높이)를 바라볼지
    private static readonly Vector3 VictimLookOffset = new Vector3(0f, 1.2f, 0f);
    private static readonly Vector3 EliteLookOffset = new Vector3(0f, 1.8f, 0f);

    private static readonly Vector3 ShortFallStart = new Vector3(0f, 12f, -6f);

    // 추격 도약: 엘리트가 어둠 속에서 일정한 속도(m/s)로 달려와, 밟기 LeapAirTime초 전에 뛰어올라 포물선을 그리며 잡몹 위에 떨어진다.
    // 뛰어오른 지점이 화면에 보이므로 "도망치는 잡몹을 잡으려고 뛰었다"로 읽힌다.
    private const float ChaseSpeed = 10f;
    private const float LeapAirTime = 0.8f;
    private const float LeapApexHeight = 4.5f;

    // 점프 클립(@anim_sword_Jump, 1.9초) 안의 시점(초). 클립 자체에도 제자리 점프가 들어 있다.
    // 웅크리기 시작 → 발이 떨어짐 → 발이 닿음 → 깊게 웅크림
    private const float JumpCrouchTime = 0.15f;
    private const float JumpTakeoffTime = 0.5f;
    private const float JumpTouchdownTime = 1.1f;
    private const float JumpLandingTime = 1.35f;

    private const float FieldOfViewLow = 45f;
    private const float FieldOfViewRoar = 45f;
    private const float FieldOfViewShort = 45f;

    // 발치 샷은 넓게 잡아 가까운 다리는 더 크게, 먼 플레이어는 더 작게 보이게 한다.
    private const float FieldOfViewFeet = 60f;

    // 연출 카메라의 가까운 클립 거리(m). 실제 맵에서 카메라 바로 앞 덤불(지형 디테일, 충돌체 없음)이 화면을 가리지 않게 밀어 둔다.
    // 피사체가 이 거리보다 가까워지면 잘리므로 카메라마다 피사체와의 최소 거리보다 작게 둔다.
    private const float NearClipLow = 1.5f;
    private const float NearClipRoar = 1f;
    private const float NearClipShort = 1f;
    private const float NearClipFeet = 0.2f;

    private enum ChoreographyKind
    {
        Leap,
        Short
    }

    [MenuItem("Tools/Elite/Intro/1. 등장 연출 에셋 생성")]
    public static void BuildAssets()
    {
        BuildAssets(false);
    }

    private static void BuildAssets(bool overwritePrefab)
    {
        EnsureFolder(PrefabDir);
        EnsureFolder(AnimationDir);
        EnsureFolder(MaterialDir);

        // 리그가 파동·착지 먼지 프리팹을 참조하므로 먼저 만든다.
        if (overwritePrefab || !File.Exists(ShockwavePrefabPath))
        {
            BuildShockwavePrefab();
        }

        if (overwritePrefab || !File.Exists(StompVfxPath))
        {
            BuildLandingDustPrefab();
        }

        if (overwritePrefab || !File.Exists(RigPrefabPath))
        {
            BuildRigPrefab();
        }
        else
        {
            Debug.Log($"[{nameof(EliteIntroBuilder)}] 리그 프리팹이 이미 있어 건너뜁니다: {RigPrefabPath}");
        }

        BuildTimeline(ChoreographyKind.Leap);
        BuildTimeline(ChoreographyKind.Short);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[{nameof(EliteIntroBuilder)}] 등장 연출 에셋 생성 완료");
    }

    [MenuItem("Tools/Elite/Intro/등장 연출 에셋 다시 만들기 (덮어쓰기)")]
    public static void RebuildAssets()
    {
        bool isConfirmed = EditorUtility.DisplayDialog(
            "엘리트 등장 연출",
            "리그·포효 파동 프리팹, 리그 애니메이션, 엘리트 클립 복사본, Timeline 2개를 지우고 새로 만듭니다. 손으로 고친 내용은 사라집니다.",
            "다시 만들기",
            "취소");
        if (!isConfirmed)
            return;

        RebuildAssetsWithoutPrompt();
    }

    // 확인 창 없이 다시 만든다. 리그 프리팹은 같은 경로에 덮어써서 GUID를 지키므로 씬의 프리팹 참조는 그대로다.
    // Timeline은 새 에셋이 되므로, 연출을 넣어 둔 씬을 열고 「4. 열린 씬의 연출 참조 다시 연결」을 실행한다.
    public static void RebuildAssetsWithoutPrompt()
    {
        foreach (string clipPath in new[] { JumpClipPath, RunClipPath, IdleClipPath, RageClipPath })
        {
            AnimationClip source = AssetDatabase.LoadAllAssetsAtPath(clipPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (source != null)
            {
                AssetDatabase.DeleteAsset($"{AnimationDir}/Intro_{source.name}.anim");
            }
        }

        foreach (ChoreographyKind kind in Enum.GetValues(typeof(ChoreographyKind)))
        {
            AssetDatabase.DeleteAsset(GetTimelinePath(kind));
            AssetDatabase.DeleteAsset(GetRigClipPath(kind));
        }

        BuildAssets(true);
    }

    // 에셋을 다시 만든 뒤 열린 씬의 EliteIntroDirector가 새 Timeline을 가리키게 한다.
    [MenuItem("Tools/Elite/Intro/4. 열린 씬의 연출 참조 다시 연결")]
    public static void RelinkOpenScene()
    {
        EliteIntroDirector director = UnityEngine.Object.FindFirstObjectByType<EliteIntroDirector>();
        if (director == null)
        {
            Debug.LogWarning($"[{nameof(EliteIntroBuilder)}] 열린 씬에 EliteIntroDirector가 없습니다.");
            return;
        }

        LinkDirector(director);
        Scene scene = director.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[{nameof(EliteIntroBuilder)}] 연출 참조 다시 연결 완료: {scene.path}");
    }

    [MenuItem("Tools/Elite/Intro/2. 등장 연출 테스트 씬 만들기")]
    public static void BuildTestScene()
    {
        Scene? scene = CopyAndOpenScene(SourceScenePath, TestScenePath);
        if (scene == null)
            return;

        GameObject sceneElite = FindRoot(scene.Value, EliteSceneObjectName);
        if (sceneElite != null)
        {
            UnityEngine.Object.DestroyImmediate(sceneElite);
        }

        AddIntroObjects(FindRoot(scene.Value, PlayerSceneObjectName));
        EditorSceneManager.SaveScene(scene.Value);
        Debug.Log($"[{nameof(EliteIntroBuilder)}] 테스트 씬 생성 완료: {TestScenePath}");
    }

    // 실제 인게임 배경(Real_Test_Map)에서 연출을 보기 위한 씬. 원본 씬은 건드리지 않고 통째로 복사한다.
    // 원본이 32MB라 저장소에 올리지 않는 것을 권한다. 언제든 이 메뉴로 다시 만들 수 있다.
    // 복사본에서는 숫자 1·2·R 키가 겹치는 HUD 테스트 도구를 끈다. 웨이브 테스트(StageFlowTester, 5~0키)는 그대로 둔다.
    [MenuItem("Tools/Elite/Intro/3. 실제 맵 테스트 씬 만들기 (Real_Test_Map 복사)")]
    public static void BuildRealMapScene()
    {
        Scene? scene = CopyAndOpenScene(RealMapSourcePath, RealMapScenePath);
        if (scene == null)
            return;

        GameObject hudTester = FindRoot(scene.Value, RealMapHudTesterName);
        if (hudTester != null)
        {
            hudTester.SetActive(false);
        }

        AddIntroObjects(FindRoot(scene.Value, RealMapPlayerName));
        EditorSceneManager.SaveScene(scene.Value);
        Debug.Log($"[{nameof(EliteIntroBuilder)}] 실제 맵 테스트 씬 생성 완료: {RealMapScenePath}");
    }

    // 씬을 복사해 연다. 이미 있으면 열기만 하고 null을 돌려준다(손으로 고친 내용을 지키기 위해 다시 만들지 않는다).
    private static Scene? CopyAndOpenScene(string sourcePath, string targetPath)
    {
        if (File.Exists(targetPath))
        {
            Debug.Log($"[{nameof(EliteIntroBuilder)}] 씬이 이미 있어 열기만 합니다. 새로 만들려면 지우고 다시 실행하세요: {targetPath}");
            EditorSceneManager.OpenScene(targetPath);
            return null;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return null;

        if (!AssetDatabase.CopyAsset(sourcePath, targetPath))
        {
            Debug.LogError($"[{nameof(EliteIntroBuilder)}] 씬 복사 실패: {sourcePath}");
            return null;
        }

        return EditorSceneManager.OpenScene(targetPath);
    }

    // 열린 씬에 연출 디렉터·테스터와 GameTimeController(슬로모션·히트 스톱용)를 넣는다.
    private static void AddIntroObjects(GameObject player)
    {
        if (UnityEngine.Object.FindFirstObjectByType<GameTimeController>() == null)
        {
            var gameTime = new GameObject("GameTime");
            gameTime.AddComponent<GameTimeController>();
        }

        var introRoot = new GameObject("EliteIntro");
        EliteIntroDirector director = introRoot.AddComponent<EliteIntroDirector>();
        EliteIntroTester tester = introRoot.AddComponent<EliteIntroTester>();

        NormalMonster mobPrefab = AssetDatabase.LoadAssetAtPath<NormalMonster>(MobPrefabPath);
        LinkDirector(director);

        var testerObject = new SerializedObject(tester);
        testerObject.FindProperty("_director").objectReferenceValue = director;
        testerObject.FindProperty("_player").objectReferenceValue = player != null ? player.transform : null;
        testerObject.FindProperty("_elitePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EliteRig>(ElitePrefabPath);
        testerObject.FindProperty("_mobPrefab").objectReferenceValue = mobPrefab;
        testerObject.ApplyModifiedPropertiesWithoutUndo();

        if (player == null)
        {
            Debug.LogWarning($"[{nameof(EliteIntroBuilder)}] 플레이어를 찾지 못했습니다. EliteIntroTester의 _player를 직접 넣어 주세요.");
        }
    }

    private static void LinkDirector(EliteIntroDirector director)
    {
        var directorObject = new SerializedObject(director);
        directorObject.FindProperty("_rigPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EliteIntroRig>(RigPrefabPath);
        directorObject.FindProperty("_leapTimeline").objectReferenceValue = LoadTimeline(ChoreographyKind.Leap);
        directorObject.FindProperty("_shortTimeline").objectReferenceValue = LoadTimeline(ChoreographyKind.Short);
        directorObject.FindProperty("_fallbackVictimPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<NormalMonster>(MobPrefabPath);
        directorObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildRigPrefab()
    {
        var root = new GameObject("EliteIntroRig");
        root.AddComponent<PlayableDirector>();
        root.AddComponent<Animator>();
        EliteIntroRig rig = root.AddComponent<EliteIntroRig>();

        Transform eliteAnchor = CreateChild(root.transform, EliteAnchorName, Vector3.zero);
        Transform victimAnchor = CreateChild(root.transform, VictimAnchorName, Vector3.zero);
        Transform camerasRoot = CreateChild(root.transform, CamerasName, Vector3.zero);

        CinemachineCamera camLow = CreateShotCamera(camerasRoot, CamLow, CamLowPosition, FieldOfViewLow, NearClipLow, victimAnchor, VictimLookOffset);
        CinemachineCamera camFeet = CreateShotCamera(camerasRoot, CamFeet, CamFeetPosition, FieldOfViewFeet, NearClipFeet, null, FeetLookPoint);
        CinemachineCamera camRoar = CreateShotCamera(camerasRoot, CamRoar, CamRoarStart, FieldOfViewRoar, NearClipRoar, eliteAnchor, EliteLookOffset);
        CinemachineCamera camShort = CreateShotCamera(camerasRoot, CamShort, CamShortPosition, FieldOfViewShort, NearClipShort, eliteAnchor, EliteLookOffset);

        CreateLetterbox(root.transform, out RectTransform top, out RectTransform bottom);

        var rigObject = new SerializedObject(rig);
        rigObject.FindProperty("_eliteAnchor").objectReferenceValue = eliteAnchor;
        rigObject.FindProperty("_victimAnchor").objectReferenceValue = victimAnchor;
        rigObject.FindProperty("_letterboxTop").objectReferenceValue = top;
        rigObject.FindProperty("_letterboxBottom").objectReferenceValue = bottom;

        SerializedProperty cameras = rigObject.FindProperty("_cameras");
        CinemachineCamera[] shotCameras = { camLow, camFeet, camRoar, camShort };
        cameras.arraySize = shotCameras.Length;
        for (int i = 0; i < shotCameras.Length; i++)
        {
            cameras.GetArrayElementAtIndex(i).objectReferenceValue = shotCameras[i];
        }

        rigObject.FindProperty("_rumbleShake").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CameraShakePreset>(LightShakePath);
        rigObject.FindProperty("_stompShake").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CameraShakePreset>(HeavyShakePath);
        rigObject.FindProperty("_roarShake").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CameraShakePreset>(HeavyShakePath);
        rigObject.FindProperty("_roarShockwavePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EliteRoarShockwave>(ShockwavePrefabPath);
        rigObject.FindProperty("_stompSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SoundCue>(StompSoundPath);
        rigObject.FindProperty("_roarSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SoundCue>(RoarSoundPath);
        rigObject.FindProperty("_stompVfxPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(StompVfxPath);
        rigObject.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, RigPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    // 포효 파동 프리팹: 기본 사각형 메시 + 파동 머티리얼 + EliteRoarShockwave. 그림자를 드리우지 않는다.
    private static void BuildShockwavePrefab()
    {
        var shader = Shader.Find(ShockwaveShaderName);
        if (shader == null)
        {
            Debug.LogWarning($"[{nameof(EliteIntroBuilder)}] 셰이더를 찾지 못해 포효 파동을 만들지 않습니다: {ShockwaveShaderName}");
            return;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(ShockwaveMaterialPath);
        if (material == null)
        {
            AssetDatabase.CreateAsset(new Material(shader), ShockwaveMaterialPath);

            // 같은 경로의 머티리얼을 지우고 바로 다시 만들면 메모리의 옛 참조가 남아 프리팹에 빈 머티리얼이 들어간다. 다시 읽어 쓴다.
            AssetDatabase.ImportAsset(ShockwaveMaterialPath, ImportAssetOptions.ForceUpdate);
            material = AssetDatabase.LoadAssetAtPath<Material>(ShockwaveMaterialPath);
        }

        var root = new GameObject("VFX_EliteRoarShockwave");
        root.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        MeshRenderer meshRenderer = root.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        root.AddComponent<EliteRoarShockwave>();

        PrefabUtility.SaveAsPrefabAsset(root, ShockwavePrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    // 엘리트 머티리얼(M_EliteSlashDust)만 쓰는 착지 먼지 프리팹
    private static void BuildLandingDustPrefab()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(LandingDustMaterialPath);
        var root = new GameObject("VFX_EliteLandingDust");

        ParticleSystem ring = root.AddComponent<ParticleSystem>();
        ConfigureDust(ring, material, LandingRingCount, LandingRingLifetime, LandingRingSpeed, LandingRingSize);
        ParticleSystem.ShapeModule ringShape = ring.shape;
        ringShape.shapeType = ParticleSystemShapeType.Circle;
        ringShape.radius = LandingRingRadius;
        ringShape.radiusThickness = 0f;
        ringShape.rotation = FlatShapeRotation;

        var puffObject = new GameObject("Puff");
        puffObject.transform.SetParent(root.transform, false);
        ParticleSystem puff = puffObject.AddComponent<ParticleSystem>();
        ConfigureDust(puff, material, LandingPuffCount, LandingPuffLifetime, LandingPuffSpeed, LandingPuffSize);
        ParticleSystem.ShapeModule puffShape = puff.shape;
        puffShape.shapeType = ParticleSystemShapeType.Hemisphere;
        puffShape.radius = LandingRingRadius;
        puffShape.rotation = UpShapeRotation;

        PrefabUtility.SaveAsPrefabAsset(root, StompVfxPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    // 한 번 터지고 끝나는 먼지. 점점 느려지고 커지며 옅어진다.
    private static void ConfigureDust(
        ParticleSystem particles,
        Material material,
        int count,
        Vector2 lifetime,
        Vector2 speed,
        Vector2 size
    )
    {
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = LandingDustDuration;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = LandingDustColor;
        main.gravityModifier = LandingDustGravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = true;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        ParticleSystem.LimitVelocityOverLifetimeModule limit = particles.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0f;
        limit.dampen = LandingDustDampen;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, LandingDustStartScale, 1f, LandingDustEndScale));

        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, LandingDustFadeInEnd), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = gradient;

        ParticleSystemRenderer particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sharedMaterial = material;
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;
    }

    private static Transform CreateChild(Transform parent, string childName, Vector3 localPosition)
    {
        var child = new GameObject(childName);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = localPosition;
        return child.transform;
    }

    // 고정 위치에서 기준점을 바라보는 연출 카메라. 처음에는 lookOffset 지점(리그 로컬)을 향하게 둔다.
    // lookAt이 없으면 그 방향에 고정된 카메라가 된다.
    private static CinemachineCamera CreateShotCamera(
        Transform parent,
        string cameraName,
        Vector3 localPosition,
        float fieldOfView,
        float nearClip,
        Transform lookAt,
        Vector3 lookOffset
    )
    {
        Transform cameraTransform = CreateChild(parent, cameraName, localPosition);
        Vector3 toLook = lookOffset - localPosition;
        cameraTransform.localRotation = Quaternion.LookRotation(toLook);

        CinemachineCamera shotCamera = cameraTransform.gameObject.AddComponent<CinemachineCamera>();
        PrioritySettings priority = shotCamera.Priority;
        priority.Enabled = true;
        priority.Value = HiddenCameraPriority;
        shotCamera.Priority = priority;

        LensSettings lens = LensSettings.Default;
        lens.FieldOfView = fieldOfView;
        lens.NearClipPlane = nearClip;
        shotCamera.Lens = lens;

        if (lookAt != null)
        {
            shotCamera.Target.CustomLookAtTarget = true;
            shotCamera.Target.LookAtTarget = lookAt;

            CinemachineRotationComposer composer = cameraTransform.gameObject.AddComponent<CinemachineRotationComposer>();
            composer.TargetOffset = lookOffset;
            composer.Damping = new Vector2(ComposerDamping, ComposerDamping);
        }

        cameraTransform.gameObject.AddComponent<CinemachineImpulseListener>();
        return shotCamera;
    }

    private static void CreateLetterbox(Transform parent, out RectTransform top, out RectTransform bottom)
    {
        var canvasObject = new GameObject("Letterbox", typeof(RectTransform));
        canvasObject.transform.SetParent(parent, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = LetterboxSortingOrder;

        top = CreateBar(canvasObject.transform, "Top", new Vector2(0f, 1f), Vector2.one);
        bottom = CreateBar(canvasObject.transform, "Bottom", Vector2.zero, new Vector2(1f, 0f));
    }

    private static RectTransform CreateBar(Transform parent, string barName, Vector2 anchorMin, Vector2 anchorMax)
    {
        var bar = new GameObject(barName, typeof(RectTransform));
        bar.transform.SetParent(parent, false);

        var rect = (RectTransform)bar.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = bar.AddComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;
        return rect;
    }

    private static void BuildTimeline(ChoreographyKind kind)
    {
        string timelinePath = GetTimelinePath(kind);
        if (File.Exists(timelinePath))
        {
            Debug.Log($"[{nameof(EliteIntroBuilder)}] Timeline이 이미 있어 건너뜁니다: {timelinePath}");
            return;
        }

        AnimationClip rigClip = BuildRigClip(kind);
        float duration = GetDuration(kind);

        TimelineAsset timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(timeline, timelinePath);
        timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
        timeline.fixedDuration = duration;

        AnimationTrack rigTrack = timeline.CreateTrack<AnimationTrack>(null, EliteIntroRig.RigTrackName);
        TimelineClip rigTimelineClip = rigTrack.CreateClip(rigClip);
        rigTimelineClip.start = 0f;
        rigTimelineClip.duration = duration;

        AnimationTrack eliteTrack = timeline.CreateTrack<AnimationTrack>(null, EliteIntroRig.EliteTrackName);
        AddEliteClips(eliteTrack, kind, duration);
        ApplyOverlapBlends(eliteTrack);

        CinemachineTrack cameraTrack = timeline.CreateTrack<CinemachineTrack>(null, EliteIntroRig.CameraTrackName);
        AddShots(cameraTrack, kind, duration);

        timeline.CreateMarkerTrack();
        AddCues(timeline.markerTrack, kind);

        EditorUtility.SetDirty(timeline);
    }

    private static void AddEliteClips(AnimationTrack track, ChoreographyKind kind, float duration)
    {
        AnimationClip jump = LoadFbxClip(JumpClipPath);
        AnimationClip run = LoadFbxClip(RunClipPath);
        AnimationClip rage = LoadFbxClip(RageClipPath);
        AnimationClip idle = LoadFbxClip(IdleClipPath);

        switch (kind)
        {
            case ChoreographyKind.Leap:
            {
                // 점프 클립의 공중 구간(발이 떨어짐~닿음)을 LeapAirTime에 맞게 늘여서, 발이 닿는 프레임이 밟는 순간에 오게 놓는다.
                // 달리기 → 웅크려 뛰기 → 착지해 일어섬 → (발치 샷 동안) 숨 고르기 → 포효 순으로 겹쳐 섞는다.
                float jumpSpeed = (JumpTouchdownTime - JumpTakeoffTime) / LeapAirTime;
                float jumpStart = StompTime - (JumpTouchdownTime - JumpCrouchTime) / jumpSpeed;
                float jumpDuration = jump != null ? (jump.length - JumpCrouchTime) / jumpSpeed : 0f;
                float idleStart = jumpStart + jumpDuration - AnimationBlend;
                AddLoopedClip(track, run, 0f, jumpStart + AnimationBlend);
                AddAnimationClip(track, jump, jumpStart, jumpDuration, JumpCrouchTime, jumpSpeed);
                AddLoopedClip(track, idle, idleStart, LeapRoarShotTime + AnimationBlend - idleStart);
                AddAnimationClip(track, rage, LeapRoarShotTime, duration - LeapRoarShotTime);
                break;
            }
            default:
                // 짧은 버전은 이미 공중에 있는 데서 시작하므로 클립 앞부분을 잘라 착지 프레임을 밟는 순간에 맞춘다.
                AddAnimationClip(track, jump, 0f, ShortRoarTime, JumpLandingTime - ShortStompTime);
                AddAnimationClip(track, rage, ShortRoarTime - AnimationBlend, duration - ShortRoarTime + AnimationBlend);
                break;
        }
    }

    private static void AddAnimationClip(
        AnimationTrack track,
        AnimationClip clip,
        float start,
        float duration,
        float clipIn = 0f,
        float speed = 1f
    )
    {
        if (clip == null)
            return;

        TimelineClip timelineClip = track.CreateClip(clip);
        timelineClip.start = start;
        timelineClip.duration = duration;
        timelineClip.clipIn = clipIn;
        timelineClip.timeScale = speed;
    }

    // 클립 길이보다 길게 반복 재생한다.
    private static void AddLoopedClip(AnimationTrack track, AnimationClip clip, float start, float duration)
    {
        if (clip == null)
            return;

        TimelineClip timelineClip = track.CreateClip(clip);
        timelineClip.start = start;
        timelineClip.duration = duration;
        ((AnimationPlayableAsset)timelineClip.asset).loop = AnimationPlayableAsset.LoopMode.On;
    }

    // 스크립트로 만든 클립은 겹쳐 놓아도 섞임 길이가 잡히지 않는다(겹친 구간에서 자세가 튄다). 겹친 만큼 섞이게 직접 넣는다.
    private static void ApplyOverlapBlends(TrackAsset track)
    {
        TimelineClip[] clips = track.GetClips().OrderBy(c => c.start).ToArray();
        for (int i = 1; i < clips.Length; i++)
        {
            double overlap = clips[i - 1].end - clips[i].start;
            if (overlap <= 0d)
                continue;

            clips[i - 1].blendOutDuration = overlap;
            clips[i].blendInDuration = overlap;
        }
    }

    private static void AddShots(CinemachineTrack track, ChoreographyKind kind, float duration)
    {
        switch (kind)
        {
            case ChoreographyKind.Leap:
                AddShot(track, CamLow, 0f, FeetShotTime, 0f, 0f);
                AddShot(track, CamFeet, FeetShotTime, LeapRoarShotTime - FeetShotTime, 0f, 0f);
                AddShot(track, CamRoar, LeapRoarShotTime, duration - LeapRoarShotTime, 0f, ShotEaseOut);
                break;
            default:
                AddShot(track, CamShort, 0f, duration, ShortEaseIn, ShotEaseOut);
                break;
        }
    }

    // 샷 이름 = 리그 안 카메라 이름. 런타임에 EliteIntroRig가 이름으로 카메라를 연결한다.
    private static void AddShot(CinemachineTrack track, string cameraName, float start, float duration, float easeIn, float easeOut)
    {
        TimelineClip clip = track.CreateClip<CinemachineShot>();
        clip.displayName = cameraName;
        clip.start = start;
        clip.duration = duration;
        clip.easeInDuration = easeIn;
        clip.easeOutDuration = easeOut;

        var shot = (CinemachineShot)clip.asset;
        shot.DisplayName = cameraName;
        shot.VirtualCamera = new ExposedReference<CinemachineVirtualCameraBase>
        {
            exposedName = new PropertyName(Guid.NewGuid().ToString())
        };
        EditorUtility.SetDirty(shot);
    }

    private static void AddCues(MarkerTrack track, ChoreographyKind kind)
    {
        switch (kind)
        {
            case ChoreographyKind.Leap:
                AddCue(track, 0f, EliteIntroCueType.Rumble);
                AddCue(track, FleeStartTime, EliteIntroCueType.VictimFlee);
                AddCue(track, StompTime - LeapAirTime, EliteIntroCueType.Rumble);
                AddSlowCue(track, StompTime - LeapSlowLead, LeapSlowScale, LeapSlowDuration);
                AddCue(track, StompTime, EliteIntroCueType.Stomp);
                AddCue(track, FeetShotTime, EliteIntroCueType.HideGrass);
                AddCue(track, FeetShotTime, EliteIntroCueType.PlaceCrushedVictims);
                AddCue(track, LeapRoarShotTime, EliteIntroCueType.ShowGrass);
                AddCue(track, LeapRoarTime, EliteIntroCueType.Roar);
                break;
            default:
                AddSlowCue(track, ShortStompTime - ShortSlowLead, ShortSlowScale, ShortSlowDuration);
                AddCue(track, ShortStompTime, EliteIntroCueType.Stomp);
                AddCue(track, ShortRoarTime, EliteIntroCueType.Roar);
                break;
        }
    }

    private static void AddCue(MarkerTrack track, float time, EliteIntroCueType cueType)
    {
        EliteIntroCue cue = track.CreateMarker<EliteIntroCue>(time);
        cue.Configure(cueType, UnusedSlowScale, UnusedSlowDuration);
        EditorUtility.SetDirty(cue);
    }

    private static void AddSlowCue(MarkerTrack track, float time, float scale, float realDuration)
    {
        EliteIntroCue cue = track.CreateMarker<EliteIntroCue>(time);
        cue.Configure(EliteIntroCueType.SlowMotion, scale, realDuration);
        EditorUtility.SetDirty(cue);
    }

    // 리그의 기준점·카메라·레터박스를 움직이는 클립. Rig 트랙에서 리그 자신의 Animator로 재생된다.
    private static AnimationClip BuildRigClip(ChoreographyKind kind)
    {
        string clipPath = GetRigClipPath(kind);
        var clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(clipPath) };

        switch (kind)
        {
            case ChoreographyKind.Leap:
                SetFleeCurve(clip);
                SetChaseLeapCurves(clip);
                SetPositionCurves(clip, CamerasName + "/" + CamFeet, FeetShotTime, CamFeetPosition, LeapRoarShotTime, CamFeetEnd);
                SetPositionCurves(clip, CamerasName + "/" + CamRoar, LeapRoarShotTime, CamRoarStart, LeapDuration, CamRoarEnd);
                SetLetterboxCurve(clip, LetterboxIn, LeapDuration - LetterboxOut, LeapDuration);
                break;
            default:
                SetFallCurves(clip, ShortFallStart, Vector3.zero, 0f, ShortStompTime);
                SetLetterboxCurve(clip, ShortLetterboxIn, ShortDuration - LetterboxOut, ShortDuration);
                break;
        }

        AssetDatabase.CreateAsset(clip, clipPath);
        return clip;
    }

    // 잡몹: 잠깐 움찔한 뒤 점점 빨라지며 착지 지점까지 달린다.
    private static void SetFleeCurve(AnimationClip clip)
    {
        var z = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(FleeStartTime, 0f, 0f, 0f),
            new Keyframe(StompTime, FleeDistance, FleeDistance / (StompTime - FleeStartTime) * FleeArrivalSpeedRatio, 0f));
        SetCurve(clip, VictimAnchorName, "m_LocalPosition.z", z);
    }

    // 엘리트: begin까지 공중(화면 밖)에서 기다렸다가, 수평은 일정하게·수직은 점점 빨라지게 떨어진다.
    private static void SetFallCurves(AnimationClip clip, Vector3 from, Vector3 to, float begin, float land)
    {
        var y = new AnimationCurve();
        var z = new AnimationCurve();
        if (begin > 0f)
        {
            y.AddKey(new Keyframe(0f, from.y, 0f, 0f));
            z.AddKey(new Keyframe(0f, from.z, 0f, 0f));
        }

        for (int i = 0; i <= FallKeyCount; i++)
        {
            float u = (float)i / FallKeyCount;
            float time = Mathf.Lerp(begin, land, u);
            y.AddKey(time, Mathf.Lerp(from.y, to.y, u * u));
            z.AddKey(time, Mathf.Lerp(from.z, to.z, u));
        }

        SmoothAll(y);
        SmoothAll(z);
        SetCurve(clip, EliteAnchorName, "m_LocalPosition.y", y);
        SetCurve(clip, EliteAnchorName, "m_LocalPosition.z", z);
    }

    // 엘리트: 처음부터 일정한 속도로 달려오다가 밟기 LeapAirTime초 전에 뛰어올라 포물선을 그리고 착지 지점에 떨어진다.
    // 높이는 2차식이라 양 끝 기울기만 맞추면 키 두 개로 정확한 포물선이 된다.
    private static void SetChaseLeapCurves(AnimationClip clip)
    {
        float takeoffTime = StompTime - LeapAirTime;
        float startZ = FleeDistance - ChaseSpeed * StompTime;
        var z = new AnimationCurve(
            new Keyframe(0f, startZ, ChaseSpeed, ChaseSpeed),
            new Keyframe(StompTime, FleeDistance, ChaseSpeed, 0f));
        SetCurve(clip, EliteAnchorName, "m_LocalPosition.z", z);

        // 포물선 y = 4h·u(1-u)의 양 끝 기울기(m/s)
        float launchSlope = 4f * LeapApexHeight / LeapAirTime;
        var y = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(takeoffTime, 0f, 0f, launchSlope),
            new Keyframe(StompTime, 0f, -launchSlope, 0f));
        SetCurve(clip, EliteAnchorName, "m_LocalPosition.y", y);
    }

    private static void SetPositionCurves(AnimationClip clip, string path, float startTime, Vector3 start, float endTime, Vector3 end)
    {
        SetCurve(clip, path, "m_LocalPosition.x", AnimationCurve.EaseInOut(startTime, start.x, endTime, end.x));
        SetCurve(clip, path, "m_LocalPosition.y", AnimationCurve.EaseInOut(startTime, start.y, endTime, end.y));
        SetCurve(clip, path, "m_LocalPosition.z", AnimationCurve.EaseInOut(startTime, start.z, endTime, end.z));
    }

    // 키마다 기울기를 0으로 둔다. 부드럽게 다듬으면 유지 구간에서 1을 넘게 부풀어 띠가 의도보다 두 배 넘게 두꺼워진다.
    private static void SetLetterboxCurve(AnimationClip clip, float inEnd, float outStart, float outEnd)
    {
        var curve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(inEnd, 1f, 0f, 0f),
            new Keyframe(outStart, 1f, 0f, 0f),
            new Keyframe(outEnd, 0f, 0f, 0f));

        var binding = EditorCurveBinding.FloatCurve(string.Empty, typeof(EliteIntroRig), "_letterbox");
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    private static void SetCurve(AnimationClip clip, string path, string propertyName, AnimationCurve curve)
    {
        var binding = EditorCurveBinding.FloatCurve(path, typeof(Transform), propertyName);
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }

    private static void SmoothAll(AnimationCurve curve)
    {
        for (int i = 0; i < curve.length; i++)
        {
            curve.SmoothTangents(i, 0f);
        }
    }

    // FBX의 클립을 연출 폴더에 복사해 쓴다. 원본에는 공격 판정 애니메이션 이벤트(AnimEvent_HitOn 등)가 있어
    // Timeline으로 재생하면 연출 중에 공격 이벤트가 불린다. 복사본에서는 이벤트를 모두 지운다.
    private static AnimationClip LoadFbxClip(string fbxPath)
    {
        AnimationClip source = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
        if (source == null)
        {
            Debug.LogWarning($"[{nameof(EliteIntroBuilder)}] 애니메이션 클립을 찾지 못했습니다: {fbxPath}");
            return null;
        }

        string copyPath = $"{AnimationDir}/Intro_{source.name}.anim";
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(copyPath);
        if (existing != null)
            return existing;

        AnimationClip copy = UnityEngine.Object.Instantiate(source);
        AnimationUtility.SetAnimationEvents(copy, Array.Empty<AnimationEvent>());
        AssetDatabase.CreateAsset(copy, copyPath);
        return copy;
    }

    private static TimelineAsset LoadTimeline(ChoreographyKind kind)
    {
        return AssetDatabase.LoadAssetAtPath<TimelineAsset>(GetTimelinePath(kind));
    }

    private static float GetDuration(ChoreographyKind kind)
    {
        return kind == ChoreographyKind.Leap ? LeapDuration : ShortDuration;
    }

    private static string GetTimelinePath(ChoreographyKind kind)
    {
        return $"{AnimationDir}/TL_EliteIntro_{kind}.playable";
    }

    private static string GetRigClipPath(ChoreographyKind kind)
    {
        return $"{AnimationDir}/EliteIntroRig_{kind}.anim";
    }

    private static GameObject FindRoot(Scene scene, string objectName)
    {
        var roots = new List<GameObject>();
        scene.GetRootGameObjects(roots);
        return roots.FirstOrDefault(root => root.name == objectName);
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent))
        {
            EnsureFolder(parent);
        }

        AssetDatabase.CreateFolder(parent, Path.GetFileName(folderPath));
    }
}
