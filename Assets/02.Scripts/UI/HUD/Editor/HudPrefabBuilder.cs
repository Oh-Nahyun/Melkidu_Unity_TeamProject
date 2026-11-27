using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 승인된 HUD 시안(1080p 기준)을 프리팹·애니메이션 클립·Animator·머티리얼·테스트 씬으로 만드는 에디터 전용 도구.
// 메뉴: Tools > HUD > 프리팹 + 테스트 씬 생성
// 다시 실행하면 같은 경로의 프리팹·클립·머티리얼을 덮어쓴다(GUID 유지). Animator Controller는 새로 만든다.
// 게임 빌드에는 포함되지 않는다.
public static class HudPrefabBuilder
{
    private const string SpriteRoot = "Assets/04.Images/UI/HUD/";
    private const string PrefabRoot = "Assets/03.Prefabs/UI/HUD";
    private const string AnimationRoot = "Assets/07.Animations/UI/HUD";
    private const string MaterialRoot = "Assets/09.Materials/UI/HUD";
    private const string ScenePath = "Assets/01.Scenes/Test/SJY/Test_HUD.unity";
    private const string DefaultShaderName = "HUD/UI Default";
    private const string AdditiveShaderName = "HUD/UI Additive";
    private const string FlowShaderName = "HUD/UI Flow";
    private const string UiLayerName = "UI";
    private const string LegacyFontName = "LegacyRuntime.ttf";
    private const string EliteDefaultName = "엘리트 이름";
    private const string BossDefaultName = "보스 이름";
    private const string BossDefaultTitle = "보스 칭호";
    private const string HpHealSprite = "Player/HUD_HpHeal.png";

    // HUD 스프라이트는 화면 크기의 2배로 제작했다
    private const float SpriteScale = 2f;

    // 플레이어 HUD(체력·스테미나·쌍검 게이지)는 가독성 때문에 1.5배로 키웠다
    private const float PlayerHudScale = 1.5f;

    // 쌍검 아이콘의 칼 각도
    private const float BladeAngle = 45f;

    // 세운 칼 실루엣(Ink) 안에서 칼날 채움이 차지하는 세로 범위(아래에서부터 비율)
    private const float BladeFillBottom = 0.3449f;
    private const float BladeFillTop = 0.9721f;

    // 세운 칼 실루엣(Ink)의 회전 중심 = 가드 중심(비율). 스프라이트 임포트 피벗과 상관없이 RectTransform에 쓴다
    private static readonly Vector2 BladePivot = new Vector2(0.4857f, 0.331f);

    // 오라 스프라이트는 칼 실루엣보다 사방으로 이만큼 크다(화면 px, 1배). 빛이 사각형 안에서 잘리지 않게 한다
    private const float BladeAuraPadding = 20f;

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;
    private const float CanvasMatch = 0.5f;
    private const int CanvasSortingOrder = 10;

    private static readonly Color AuraBlue = new Color(0.55f, 0.78f, 1f, 1f);
    private static readonly Color AuraRed = new Color(1f, 0.24f, 0.32f, 1f);
    private static readonly Color EdgeBlue = new Color(0.7f, 0.88f, 1f, 1f);
    private static readonly Color NameColor = new Color(0.9f, 0.84f, 0.74f, 1f);
    private static readonly Color NameShadowColor = new Color(0.02f, 0.016f, 0.016f, 0.85f);
    private static readonly Color TitleColor = new Color(0.72f, 0.62f, 0.52f, 1f);
    private static readonly Color SceneBackground = new Color(0.08f, 0.06f, 0.06f, 1f);

    private static Material _defaultMaterial;
    private static Material _additiveMaterial;
    private static Material _hpFlowMaterial;
    private static Material _bladeFlowMaterial;

    [MenuItem("Tools/HUD/프리팹 + 테스트 씬 생성")]
    private static void BuildAll()
    {
        if (!BuildPrefabs(out GameObject testRig))
            return;

        BuildTestScene(testRig);
        AssetDatabase.SaveAssets();
        Debug.Log("[HudPrefabBuilder] HUD 프리팹과 테스트 씬을 만들었습니다.");
    }

    private static bool BuildPrefabs(out GameObject testRig)
    {
        testRig = null;
        EnsureFolder(PrefabRoot);
        EnsureFolder(AnimationRoot);
        EnsureFolder(MaterialRoot);

        if (!BuildMaterials())
            return false;

        AnimatorController barController = BuildBarController();
        AnimatorController gaugeController = BuildGaugeController();
        AnimatorController borderController = BuildBorderController();
        AnimatorController eliteController = BuildTopBarController(EliteSpec);
        AnimatorController bossController = BuildTopBarController(BossSpec);
        AnimatorController pointController = BuildPointController();
        AnimatorController waveController = BuildWaveController();

        // Controller를 디스크에 먼저 저장해 두어야 프리팹이 참조를 제대로 잡는다
        AssetDatabase.SaveAssets();

        GameObject border = BuildScreenBorder(borderController);
        GameObject vitals = BuildPlayerVitals(barController);
        GameObject gauge = BuildGauge(gaugeController);
        GameObject wave = BuildWaveIndicator(waveController);
        GameObject elite = BuildTopBar(EliteSpec, eliteController, pointController, barController);
        GameObject boss = BuildTopBar(BossSpec, bossController, pointController, barController);
        GameObject canvasPrefab = BuildCanvas(border, vitals, gauge, wave, elite, boss);
        testRig = BuildTestRig(canvasPrefab);
        return true;
    }

    // ---------------- 머티리얼 ----------------

    private static bool BuildMaterials()
    {
        var defaultShader = Shader.Find(DefaultShaderName);
        var additive = Shader.Find(AdditiveShaderName);
        var flow = Shader.Find(FlowShaderName);
        if (defaultShader == null || additive == null || flow == null)
        {
            Debug.LogError("[HudPrefabBuilder] HUD 셰이더를 찾지 못했습니다. Assets/10.Shaders/HUD 를 확인하세요.");
            return false;
        }

        // 프로젝트가 Linear 색 공간이라 반투명 합성이 시안과 달라지므로, 일반 이미지도 보정 셰이더를 쓴다
        var defaultMaterial = new Material(defaultShader);
        _defaultMaterial = CreateOrReplace(defaultMaterial, $"{MaterialRoot}/HUD_Default.mat");

        var additiveMaterial = new Material(additive);
        _additiveMaterial = CreateOrReplace(additiveMaterial, $"{MaterialRoot}/HUD_Additive.mat");

        var hpMaterial = new Material(flow);
        hpMaterial.SetTexture("_FlowTex1", LoadTexture("Player/HUD_HpFlow_1.png"));
        hpMaterial.SetTexture("_FlowTex2", LoadTexture("Player/HUD_HpFlow_2.png"));
        hpMaterial.SetTexture("_FlowTex3", LoadTexture("Player/HUD_HpFlow_3.png"));
        _hpFlowMaterial = CreateOrReplace(hpMaterial, $"{MaterialRoot}/HUD_HpFlow.mat");

        Texture2D bladeFlow = LoadTexture("Player/Gauge/HUD_Blade_Flow.png");
        var bladeMaterial = new Material(flow);
        bladeMaterial.SetTexture("_FlowTex1", bladeFlow);
        bladeMaterial.SetTexture("_FlowTex2", bladeFlow);
        bladeMaterial.SetTexture("_FlowTex3", bladeFlow);
        bladeMaterial.SetVector("_FlowSpeed", new Vector4(0.22f, -0.15f, 0f, 0f));
        bladeMaterial.SetVector("_FlowAmp", new Vector4(0.24f, 0.14f, 0f, 0f));
        bladeMaterial.SetFloat("_FlowBase", 0.9f);
        bladeMaterial.SetFloat("_FlowMin", 0.5f);
        bladeMaterial.SetFloat("_FlowMax", 1.5f);
        bladeMaterial.SetFloat("_FlowVertical", 1f);
        bladeMaterial.SetFloat("_GlintStrength", 0f);
        _bladeFlowMaterial = CreateOrReplace(bladeMaterial, $"{MaterialRoot}/HUD_BladeFlow.mat");
        return true;
    }

    // ---------------- Animator ----------------

    // 바 흔들림 (ShakeRoot 자기 자신을 움직인다)
    private static AnimatorController BuildBarController()
    {
        var idle = new AnimationClip();
        Curve(idle, "", typeof(RectTransform), "m_AnchoredPosition.x", 0f, 0f);
        idle = SaveClip(idle, "HUD_Bar_Idle", false);

        var shake = new AnimationClip();
        Curve(shake, "", typeof(RectTransform), "m_AnchoredPosition.x",
            0f, 0f, 0.03f, 2.2f, 0.06f, -2.2f, 0.09f, 1.6f, 0.12f, -1.2f, 0.18f, 0.6f, 0.25f, 0f);
        shake = SaveClip(shake, "HUD_Bar_Shake", false);

        // 회복(레이어 1): 회복 미리보기가 떠서 머물다 사라지고, 차오르는 동안 끝빛이 커진다.
        // UI_ResourceBar의 _healDelay(0.18초)·_healDuration(0.55초)과 시간을 맞춘다. 미리보기가 없는 바(스테미나·엘리트)는 끝빛만 쓴다
        var healOff = new AnimationClip();
        Alpha(healOff, "Heal", 0f, 0f);
        Curve(healOff, "EdgeGlow", typeof(RectTransform), "m_LocalScale.x", 0f, 1f);
        Curve(healOff, "EdgeGlow", typeof(RectTransform), "m_LocalScale.y", 0f, 1f);
        healOff = SaveClip(healOff, "HUD_Bar_HealOff", false);

        var heal = new AnimationClip();
        Alpha(heal, "Heal", 0f, 0f, 0.08f, 0.6f, 0.7f, 0.6f, 1.05f, 0f);
        Curve(heal, "EdgeGlow", typeof(RectTransform), "m_LocalScale.x", 0f, 1f, 0.18f, 1f, 0.26f, 1.7f, 0.66f, 1.7f, 0.76f, 2.1f, 1f, 1f);
        Curve(heal, "EdgeGlow", typeof(RectTransform), "m_LocalScale.y", 0f, 1f, 0.18f, 1f, 0.26f, 1.7f, 0.66f, 1.7f, 0.76f, 2.1f, 1f, 1f);
        heal = SaveClip(heal, "HUD_Bar_Heal", false);

        AnimatorController controller = CreateController("HUD_Bar");
        controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Heal", AnimatorControllerParameterType.Trigger);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idleState = AddState(machine, "Idle", idle);
        AnimatorState shakeState = AddState(machine, "Shake", shake);
        machine.defaultState = idleState;
        Transition(idleState, shakeState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Hit");
        Transition(shakeState, shakeState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Hit");
        ExitTransition(shakeState, idleState, 0f);

        AnimatorStateMachine healMachine = AddLayer(controller, "Heal");
        AnimatorState healOffState = AddState(healMachine, "Off", healOff);
        AnimatorState healState = AddState(healMachine, "Heal", heal);
        healMachine.defaultState = healOffState;
        Transition(healOffState, healState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Heal");
        Transition(healState, healState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Heal");
        ExitTransition(healState, healOffState, 0f);
        return controller;
    }

    private const string GaugeBlades = "Glyph/Blades";
    private const string GaugeBlade1 = "Glyph/Blades/Blade1";
    private const string GaugeBlade2 = "Glyph/Blades/Blade2";
    private const string GaugeKey = "Glyph/Key";

    // 쌍검 게이지: 충전 → 가득(Tab 빛남) → 전환 번쩍임 → 쌍검 → 쌍검 끝무렵 깜빡임
    private static AnimatorController BuildGaugeController()
    {
        var charge = new AnimationClip();
        GaugeBase(charge, 1f, 0f, 1f, 0f);
        Alpha(charge, $"{GaugeBlade1}/Aura", 0f, 0f);
        Alpha(charge, $"{GaugeBlade2}/Aura", 0f, 0f);
        Alpha(charge, $"{GaugeBlade1}/Edge", 0f, 0f);
        Alpha(charge, $"{GaugeBlade2}/Edge", 0f, 0f);
        KeyPose(charge, 0.75f, 0f);
        Alpha(charge, $"{GaugeKey}/Glow", 0f, 0f);
        Alpha(charge, $"{GaugeKey}/Halo", 0f, 0f);
        charge = SaveClip(charge, "HUD_Gauge_Charge", false);

        const float fullPeriod = 1.8f;
        float fullHalf = fullPeriod * 0.5f;
        var full = new AnimationClip();
        GaugeBase(full, 1f, 0.5f, 1f, 0f);
        ImageColor(full, $"{GaugeBlade1}/Aura", AuraBlue);
        ImageColor(full, $"{GaugeBlade2}/Aura", AuraBlue);
        ImageColor(full, $"{GaugeBlade1}/Edge", EdgeBlue);
        ImageColor(full, $"{GaugeBlade2}/Edge", EdgeBlue);
        Alpha(full, $"{GaugeBlade1}/Aura", 0f, 0.45f, fullHalf, 0.65f, fullPeriod, 0.45f);
        Alpha(full, $"{GaugeBlade2}/Aura", 0f, 0.3f, fullHalf, 0.45f, fullPeriod, 0.3f);
        Alpha(full, $"{GaugeBlade1}/Edge", 0f, 0.3f, fullHalf, 0.5f, fullPeriod, 0.3f);
        // 두 번째 칼은 반투명 실루엣 안쪽만 은은하게 밝혀 '곧 뽑을 수 있는 칼'로 보이게 한다
        Alpha(full, $"{GaugeBlade2}/Edge", 0f, 0.5f, fullHalf, 0.75f, fullPeriod, 0.5f);
        KeyPose(full, 0f, 1f);
        Alpha(full, $"{GaugeKey}/Glow", 0f, 0.45f, fullHalf, 0.65f, fullPeriod, 0.45f);
        Alpha(full, $"{GaugeKey}/Halo", 0f, 0.12f, fullHalf, 0.22f, fullPeriod, 0.12f);
        full = SaveClip(full, "HUD_Gauge_Full", true);

        const float switchTime = 0.45f;
        var switching = new AnimationClip();
        GaugeBase(switching, 1f, 1f, 0f, 1f);
        ImageColor(switching, $"{GaugeBlade1}/Aura", AuraRed);
        ImageColor(switching, $"{GaugeBlade2}/Aura", AuraRed);
        ImageColor(switching, $"{GaugeBlade1}/Edge", Color.white);
        ImageColor(switching, $"{GaugeBlade2}/Edge", Color.white);
        Alpha(switching, $"{GaugeBlade1}/Aura", 0f, 0.8f, switchTime, 0.45f);
        Alpha(switching, $"{GaugeBlade2}/Aura", 0f, 0.8f, switchTime, 0.45f);
        Alpha(switching, $"{GaugeBlade1}/Edge", 0f, 0.8f, switchTime, 0f);
        Alpha(switching, $"{GaugeBlade2}/Edge", 0f, 0.8f, switchTime, 0f);
        KeyPose(switching, 0.55f, 0f);
        Alpha(switching, $"{GaugeKey}/Glow", 0f, 0f);
        Alpha(switching, $"{GaugeKey}/Halo", 0f, 0f);
        switching = SaveClip(switching, "HUD_Gauge_Switch", false);

        AnimationClip dual = BuildDualClip("HUD_Gauge_Dual", false);
        AnimationClip dualLow = BuildDualClip("HUD_Gauge_DualLow", true);

        AnimatorController controller = CreateController("HUD_Gauge");
        controller.AddParameter("IsFull", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDual", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsLow", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState chargeState = AddState(machine, "Charge", charge);
        AnimatorState fullState = AddState(machine, "Full", full);
        AnimatorState switchState = AddState(machine, "Switch", switching);
        AnimatorState dualState = AddState(machine, "Dual", dual);
        AnimatorState lowState = AddState(machine, "DualLow", dualLow);
        machine.defaultState = chargeState;

        Transition(chargeState, fullState, 0.2f).AddCondition(AnimatorConditionMode.If, 0f, "IsFull");
        Transition(fullState, chargeState, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFull");
        Transition(fullState, switchState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "IsDual");
        Transition(chargeState, switchState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "IsDual");
        ExitTransition(switchState, dualState, 0.1f);
        Transition(dualState, lowState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "IsLow");
        Transition(lowState, dualState, 0f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsLow");
        Transition(dualState, chargeState, 0.5f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDual");
        Transition(lowState, chargeState, 0.5f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDual");
        Transition(switchState, chargeState, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDual");
        return controller;
    }

    private static AnimationClip BuildDualClip(string name, bool isLow)
    {
        const float dualPeriod = 1.6f;
        const float blinkPeriod = 0.25f;
        float half = dualPeriod * 0.5f;
        var clip = new AnimationClip();
        GaugeBase(clip, 1f, 1f, 0f, 1f);
        if (isLow)
            GroupAlpha(clip, GaugeBlades, 0f, 1f, blinkPeriod * 0.5f, 0.45f, blinkPeriod, 1f);

        ImageColor(clip, $"{GaugeBlade1}/Aura", AuraRed);
        ImageColor(clip, $"{GaugeBlade2}/Aura", AuraRed);
        Alpha(clip, $"{GaugeBlade1}/Aura", 0f, 0.4f, half, 0.6f, dualPeriod, 0.4f);
        Alpha(clip, $"{GaugeBlade2}/Aura", 0f, 0.4f, half, 0.6f, dualPeriod, 0.4f);
        Alpha(clip, $"{GaugeBlade1}/Edge", 0f, 0f);
        Alpha(clip, $"{GaugeBlade2}/Edge", 0f, 0f);
        KeyPose(clip, 0.55f, 0f);
        Alpha(clip, $"{GaugeKey}/Glow", 0f, 0f);
        Alpha(clip, $"{GaugeKey}/Halo", 0f, 0f);
        return SaveClip(clip, name, true);
    }

    // 칼 묶음·두 번째 칼·채움 이미지의 기본 상태
    private static void GaugeBase(AnimationClip clip, float blades, float blade2, float chargeFill, float dualFill)
    {
        GroupAlpha(clip, GaugeBlades, 0f, blades);
        GroupAlpha(clip, GaugeBlade2, 0f, blade2);
        Alpha(clip, $"{GaugeBlade1}/ChargeFill", 0f, chargeFill);
        Alpha(clip, $"{GaugeBlade1}/DualFill", 0f, dualFill);
        Alpha(clip, $"{GaugeBlade2}/DualFill", 0f, dualFill);
    }

    private static void KeyPose(AnimationClip clip, float dim, float lit)
    {
        Alpha(clip, $"{GaugeKey}/Dim", 0f, dim);
        Alpha(clip, $"{GaugeKey}/Lit", 0f, lit);
    }

    // 화면 테두리: 피격(레이어 0), 저체력(레이어 1), 쌍검(레이어 2)
    private static AnimatorController BuildBorderController()
    {
        var idle = new AnimationClip();
        Alpha(idle, "Hit", 0f, 0f);
        Alpha(idle, "RedHit", 0f, 0f);
        Alpha(idle, "RedRim", 0f, 0f);
        idle = SaveClip(idle, "HUD_Border_Idle", false);

        var hit = new AnimationClip();
        Alpha(hit, "Hit", 0f, 0f, 0.04f, 0.62f, 0.3f, 0f);
        Alpha(hit, "RedHit", 0f, 0f);
        Alpha(hit, "RedRim", 0f, 0f);
        hit = SaveClip(hit, "HUD_Border_Hit", false);

        var redHit = new AnimationClip();
        Alpha(redHit, "Hit", 0f, 0f);
        Alpha(redHit, "RedHit", 0f, 0f, 0.04f, 0.72f, 0.5f, 0f);
        Alpha(redHit, "RedRim", 0f, 0f, 0.04f, 0.4f, 0.5f, 0f);
        redHit = SaveClip(redHit, "HUD_Border_RedHit", false);

        var lowOff = new AnimationClip();
        Alpha(lowOff, "LowHp", 0f, 0f);
        lowOff = SaveClip(lowOff, "HUD_Border_LowOff", false);

        // 심장박동(1.25초): 큰 박동 + 작은 박동
        var lowOn = new AnimationClip();
        Alpha(lowOn, "LowHp", 0f, 0.38f, 0.1f, 0.62f, 0.22f, 0.42f, 0.35f, 0.53f, 0.5f, 0.38f, 1.25f, 0.38f);
        lowOn = SaveClip(lowOn, "HUD_Border_LowOn", true);

        var dualOff = new AnimationClip();
        Alpha(dualOff, "Dual", 0f, 0f);
        dualOff = SaveClip(dualOff, "HUD_Border_DualOff", false);

        var dualOn = new AnimationClip();
        Alpha(dualOn, "Dual", 0f, 0.55f);
        dualOn = SaveClip(dualOn, "HUD_Border_DualOn", true);

        AnimatorController controller = CreateController("HUD_ScreenBorder");
        controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("RedHit", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("LowHp", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Dual", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine hitMachine = controller.layers[0].stateMachine;
        AnimatorState idleState = AddState(hitMachine, "Idle", idle);
        AnimatorState hitState = AddState(hitMachine, "Hit", hit);
        AnimatorState redState = AddState(hitMachine, "RedHit", redHit);
        hitMachine.defaultState = idleState;
        foreach (AnimatorState source in new[] { idleState, hitState, redState })
        {
            Transition(source, hitState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            Transition(source, redState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "RedHit");
        }

        ExitTransition(hitState, idleState, 0f);
        ExitTransition(redState, idleState, 0f);

        AnimatorStateMachine lowMachine = AddLayer(controller, "LowHp");
        AnimatorState lowOffState = AddState(lowMachine, "Off", lowOff);
        AnimatorState lowOnState = AddState(lowMachine, "On", lowOn);
        lowMachine.defaultState = lowOffState;
        Transition(lowOffState, lowOnState, 0.4f).AddCondition(AnimatorConditionMode.If, 0f, "LowHp");
        Transition(lowOnState, lowOffState, 0.4f).AddCondition(AnimatorConditionMode.IfNot, 0f, "LowHp");

        AnimatorStateMachine dualMachine = AddLayer(controller, "Dual");
        AnimatorState dualOffState = AddState(dualMachine, "Off", dualOff);
        AnimatorState dualOnState = AddState(dualMachine, "On", dualOn);
        dualMachine.defaultState = dualOffState;
        Transition(dualOffState, dualOnState, 0.3f).AddCondition(AnimatorConditionMode.If, 0f, "Dual");
        Transition(dualOnState, dualOffState, 0.4f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Dual");
        return controller;
    }

    // 화면 위 체력바(엘리트·보스) 기준 치수 = 엘리트 바(1배) 시안 좌표. 보스는 Scale배로 키우고 칭호 한 줄만큼 아래로 민다
    private const float TopBarWidth = 680f;
    private const float TopBarHeight = 166f;
    private const float TopBarY = -60f;
    private const float TopBarScorchX = 40f;
    private const float TopBarScorchY = 40f;
    private const float TopBarBarX = 80f;

    // 그을린 자국(Y 40, 높이 44 → 가운데 62)의 세로 가운데에 바(높이 9)의 가운데를 맞춘다
    private const float TopBarBarY = 57.5f;

    private const float TopBarBarWidth = 520f;
    private const float TopBarBarHeight = 9f;
    private const float TopBarNameX = 74f;
    private const float TopBarNameY = 8f;
    private const float TopBarNameWidth = 420f;
    private const float TopBarNameHeight = 40f;
    private const int TopBarNameFontSize = 26;
    private const float TopBarTitleX = 78f;
    private const float TopBarTitleY = 6f;
    private const float TopBarTitleSpace = 26f;
    private const float TopBarTitleHeight = 26f;
    private const int TopBarTitleFontSize = 18;
    private const float TopBarPointsX = 78f;
    private const float TopBarPointsY = 82f;
    private const float TopBarPointGap = 28f;
    private const float TopBarPointSize = 22f;
    private const int TopBarRingPointCount = 3;
    private const float TopBarEmberY = 62f;
    private const float TopBarEmberLeftX = 40f;
    private const float TopBarEmberRightX = 640f;
    private const float TopBarRevealSoftness = 12f;
    private const float TopBarBarSoftness = 6f;

    // 누적 데미지 숫자: 체력바 오른쪽 끝 아래, 오른쪽 정렬 (그로기 포인트는 왼쪽 아래라 겹치지 않는다)
    // 위치는 씬에서 직접 맞춘 값 (엘리트 81.5, 보스는 1.5배 + 칭호 칸 = 148.25)
    private const float TopBarDamageRightX = 600f;
    private const float TopBarDamageY = 81.5f;
    private const float TopBarDamageWidth = 200f;
    private const float TopBarDamageHeight = 28f;
    private const int TopBarDamageFontSize = 20;

    // 보스 바(1.5배)에서 숫자가 너무 커지지 않도록 글자 배율은 여기까지만 키운다 (엘리트 20 → 보스 24)
    private const float TopBarDamageMaxFontScale = 1.2f;
    private const string DamageCounterName = "DamageCounter";

    // 불타서 사라지는 연출 공통: 마지막 불티가 끝난 뒤 묶음 전체를 끄기까지 걸리는 시간(초)
    private const float BurnHideDelay = 0.05f;

    // 처치: 바가 타서 사라지는 구간(초)과 불티
    private const float TopBarBurnStart = 0.1f;
    private const float TopBarBurnEnd = 1.5f;
    private const int TopBarSparkCount = 9;
    private const float TopBarSparkSize = 12f;
    private const float TopBarSparkY = 61f;
    private const float TopBarSparkRise = 34f;
    private const float TopBarSparkLeftX = 90f;
    private const float TopBarSparkRightX = 590f;
    private const float TopBarNoiseScale = 90f;
    private const string BurnNoiseSprite = "Common/HUD_BurnNoise.png";

    // 엘리트: 웨이브 점 아래, 그로기 때 포인트 전체를 감싸는 고리 빛
    // 보스: 보스 스테이지엔 웨이브 표시가 없어 화면 맨 위로 올리고, 그로기 빛은 칸마다 은은하게만
    private const float BossBarY = -14f;
    private const float BossGroggyGlowLow = 0.5f;
    private const float BossGroggyGlowHigh = 0.65f;
    private const float EliteGroggyGlowLow = 0.85f;
    private const float EliteGroggyGlowHigh = 1f;
    private static readonly TopBarSpec EliteSpec = new TopBarSpec("Elite", 1f, 3, null, EliteDefaultName, TopBarY, true, EliteGroggyGlowLow, EliteGroggyGlowHigh);
    private static readonly TopBarSpec BossSpec = new TopBarSpec("Boss", 1.5f, 5, BossDefaultTitle, BossDefaultName, BossBarY, false, BossGroggyGlowLow, BossGroggyGlowHigh);

    // 화면 위 체력바: 숨김 → 등장(가운데에서 양옆으로 타들어감) → 대기 → 처치(오른쪽부터 불타 사라짐, 불티). 그로기는 레이어 1.
    private static AnimatorController BuildTopBarController(TopBarSpec spec)
    {
        int points = spec.PointCount;
        float halfWidth = spec.HalfWidth;
        float barWidth = spec.BarWidth;

        var hidden = new AnimationClip();
        GroupAlpha(hidden, "", 0f, 0f);
        Padding(hidden, "Reveal", 0f, halfWidth, halfWidth);
        Padding(hidden, "Reveal/HpBar/BarReveal", 0f, 0f, barWidth);
        TextAlpha(hidden, "Reveal/Name", 0f, 0f);
        if (spec.HasTitle)
            TextAlpha(hidden, "Reveal/Title", 0f, 0f);
        Embers(hidden, 0f);
        Burn(hidden, 0f);
        SparkAlpha(hidden, "Sparks", TopBarSparkCount, 0f);
        for (int i = 0; i < points; i++)
            GroupAlpha(hidden, $"Reveal/Points/Point{i}", 0f, 0f);

        hidden = SaveClip(hidden, spec.ClipName("Hidden"), false);

        const float revealTime = 0.5f;
        var enter = new AnimationClip();
        GroupAlpha(enter, "", 0f, 1f);
        Curve(enter, "Reveal", typeof(RectMask2D), "m_Padding.x", 0f, halfWidth, revealTime, 0f);
        Curve(enter, "Reveal", typeof(RectMask2D), "m_Padding.z", 0f, halfWidth, revealTime, 0f);
        Curve(enter, "Reveal/HpBar/BarReveal", typeof(RectMask2D), "m_Padding.x", 0f, 0f);
        Curve(enter, "Reveal/HpBar/BarReveal", typeof(RectMask2D), "m_Padding.z", 0f, barWidth, 0.35f, barWidth, 0.9f, 0f);
        Curve(enter, "EmberL", typeof(RectTransform), "m_AnchoredPosition.x", 0f, halfWidth, revealTime, spec.X(TopBarEmberLeftX));
        Curve(enter, "EmberR", typeof(RectTransform), "m_AnchoredPosition.x", 0f, halfWidth, revealTime, spec.X(TopBarEmberRightX));
        Alpha(enter, "EmberL", 0f, 0f, 0.05f, 1f, 0.45f, 1f, 0.6f, 0f);
        Alpha(enter, "EmberR", 0f, 0f, 0.05f, 1f, 0.45f, 1f, 0.6f, 0f);
        TextAlpha(enter, "Reveal/Name", 0f, 0f, 0.25f, 0f, 0.85f, 1f);
        if (spec.HasTitle)
            TextAlpha(enter, "Reveal/Title", 0f, 0f, 0.15f, 0f, 0.7f, 1f);
        Burn(enter, 0f);
        SparkAlpha(enter, "Sparks", TopBarSparkCount, 0f);
        for (int i = 0; i < points; i++)
        {
            float start = 0.95f + 0.15f * i;
            GroupAlpha(enter, $"Reveal/Points/Point{i}", 0f, 0f, start, 0f, start + 0.12f, 1f);
        }

        enter = SaveClip(enter, spec.ClipName("Enter"), false);

        var idle = new AnimationClip();
        GroupAlpha(idle, "", 0f, 1f);
        Padding(idle, "Reveal", 0f, 0f, 0f);
        Padding(idle, "Reveal/HpBar/BarReveal", 0f, 0f, 0f);
        TextAlpha(idle, "Reveal/Name", 0f, 1f);
        if (spec.HasTitle)
            TextAlpha(idle, "Reveal/Title", 0f, 1f);
        Embers(idle, 0f);
        Burn(idle, 0f);
        SparkAlpha(idle, "Sparks", TopBarSparkCount, 0f);
        for (int i = 0; i < points; i++)
            GroupAlpha(idle, $"Reveal/Points/Point{i}", 0f, 1f);

        idle = SaveClip(idle, spec.ClipName("Idle"), false);

        // 처치: 오른쪽 끝부터 노이즈를 따라 불타 들어가고(UI_BurnAway), 불꽃 테두리를 따라 불티가 튀어 오른다
        var exit = new AnimationClip();
        Padding(exit, "Reveal", 0f, 0f, 0f);
        Padding(exit, "Reveal/HpBar/BarReveal", 0f, 0f, 0f);
        BurnProgress(exit, "", TopBarBurnStart, TopBarBurnEnd);
        Embers(exit, 0f);
        float lastSpark = BurnSparks(exit, "Sparks", TopBarSparkCount, spec.X(TopBarSparkLeftX), spec.X(TopBarSparkRightX),
            spec.Y(TopBarSparkY), spec.Size(TopBarSparkRise), spec.Width, TopBarBurnStart, TopBarBurnEnd);
        GroupAlpha(exit, "", 0f, 1f, lastSpark, 1f, lastSpark + BurnHideDelay, 0f);
        TextAlpha(exit, "Reveal/Name", 0f, 1f);
        if (spec.HasTitle)
            TextAlpha(exit, "Reveal/Title", 0f, 1f);
        for (int i = 0; i < points; i++)
            GroupAlpha(exit, $"Reveal/Points/Point{i}", 0f, 1f);

        exit = SaveClip(exit, spec.ClipName("Exit"), false);

        var groggyOff = new AnimationClip();
        if (spec.HasRing)
            Alpha(groggyOff, "Reveal/Points/GroggyRing", 0f, 0f);
        for (int i = 0; i < points; i++)
            Alpha(groggyOff, $"Reveal/Points/Point{i}/GroggyGlow", 0f, 0f);

        groggyOff = SaveClip(groggyOff, spec.ClipName("GroggyOff"), false);

        const float groggyPeriod = 0.9f;
        float groggyHalf = groggyPeriod * 0.5f;
        var groggyOn = new AnimationClip();
        if (spec.HasRing)
            Alpha(groggyOn, "Reveal/Points/GroggyRing", 0f, 0.47f, groggyHalf, 0.6f, groggyPeriod, 0.47f);
        for (int i = 0; i < points; i++)
        {
            Alpha(groggyOn, $"Reveal/Points/Point{i}/GroggyGlow", 0f, spec.GroggyGlowLow, groggyHalf, spec.GroggyGlowHigh,
                groggyPeriod, spec.GroggyGlowLow);
        }

        groggyOn = SaveClip(groggyOn, spec.ClipName("GroggyOn"), true);

        AnimatorController controller = CreateController(spec.PrefabName);
        controller.AddParameter("Show", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Hide", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Groggy", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState hiddenState = AddState(machine, "Hidden", hidden);
        AnimatorState enterState = AddState(machine, "Enter", enter);
        AnimatorState idleState = AddState(machine, "Idle", idle);
        AnimatorState exitState = AddState(machine, "Exit", exit);
        machine.defaultState = hiddenState;
        Transition(hiddenState, enterState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Show");
        Transition(exitState, enterState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Show");
        ExitTransition(enterState, idleState, 0f);
        Transition(enterState, exitState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Hide");
        Transition(idleState, exitState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Hide");
        ExitTransition(exitState, hiddenState, 0f);

        AnimatorStateMachine groggyMachine = AddLayer(controller, "Groggy");
        AnimatorState offState = AddState(groggyMachine, "Off", groggyOff);
        AnimatorState onState = AddState(groggyMachine, "On", groggyOn);
        groggyMachine.defaultState = offState;
        Transition(offState, onState, 0.25f).AddCondition(AnimatorConditionMode.If, 0f, "Groggy");
        Transition(onState, offState, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Groggy");
        return controller;
    }

    private static void Burn(AnimationClip clip, float progress)
    {
        Curve(clip, "", typeof(UI_BurnAway), "_progress", 0f, progress);
    }

    private static void SparkAlpha(AnimationClip clip, string root, int count, float alpha)
    {
        for (int i = 0; i < count; i++)
            Alpha(clip, $"{root}/Spark{i}", 0f, alpha);
    }

    // 오른쪽부터 왼쪽으로 고르게 놓인 불티 위치(불꽃이 지나가는 순서)
    private static float SparkX(int index, int count, float left, float right)
    {
        return Mathf.Lerp(right, left, (index + 0.5f) / count);
    }

    // 타는 진행도: start에서 0 → end에서 1 (사이를 일정한 속도로)
    private static void BurnProgress(AnimationClip clip, string path, float start, float end)
    {
        float quarter = (end - start) * 0.25f;
        Curve(clip, path, typeof(UI_BurnAway), "_progress", 0f, 0f, start, 0f,
            start + quarter, 0.25f, start + quarter * 2f, 0.5f, start + quarter * 3f, 0.75f, end, 1f);
    }

    // 불꽃 테두리가 각 불티 위치를 지나는 시각에 불티가 튀어 오르고 사라진다. 마지막 불티가 사라지는 시각을 돌려준다
    private static float BurnSparks(AnimationClip clip, string root, int count, float left, float right,
        float y, float rise, float areaWidth, float burnStart, float burnEnd)
    {
        const float sparkLife = 0.6f;
        const float sparkDrift = 6f;
        float last = burnEnd;
        for (int i = 0; i < count; i++)
        {
            string path = $"{root}/Spark{i}";
            float x = SparkX(i, count, left, right);
            float t = burnStart + BurnFrontProgress(x / areaWidth) * (burnEnd - burnStart);
            float drift = i % 2 == 0 ? sparkDrift : -sparkDrift;
            Alpha(clip, path, 0f, 0f, t, 0f, t + 0.04f, 1f, t + sparkLife * 0.45f, 0.75f, t + sparkLife, 0f);
            Curve(clip, path, typeof(RectTransform), "m_AnchoredPosition.y", 0f, -y, t, -y, t + sparkLife, -y + rise);
            Curve(clip, path, typeof(RectTransform), "m_AnchoredPosition.x", 0f, x, t, x, t + sparkLife, x + drift);
            last = Mathf.Max(last, t + sparkLife);
        }

        return last;
    }

    // 불티 이미지들(불타는 연출에서 제외되는 부모 아래)
    private static RectTransform AddSparks(RectTransform parent, int count, float left, float right, float y, float size)
    {
        RectTransform sparks = CreateRect("Sparks", parent);
        Stretch(sparks);
        for (int i = 0; i < count; i++)
        {
            Image spark = ImageTopLeftCentered(sparks, $"Spark{i}", "Common/HUD_EmberGlow.png", SparkX(i, count, left, right), y, _additiveMaterial, 0f);
            spark.rectTransform.sizeDelta = new Vector2(size, size);
        }

        return sparks;
    }

    private static UI_BurnAway AddBurn(RectTransform target, RectTransform exclude, float noiseScale)
    {
        UI_BurnAway burn = target.gameObject.AddComponent<UI_BurnAway>();
        Wire(burn, "_burnArea", target);
        Wire(burn, "_exclude", exclude);
        Wire(burn, "_noise", LoadTexture(BurnNoiseSprite));
        var serialized = new SerializedObject(burn);
        serialized.FindProperty("_noiseScale").floatValue = noiseScale;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return burn;
    }

    // HUD_Burn.cginc와 같은 식: field = (1 - u) * 0.8 + noise * 0.35, threshold = -0.2 + 1.25 * progress (노이즈는 평균 0.5로 본다)
    private static float BurnFrontProgress(float u)
    {
        float field = (1f - u) * 0.8f + 0.5f * 0.35f;
        return Mathf.Clamp01((field + 0.2f) / 1.25f);
    }

    private static void Embers(AnimationClip clip, float alpha)
    {
        Alpha(clip, "EmberL", 0f, alpha);
        Alpha(clip, "EmberR", 0f, alpha);
    }

    // 그로기 포인트 한 칸: 빈 칸 / 찬 칸(은은한 빛) / 새로 찰 때 번쩍임
    private static AnimatorController BuildPointController()
    {
        var off = new AnimationClip();
        Alpha(off, "Glow", 0f, 0f);
        Alpha(off, "Burst", 0f, 0f);
        off = SaveClip(off, "HUD_Point_Off", false);

        var on = new AnimationClip();
        Alpha(on, "Glow", 0f, 0.55f);
        Alpha(on, "Burst", 0f, 0f);
        on = SaveClip(on, "HUD_Point_On", false);

        var flash = new AnimationClip();
        Alpha(flash, "Glow", 0f, 1f, 0.5f, 0.55f);
        Alpha(flash, "Burst", 0f, 0.9f, 0.15f, 0.5f, 0.5f, 0f);
        Curve(flash, "Burst", typeof(RectTransform), "m_LocalScale.x", 0f, 0.6f, 0.5f, 1.1f);
        Curve(flash, "Burst", typeof(RectTransform), "m_LocalScale.y", 0f, 0.6f, 0.5f, 1.1f);
        flash = SaveClip(flash, "HUD_Point_Flash", false);

        AnimatorController controller = CreateController("HUD_GroggyPoint");
        controller.AddParameter("IsOn", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Flash", AnimatorControllerParameterType.Trigger);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState offState = AddState(machine, "Off", off);
        AnimatorState onState = AddState(machine, "On", on);
        AnimatorState flashState = AddState(machine, "Flash", flash);
        machine.defaultState = offState;
        Transition(offState, onState, 0.15f).AddCondition(AnimatorConditionMode.If, 0f, "IsOn");
        Transition(onState, offState, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsOn");
        Transition(offState, flashState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Flash");
        Transition(onState, flashState, 0f).AddCondition(AnimatorConditionMode.If, 0f, "Flash");
        ExitTransition(flashState, onState, 0f);
        return controller;
    }

    // 웨이브 표시 기준 치수
    private const float WaveMarkHalfWidth = 290f;
    private const float WaveMarkY = -146f;
    private const float WaveMarkWidth = WaveMarkHalfWidth * 2f;

    // 웨이브 숫자 중심. 그을음 띠의 세로 중앙(y 60)에 맞추되,
    // 숫자 스프라이트는 글자 아래 여백이 위보다 적어 글자가 약 2만큼 아래로 치우치므로 그만큼 올린다
    private const float WaveNumeralCenterX = 290f;
    private const float WaveNumeralCenterY = 58f;

    // 웨이브 숫자: 잠깐 머문 뒤 불타서 사라진다
    private const float WaveMarkHoldEnd = 1.55f;
    private const float WaveMarkBurnTime = 1.1f;
    private const int WaveSparkCount = 7;
    private const float WaveSparkSize = 12f;
    private const float WaveSparkY = 64f;
    private const float WaveSparkRise = 40f;
    private const float WaveSparkLeftX = 150f;
    private const float WaveSparkRightX = 430f;
    private const float WaveMarkNoiseScale = 70f;

    // 웨이브 점: 스테이지가 클리어되면 웨이브 숫자와 같은 방식으로 불타서 사라진다
    private const float WaveDotsWidth = 200f;
    private const float WaveDotsBurnStart = 0.1f;
    private const float WaveDotsBurnEnd = 1.2f;
    private const int WaveDotsSparkCount = 5;
    private const float WaveDotsSparkSize = 12f;
    private const float WaveDotsSparkY = 39f;
    private const float WaveDotsSparkRise = 34f;
    private const float WaveDotsSparkLeftX = 50f;
    private const float WaveDotsSparkRightX = 150f;
    private const float WaveDotsNoiseScale = 40f;

    // 웨이브 애니메이터 트리거 이름(UI_WaveIndicator의 해시와 같아야 한다)과, 진행 중인 점 빛의 경로
    private const string WaveAdvanceTrigger = "Advance";
    private const string WaveShowMarkTrigger = "ShowMark";
    private const string WaveBurnOutTrigger = "BurnOut";
    private const string WaveRestoreTrigger = "Restore";
    private const string WaveCurrentGlowPath = "Dots/Reveal/Points/CurrentGlow";

    // 웨이브 점: 다음 스테이지에서 다시 나타날 때 웨이브 숫자처럼 가운데에서 양옆으로 그을린 자국이 번지며 드러난다
    private const float WaveDotsHalfWidth = WaveDotsWidth * 0.5f;
    private const float WaveDotsRevealTime = 0.45f;
    private const float WaveDotsPointFadeStart = 0.25f;
    private const float WaveDotsPointFadeEnd = 0.6f;
    private const int WaveDotsRevealSoftness = 12;

    // 웨이브 점 불(UI_WaveFire): 불꽃 프레임 수, 불꽃 그림에서 점 중심이 놓이는 높이(아래에서부터 비율), 불티 수 · 크기
    private const int WaveFireFrameCount = 8;
    private const float WaveFireBaseV = 0.26f;
    private const int WaveFireSparkCount = 5;
    private const float WaveFireSparkSize = 10f;
    private const string WaveFireFrameFormat = "Wave/HUD_WaveFire_{0}.png";
    private const string WaveFireEmberSprite = "Wave/HUD_WaveDot_Ember.png";
    private const string WaveDotBallSprite = "Wave/HUD_WaveDot_Ball.png";
    private const string WaveDotNowSprite = "Wave/HUD_WaveDot_Now.png";
    private const float WaveFirstDotX = 80f;
    private const float WaveDotY = 39f;
    private const string WavePointsPath = "Dots/Reveal/Points";
    private const string WaveFirstDotName = "Dot0";
    private const string WaveFirePrefix = "Fire";

    // 웨이브: 지금 점 빛 펄스(레이어 0), 웨이브 시작 숫자(레이어 1), 클리어 때 점이 불타서 사라짐(레이어 2)
    private static AnimatorController BuildWaveController()
    {
        var idle = new AnimationClip();
        Alpha(idle, WaveCurrentGlowPath, 0f, 0.5f);
        Curve(idle, WaveCurrentGlowPath, typeof(RectTransform), "m_LocalScale.x", 0f, 1f);
        Curve(idle, WaveCurrentGlowPath, typeof(RectTransform), "m_LocalScale.y", 0f, 1f);
        idle = SaveClip(idle, "HUD_Wave_Idle", false);

        var advance = new AnimationClip();
        Alpha(advance, WaveCurrentGlowPath, 0f, 1f, 0.8f, 0.5f);
        Curve(advance, WaveCurrentGlowPath, typeof(RectTransform), "m_LocalScale.x", 0f, 1.6f, 0.8f, 1f);
        Curve(advance, WaveCurrentGlowPath, typeof(RectTransform), "m_LocalScale.y", 0f, 1.6f, 0.8f, 1f);
        advance = SaveClip(advance, "HUD_Wave_Advance", false);

        var markHidden = new AnimationClip();
        GroupAlpha(markHidden, "Mark", 0f, 0f);
        Curve(markHidden, "Mark", typeof(RectTransform), "m_AnchoredPosition.y", 0f, WaveMarkY);
        Padding(markHidden, "Mark/Reveal", 0f, WaveMarkHalfWidth, WaveMarkHalfWidth);
        Alpha(markHidden, "Mark/Reveal/Numeral", 0f, 0f);
        Curve(markHidden, "Mark", typeof(UI_BurnAway), "_progress", 0f, 0f);
        SparkAlpha(markHidden, "Mark/Sparks", WaveSparkCount, 0f);
        markHidden = SaveClip(markHidden, "HUD_Wave_MarkHidden", false);

        // 가운데에서 양옆으로 타들어가며 나타남 → 머묾 → 오른쪽 끝부터 불타서 사라짐(UI_BurnAway, 불티)
        float burnEnd = WaveMarkHoldEnd + WaveMarkBurnTime;
        var markShow = new AnimationClip();
        Curve(markShow, "Mark", typeof(RectTransform), "m_AnchoredPosition.y", 0f, WaveMarkY);
        Curve(markShow, "Mark/Reveal", typeof(RectMask2D), "m_Padding.x", 0f, WaveMarkHalfWidth, 0.45f, 0f);
        Curve(markShow, "Mark/Reveal", typeof(RectMask2D), "m_Padding.z", 0f, WaveMarkHalfWidth, 0.45f, 0f);
        Alpha(markShow, "Mark/Reveal/Numeral", 0f, 0f, 0.25f, 0f, 0.6f, 1f);
        BurnProgress(markShow, "Mark", WaveMarkHoldEnd, burnEnd);
        float lastWaveSpark = BurnSparks(markShow, "Mark/Sparks", WaveSparkCount, WaveSparkLeftX, WaveSparkRightX,
            WaveSparkY, WaveSparkRise, WaveMarkWidth, WaveMarkHoldEnd, burnEnd);
        GroupAlpha(markShow, "Mark", 0f, 1f, lastWaveSpark, 1f, lastWaveSpark + BurnHideDelay, 0f);
        markShow = SaveClip(markShow, "HUD_Wave_MarkShow", false);

        var dotsShown = new AnimationClip();
        GroupAlpha(dotsShown, "Dots", 0f, 1f);
        Padding(dotsShown, "Dots/Reveal", 0f, 0f, 0f);
        GroupAlpha(dotsShown, "Dots/Reveal/Points", 0f, 1f);
        Curve(dotsShown, "Dots", typeof(UI_BurnAway), "_progress", 0f, 0f);
        SparkAlpha(dotsShown, "Dots/Sparks", WaveDotsSparkCount, 0f);
        dotsShown = SaveClip(dotsShown, "HUD_Wave_DotsShown", false);

        // 오른쪽 끝부터 불타서 사라짐(UI_BurnAway, 불티) — 웨이브 숫자·엘리트 바와 같은 연출
        var dotsBurn = new AnimationClip();
        BurnProgress(dotsBurn, "Dots", WaveDotsBurnStart, WaveDotsBurnEnd);
        float lastDotsSpark = BurnSparks(dotsBurn, "Dots/Sparks", WaveDotsSparkCount, WaveDotsSparkLeftX, WaveDotsSparkRightX,
            WaveDotsSparkY, WaveDotsSparkRise, WaveDotsWidth, WaveDotsBurnStart, WaveDotsBurnEnd);
        GroupAlpha(dotsBurn, "Dots", 0f, 1f, lastDotsSpark, 1f, lastDotsSpark + BurnHideDelay, 0f);
        dotsBurn = SaveClip(dotsBurn, "HUD_Wave_DotsBurn", false);

        var dotsGone = new AnimationClip();
        GroupAlpha(dotsGone, "Dots", 0f, 0f);
        Curve(dotsGone, "Dots", typeof(UI_BurnAway), "_progress", 0f, 1f);
        SparkAlpha(dotsGone, "Dots/Sparks", WaveDotsSparkCount, 0f);
        dotsGone = SaveClip(dotsGone, "HUD_Wave_DotsGone", false);

        // 가운데에서 양옆으로 타들어가며 드러남(그을린 자국) → 점이 떠오름 — 웨이브 숫자가 나타나는 연출과 같다
        var dotsAppear = new AnimationClip();
        GroupAlpha(dotsAppear, "Dots", 0f, 1f);
        Curve(dotsAppear, "Dots", typeof(UI_BurnAway), "_progress", 0f, 0f);
        SparkAlpha(dotsAppear, "Dots/Sparks", WaveDotsSparkCount, 0f);
        Curve(dotsAppear, "Dots/Reveal", typeof(RectMask2D), "m_Padding.x", 0f, WaveDotsHalfWidth, WaveDotsRevealTime, 0f);
        Curve(dotsAppear, "Dots/Reveal", typeof(RectMask2D), "m_Padding.z", 0f, WaveDotsHalfWidth, WaveDotsRevealTime, 0f);
        GroupAlpha(dotsAppear, "Dots/Reveal/Points", 0f, 0f, WaveDotsPointFadeStart, 0f, WaveDotsPointFadeEnd, 1f);
        dotsAppear = SaveClip(dotsAppear, "HUD_Wave_DotsAppear", false);

        AnimatorController controller = CreateController("HUD_WaveIndicator");
        controller.AddParameter(WaveAdvanceTrigger, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(WaveShowMarkTrigger, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(WaveBurnOutTrigger, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(WaveRestoreTrigger, AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idleState = AddState(machine, "Idle", idle);
        AnimatorState advanceState = AddState(machine, "Advance", advance);
        machine.defaultState = idleState;
        Transition(idleState, advanceState, 0f).AddCondition(AnimatorConditionMode.If, 0f, WaveAdvanceTrigger);
        ExitTransition(advanceState, idleState, 0f);

        AnimatorStateMachine markMachine = AddLayer(controller, "Mark");
        AnimatorState hiddenState = AddState(markMachine, "Hidden", markHidden);
        AnimatorState showState = AddState(markMachine, "Show", markShow);
        markMachine.defaultState = hiddenState;
        Transition(hiddenState, showState, 0f).AddCondition(AnimatorConditionMode.If, 0f, WaveShowMarkTrigger);
        ExitTransition(showState, hiddenState, 0f);

        AnimatorStateMachine dotsMachine = AddLayer(controller, "Dots");
        AnimatorState dotsShownState = AddState(dotsMachine, "Shown", dotsShown);
        AnimatorState dotsBurnState = AddState(dotsMachine, "Burn", dotsBurn);
        AnimatorState dotsGoneState = AddState(dotsMachine, "Gone", dotsGone);
        AnimatorState dotsAppearState = AddState(dotsMachine, "Appear", dotsAppear);
        dotsMachine.defaultState = dotsShownState;
        Transition(dotsShownState, dotsBurnState, 0f).AddCondition(AnimatorConditionMode.If, 0f, WaveBurnOutTrigger);
        ExitTransition(dotsBurnState, dotsGoneState, 0f);
        Transition(dotsBurnState, dotsAppearState, 0f).AddCondition(AnimatorConditionMode.If, 0f, WaveRestoreTrigger);
        Transition(dotsGoneState, dotsAppearState, 0f).AddCondition(AnimatorConditionMode.If, 0f, WaveRestoreTrigger);
        ExitTransition(dotsAppearState, dotsShownState, 0f);
        Transition(dotsAppearState, dotsBurnState, 0f).AddCondition(AnimatorConditionMode.If, 0f, WaveBurnOutTrigger);
        return controller;
    }

    // ---------------- 프리팹 ----------------

    private static GameObject BuildScreenBorder(AnimatorController controller)
    {
        RectTransform root = CreateRect("HUD_ScreenBorder", null);
        Stretch(root);
        ImageStretch(root, "Dual", "Screen/HUD_Border_Dual.png", null, 0f);
        ImageStretch(root, "LowHp", "Screen/HUD_Border_LowHp.png", null, 0f);
        ImageStretch(root, "Hit", "Screen/HUD_Border_Hit.png", null, 0f);
        ImageStretch(root, "RedHit", "Screen/HUD_Border_RedHit.png", null, 0f);
        ImageStretch(root, "RedRim", "Screen/HUD_Border_RedRim.png", _additiveMaterial, 0f);

        Animator animator = AddAnimator(root, controller);
        UI_ScreenBorder border = root.gameObject.AddComponent<UI_ScreenBorder>();
        Wire(border, "_animator", animator);
        return SavePrefab(root, "HUD_ScreenBorder");
    }

    private static GameObject BuildPlayerVitals(AnimatorController barController)
    {
        RectTransform root = CreateRect("HUD_PlayerVitals", null);
        PlaceAnchored(root, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(560f, 130f));
        root.localScale = Vector3.one * PlayerHudScale;

        ImageBottomLeft(root, "Scorch", "Player/HUD_PlayerScorch.png", 18f, 30f);

        RectTransform hpRoot = CreateRect("HpBar", root);
        PlaceBottomLeft(hpRoot, 52f, 67f, 420f, 7f);
        UI_ResourceBar hpBar = BuildBarContents(hpRoot, hpRoot, "Player/HUD_HpTrack.png", "Player/HUD_HpGuard.png", "Player/HUD_HpChip.png",
            "Player/HUD_HpFill.png", "Player/HUD_HpEdgeGlow.png", _hpFlowMaterial, barController);
        AddHealPreview(hpBar, HpHealSprite);

        RectTransform staminaRoot = CreateRect("StaminaBar", root);
        PlaceBottomLeft(staminaRoot, 52f, 58f, 300f, 4f);
        BuildBarContents(staminaRoot, staminaRoot, "Player/HUD_StaminaTrack.png", null, null,
            "Player/HUD_StaminaFill.png", "Player/HUD_StaminaEdgeGlow.png", null, barController);

        return SavePrefab(root, "HUD_PlayerVitals");
    }

    // 회복될 만큼 먼저 보여 주는 호박색 구간. 채움(Fill) 바로 아래에 깔고, 보이고 사라지는 건 바 Animator의 회복 클립이 맡는다
    private static void AddHealPreview(UI_ResourceBar bar, string sprite)
    {
        EnsureSpriteImport(SpriteRoot + sprite);
        Transform fill = null;
        foreach (Transform child in bar.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "Fill")
                fill = child;
        }

        if (fill == null)
            return;

        Image heal = ImageStretch(fill.parent, "Heal", sprite, null, 0f);
        SetFilled(heal, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left);
        heal.fillAmount = 0f;
        heal.transform.SetSiblingIndex(fill.GetSiblingIndex());
        Wire(bar, "_healPreview", heal);
    }

    // 새로 넣은 PNG가 기본 텍스처로 들어오면 스프라이트로 바꾼다(기존 HUD 이미지와 같은 설정)
    private static void EnsureSpriteImport(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null || importer.textureType == TextureImporterType.Sprite)
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteGenerateFallbackPhysicsShape = false;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    private static UI_ResourceBar BuildBarContents(RectTransform barRoot, Transform contentParent, string track, string guard,
        string chip, string fill, string edge, Material fillMaterial, AnimatorController shakeController)
    {
        RectTransform shakeRoot = CreateRect("ShakeRoot", contentParent);
        Stretch(shakeRoot);
        Animator shakeAnimator = AddAnimator(shakeRoot, shakeController);

        ImageStretch(shakeRoot, "Track", track, null, 1f);
        Image guardImage = null;
        if (guard != null)
        {
            guardImage = ImageStretch(shakeRoot, "Guard", guard, null, 1f);
            SetFilled(guardImage, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left);
            guardImage.fillAmount = 0f;
        }

        Image chipImage = null;
        if (chip != null)
        {
            chipImage = ImageStretch(shakeRoot, "Chip", chip, null, 1f);
            SetFilled(chipImage, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left);
        }

        Image fillImage = ImageStretch(shakeRoot, "Fill", fill, fillMaterial, 1f);
        SetFilled(fillImage, Image.FillMethod.Horizontal, (int)Image.OriginHorizontal.Left);

        Sprite edgeSprite = LoadSprite(edge);
        RectTransform edgeRect = CreateRect("EdgeGlow", shakeRoot);
        PlaceAnchored(edgeRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), DesignSize(edgeSprite));
        AddImage(edgeRect, edgeSprite, _additiveMaterial, 1f);

        UI_ResourceBar bar = barRoot.gameObject.AddComponent<UI_ResourceBar>();
        Wire(bar, "_fill", fillImage);
        Wire(bar, "_chip", chipImage);
        Wire(bar, "_guard", guardImage);
        Wire(bar, "_edgeGlow", edgeRect);
        Wire(bar, "_shakeAnimator", shakeAnimator);
        return bar;
    }

    private static GameObject BuildGauge(AnimatorController controller)
    {
        RectTransform root = CreateRect("HUD_DualBladeGauge", null);
        PlaceAnchored(root, Vector2.right, Vector2.right, Vector2.right, new Vector2(210f, 210f));
        root.localScale = Vector3.one * PlayerHudScale;

        RectTransform glyph = CreateRect("Glyph", root);
        PlaceBottomLeft(glyph, 30f, 35f, 150f, 160f);
        ImageTopLeftCentered(glyph, "Plate", "Player/Gauge/HUD_GaugePlate.png", 81f, 90f, null, 1f);

        RectTransform blades = CreateRect("Blades", glyph);
        Stretch(blades);
        blades.gameObject.AddComponent<CanvasGroup>();

        // 두 번째 칼(뒤)은 한손검일 때 숨겨 둔다
        RectTransform blade2 = BuildBlade(blades, "Blade2", 93f, 110f, BladeAngle, true, false,
            out Image _, out Image blade2Dual);
        CanvasGroup blade2Group = blade2.gameObject.AddComponent<CanvasGroup>();
        blade2Group.alpha = 0f;

        BuildBlade(blades, "Blade1", 57f, 110f, -BladeAngle, false, true, out Image blade1Charge, out Image blade1Dual);

        RectTransform key = CreateRect("Key", glyph);
        PlaceTopLeftCentered(key, 75f, 144f, 32f, 15f);
        ImageCentered(key, "Halo", "Player/Gauge/HUD_Key_Halo.png", _additiveMaterial, 0f);
        ImageCentered(key, "Glow", "Player/Gauge/HUD_Key_Glow.png", _additiveMaterial, 0f);
        ImageCentered(key, "Dim", "Player/Gauge/HUD_Key_Dim.png", null, 0.75f);
        ImageCentered(key, "Lit", "Player/Gauge/HUD_Key_Lit.png", null, 0f);

        Animator animator = AddAnimator(root, controller);
        UI_DualBladeGauge gauge = root.gameObject.AddComponent<UI_DualBladeGauge>();
        Wire(gauge, "_chargeFill", blade1Charge);
        WireArray(gauge, "_dualFills", new Object[] { blade1Dual, blade2Dual });
        Wire(gauge, "_animator", animator);
        return SavePrefab(root, "HUD_DualBladeGauge");
    }

    // 세운 칼 하나. 피벗(가드 중심)을 기준으로 돌린다.
    private static RectTransform BuildBlade(Transform parent, string name, float hiltX, float hiltY, float angle, bool isMirrored,
        bool hasCharge, out Image chargeFill, out Image dualFill)
    {
        Sprite ink = LoadSprite("Player/Gauge/HUD_Blade_Ink.png");
        RectTransform blade = CreateRect(name, parent);
        PlaceAnchored(blade, Vector2.up, Vector2.up, BladePivot, DesignSize(ink));
        blade.anchoredPosition = new Vector2(hiltX, -hiltY);
        blade.localEulerAngles = new Vector3(0f, 0f, angle);
        blade.localScale = new Vector3(isMirrored ? -1f : 1f, 1f, 1f);

        Image inkImage = ImageStretch(blade, "Ink", "Player/Gauge/HUD_Blade_Ink.png", null, 1f);
        inkImage.preserveAspect = false;
        Image aura = ImageStretch(blade, "Aura", "Player/Gauge/HUD_Blade_Aura.png", _additiveMaterial, 0f);
        aura.rectTransform.offsetMin = new Vector2(-BladeAuraPadding, -BladeAuraPadding);
        aura.rectTransform.offsetMax = new Vector2(BladeAuraPadding, BladeAuraPadding);
        aura.transform.SetAsFirstSibling();
        SetColor(aura, AuraBlue, 0f);

        chargeFill = null;
        if (hasCharge)
            chargeFill = BladeFill(blade, "ChargeFill", "Player/Gauge/HUD_Blade_Fill_Charge.png", 1f);

        dualFill = BladeFill(blade, "DualFill", "Player/Gauge/HUD_Blade_Fill_Dual.png", 0f);
        ImageStretch(blade, "Edge", "Player/Gauge/HUD_Blade_Edge.png", _additiveMaterial, 0f);
        return blade;
    }

    private static Image BladeFill(RectTransform blade, string name, string sprite, float alpha)
    {
        RectTransform rect = CreateRect(name, blade);
        rect.anchorMin = new Vector2(0f, BladeFillBottom);
        rect.anchorMax = new Vector2(1f, BladeFillTop);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = AddImage(rect, LoadSprite(sprite), _bladeFlowMaterial, alpha);
        SetFilled(image, Image.FillMethod.Vertical, (int)Image.OriginVertical.Bottom);
        image.fillAmount = 0f;
        return image;
    }

    private static GameObject BuildTopBar(TopBarSpec spec, AnimatorController controller, AnimatorController pointController,
        AnimatorController barController)
    {
        float scale = spec.Scale;
        RectTransform root = CreateRect(spec.PrefabName, null);
        PlaceAnchored(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(spec.Width, spec.Size(TopBarHeight) + spec.TitleSpace));
        root.anchoredPosition = new Vector2(0f, spec.TopY);
        CanvasGroup rootGroup = root.gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 0f;
        rootGroup.blocksRaycasts = false;
        rootGroup.interactable = false;

        RectTransform reveal = CreateRect("Reveal", root);
        Stretch(reveal);
        RectMask2D revealMask = reveal.gameObject.AddComponent<RectMask2D>();
        revealMask.padding = new Vector4(spec.HalfWidth, 0f, spec.HalfWidth, 0f);
        int revealSoftness = Mathf.RoundToInt(spec.Size(TopBarRevealSoftness));
        revealMask.softness = new Vector2Int(revealSoftness, 0);

        Image scorch = ImageTopLeft(reveal, "Scorch", "Elite/HUD_EliteScorch.png", spec.X(TopBarScorchX), spec.Y(TopBarScorchY));
        scorch.rectTransform.sizeDelta *= scale;

        RectTransform hpRoot = CreateRect("HpBar", reveal);
        PlaceTopLeft(hpRoot, spec.X(TopBarBarX), spec.Y(TopBarBarY), spec.BarWidth, spec.Size(TopBarBarHeight));
        RectTransform barReveal = CreateRect("BarReveal", hpRoot);
        Stretch(barReveal);
        RectMask2D barMask = barReveal.gameObject.AddComponent<RectMask2D>();
        barMask.padding = new Vector4(0f, 0f, spec.BarWidth, 0f);
        int barSoftness = Mathf.RoundToInt(spec.Size(TopBarBarSoftness));
        barMask.softness = new Vector2Int(barSoftness, 0);
        UI_ResourceBar hpBar = BuildBarContents(hpRoot, barReveal, "Elite/HUD_EliteTrack.png", null, "Elite/HUD_EliteChip.png",
            "Elite/HUD_EliteFill.png", "Elite/HUD_EliteEdgeGlow.png", null, barController);
        ScaleChild(hpRoot, "EdgeGlow", scale);

        Text titleText = null;
        if (spec.HasTitle)
        {
            titleText = AddLabel(reveal, "Title", spec.X(TopBarTitleX), spec.Size(TopBarTitleY), spec.Size(TopBarNameWidth),
                TopBarTitleHeight, TopBarTitleFontSize, TitleColor, spec.DefaultTitle);
        }

        int nameFontSize = Mathf.RoundToInt(TopBarNameFontSize * scale);
        Text nameText = AddLabel(reveal, "Name", spec.X(TopBarNameX), spec.Y(TopBarNameY), spec.Size(TopBarNameWidth),
            spec.Size(TopBarNameHeight), nameFontSize, NameColor, spec.DefaultName);
        UI_DamageCounter damageCounter = AddDamageCounter(reveal, spec);

        int pointCount = spec.PointCount;
        float pointGap = spec.Size(TopBarPointGap);
        float pointSize = spec.Size(TopBarPointSize);
        float pointsWidth = pointGap * (pointCount - 1) + pointSize;
        RectTransform points = CreateRect("Points", reveal);
        PlaceTopLeft(points, spec.X(TopBarPointsX), spec.Y(TopBarPointsY), pointsWidth, pointSize);
        if (spec.HasRing)
        {
            Image ring = ImageTopLeftCentered(points, "GroggyRing", "Elite/HUD_Groggy_Ring.png", pointsWidth * 0.5f, pointSize * 0.5f, _additiveMaterial, 0f);
            Vector2 ringSize = ring.rectTransform.sizeDelta * scale;
            ringSize.x *= (float)pointCount / TopBarRingPointCount;
            ring.rectTransform.sizeDelta = ringSize;
        }
        var pointComponents = new Object[pointCount];
        for (int i = 0; i < pointCount; i++)
            pointComponents[i] = BuildGroggyPoint(points, i, pointController, pointGap, pointSize, scale);

        UI_GroggyPoints groggyPoints = points.gameObject.AddComponent<UI_GroggyPoints>();
        WireArray(groggyPoints, "_points", pointComponents);

        Image emberL = ImageTopLeftCentered(root, "EmberL", "Common/HUD_EmberGlow.png", spec.HalfWidth, spec.Y(TopBarEmberY), _additiveMaterial, 0f);
        Image emberR = ImageTopLeftCentered(root, "EmberR", "Common/HUD_EmberGlow.png", spec.HalfWidth, spec.Y(TopBarEmberY), _additiveMaterial, 0f);
        emberL.rectTransform.sizeDelta *= scale;
        emberR.rectTransform.sizeDelta *= scale;

        RectTransform sparks = AddSparks(root, TopBarSparkCount, spec.X(TopBarSparkLeftX), spec.X(TopBarSparkRightX),
            spec.Y(TopBarSparkY), spec.Size(TopBarSparkSize));
        AddBurn(root, sparks, spec.Size(TopBarNoiseScale));

        Animator animator = AddAnimator(root, controller);
        UI_EliteBar bar = root.gameObject.AddComponent<UI_EliteBar>();
        Wire(bar, "_hpBar", hpBar);
        Wire(bar, "_groggyPoints", groggyPoints);
        Wire(bar, "_damageCounter", damageCounter);
        Wire(bar, "_nameText", nameText);
        Wire(bar, "_titleText", titleText);
        Wire(bar, "_animator", animator);
        return SavePrefab(root, spec.PrefabName);
    }

    // 이미 만든 엘리트 · 보스 바 프리팹에 누적 데미지 숫자만 더한다 (다른 부분은 건드리지 않는다).
    // 이미 있으면 새로 만들지 않고 글자 꾸밈(DamageTextStyle)만 맞춘다. 씬에서 옮긴 위치 등 덮어쓴 값이 그대로 남는다
    [MenuItem("Tools/HUD/누적 데미지 표시 추가 · 갱신 (엘리트 · 보스 바)")]
    private static void AddDamageCounterToPrefabs()
    {
        int count = 0;
        foreach (TopBarSpec spec in new[] { EliteSpec, BossSpec })
        {
            string path = $"{PrefabRoot}/{spec.PrefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Debug.LogWarning($"[HudPrefabBuilder] {path} 가 없어 건너뜁니다.");
                continue;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform reveal = root.transform.Find("Reveal");
                UI_EliteBar bar = root.GetComponent<UI_EliteBar>();
                if (reveal == null || bar == null)
                {
                    Debug.LogWarning($"[HudPrefabBuilder] {path} 에서 Reveal 또는 UI_EliteBar를 찾지 못해 건너뜁니다.");
                    continue;
                }

                Transform existing = reveal.Find(DamageCounterName);
                if (existing != null)
                {
                    DamageTextStyle.Apply(existing.GetComponent<Text>());
                    Wire(bar, "_damageCounter", existing.GetComponent<UI_DamageCounter>());
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    count++;
                    continue;
                }

                Text nameText = reveal.Find("Name") != null ? reveal.Find("Name").GetComponent<Text>() : null;
                if (nameText != null)
                    _defaultMaterial = nameText.material;

                UI_DamageCounter counter = AddDamageCounter(reveal, spec);
                Wire(bar, "_damageCounter", counter);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                count++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[HudPrefabBuilder] 바 프리팹 {count}개에 누적 데미지 표시를 더하거나 갱신했습니다.");
    }

    // 체력바 오른쪽 끝 아래 누적 데미지 숫자 (처음엔 비어 있고, 맞을 때 UI_DamageCounter가 켠다)
    private static UI_DamageCounter AddDamageCounter(Transform reveal, TopBarSpec spec)
    {
        float width = spec.Size(TopBarDamageWidth);
        int fontSize = Mathf.RoundToInt(TopBarDamageFontSize * Mathf.Min(spec.Scale, TopBarDamageMaxFontScale));
        Text text = AddLabel(reveal, DamageCounterName, spec.X(TopBarDamageRightX) - width, spec.Y(TopBarDamageY), width,
            spec.Size(TopBarDamageHeight), fontSize, NameColor, string.Empty);
        text.alignment = TextAnchor.UpperRight;
        text.enabled = false;
        DamageTextStyle.Apply(text);

        UI_DamageCounter counter = text.gameObject.AddComponent<UI_DamageCounter>();
        Wire(counter, "_text", text);
        return counter;
    }

    // 이름·칭호 글자 (투명하게 시작해서 등장 클립이 보이게 한다)
    private static Text AddLabel(Transform parent, string name, float x, float y, float width, float height, int fontSize,
        Color color, string text)
    {
        RectTransform rect = CreateRect(name, parent);
        PlaceTopLeft(rect, x, y, width, height);
        Text label = rect.gameObject.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>(LegacyFontName);
        label.fontSize = fontSize;
        label.alignment = TextAnchor.UpperLeft;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.material = _defaultMaterial;
        label.text = text;
        label.color = new Color(color.r, color.g, color.b, 0f);
        Shadow shadow = rect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = NameShadowColor;
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return label;
    }

    private static void ScaleChild(Transform root, string childName, float scale)
    {
        foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
        {
            if (rect.name == childName)
                rect.sizeDelta *= scale;
        }
    }

    private static UI_GroggyPoint BuildGroggyPoint(Transform parent, int index, AnimatorController pointController,
        float pointGap, float pointSize, float scale)
    {
        RectTransform point = CreateRect($"Point{index}", parent);
        PlaceTopLeft(point, index * pointGap, 0f, pointSize, pointSize);
        point.gameObject.AddComponent<CanvasGroup>().alpha = 0f;

        // 빛은 칸 크기만큼 키우지 않는다(보스 칸이 커져도 빛은 칸 주변에만 은은하게)
        ImageCentered(point, "GroggyGlow", "Elite/HUD_Diamond_Glow.png", _additiveMaterial, 0f);

        RectTransform fx = CreateRect("Fx", point);
        Stretch(fx);
        Animator fxAnimator = AddAnimator(fx, pointController);
        ImageCentered(fx, "Glow", "Elite/HUD_Diamond_Glow.png", _additiveMaterial, 0f);
        Image burst = ImageCentered(fx, "Burst", "Elite/HUD_Diamond_Burst.png", _additiveMaterial, 0f);
        burst.rectTransform.sizeDelta *= scale;
        ImageStretch(fx, "Off", "Elite/HUD_Diamond_Off.png", null, 1f);
        Image on = ImageStretch(fx, "On", "Elite/HUD_Diamond_On.png", null, 1f);
        on.enabled = false;

        UI_GroggyPoint component = point.gameObject.AddComponent<UI_GroggyPoint>();
        Wire(component, "_filledImage", on);
        Wire(component, "_fxAnimator", fxAnimator);
        return component;
    }

    // 화면 위 체력바 한 종류의 치수. 시안 좌표(엘리트 1배)에 Scale을 곱하고, 칭호가 있으면 그 줄만큼 아래로 민다
    private sealed class TopBarSpec
    {
        public readonly string Key;
        public readonly float Scale;
        public readonly int PointCount;
        public readonly string DefaultTitle;
        public readonly string DefaultName;
        public readonly float TopY;
        public readonly bool HasRing;
        public readonly float GroggyGlowLow;
        public readonly float GroggyGlowHigh;

        public TopBarSpec(string key, float scale, int pointCount, string defaultTitle, string defaultName, float topY,
            bool hasRing, float groggyGlowLow, float groggyGlowHigh)
        {
            Key = key;
            Scale = scale;
            PointCount = pointCount;
            DefaultTitle = defaultTitle;
            DefaultName = defaultName;
            TopY = topY;
            HasRing = hasRing;
            GroggyGlowLow = groggyGlowLow;
            GroggyGlowHigh = groggyGlowHigh;
        }

        public bool HasTitle => DefaultTitle != null;
        public float TitleSpace => HasTitle ? TopBarTitleSpace : 0f;
        public float Width => TopBarWidth * Scale;
        public float HalfWidth => Width * 0.5f;
        public float BarWidth => TopBarBarWidth * Scale;
        public string PrefabName => $"HUD_{Key}Bar";

        public float X(float designX) => designX * Scale;
        public float Y(float designY) => designY * Scale + TitleSpace;
        public float Size(float designSize) => designSize * Scale;
        public string ClipName(string state) => $"HUD_{Key}_{state}";
    }

    private static GameObject BuildWaveIndicator(AnimatorController controller)
    {
        RectTransform root = CreateRect("HUD_WaveIndicator", null);
        PlaceAnchored(root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(200f, 80f));
        root.anchoredPosition = new Vector2(0f, -4f);

        RectTransform dots = CreateRect("Dots", root);
        Stretch(dots);
        RectTransform dotsReveal = CreateRect("Reveal", dots);
        Stretch(dotsReveal);
        RectMask2D dotsMask = dotsReveal.gameObject.AddComponent<RectMask2D>();
        dotsMask.softness = new Vector2Int(WaveDotsRevealSoftness, 0);
        ImageTopLeft(dotsReveal, "Scorch", "Wave/HUD_WaveScorch.png", 30f, 20f);
        RectTransform points = CreateRect("Points", dotsReveal);
        Stretch(points);
        CanvasGroup pointsGroup = points.gameObject.AddComponent<CanvasGroup>();
        pointsGroup.blocksRaycasts = false;
        Image glow = ImageTopLeftCentered(points, "CurrentGlow", "Wave/HUD_WaveDot_Glow.png", WaveFirstDotX, WaveDotY, _additiveMaterial, 0.5f);
        Image dot0 = ImageTopLeftCentered(points, WaveFirstDotName, WaveDotNowSprite, WaveFirstDotX, WaveDotY, null, 1f);
        Image dot1 = ImageTopLeftCentered(points, "Dot1", "Wave/HUD_WaveDot_Next.png", 120f, WaveDotY, null, 1f);
        UI_WaveFire fire = AddWaveFire(points, dot0.rectTransform);
        CanvasGroup dotsGroup = dots.gameObject.AddComponent<CanvasGroup>();
        dotsGroup.blocksRaycasts = false;
        RectTransform dotsSparks = AddSparks(dots, WaveDotsSparkCount, WaveDotsSparkLeftX, WaveDotsSparkRightX, WaveDotsSparkY, WaveDotsSparkSize);
        AddBurn(dots, dotsSparks, WaveDotsNoiseScale);

        RectTransform mark = CreateRect("Mark", root);
        PlaceAnchored(mark, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(580f, 120f));
        mark.anchoredPosition = new Vector2(0f, WaveMarkY);
        CanvasGroup markGroup = mark.gameObject.AddComponent<CanvasGroup>();
        markGroup.alpha = 0f;
        markGroup.blocksRaycasts = false;

        RectTransform markReveal = CreateRect("Reveal", mark);
        Stretch(markReveal);
        RectMask2D markMask = markReveal.gameObject.AddComponent<RectMask2D>();
        markMask.padding = new Vector4(WaveMarkHalfWidth, 0f, WaveMarkHalfWidth, 0f);
        markMask.softness = new Vector2Int(16, 0);
        ImageTopLeft(markReveal, "Scorch", "Wave/HUD_WaveMark_Scorch.png", 30f, 20f);
        Image numeral = ImageTopLeftCentered(markReveal, "Numeral", "Wave/HUD_WaveMark_II.png", WaveNumeralCenterX,
            WaveNumeralCenterY, null, 0f);
        RectTransform markSparks = AddSparks(mark, WaveSparkCount, WaveSparkLeftX, WaveSparkRightX, WaveSparkY, WaveSparkSize);
        AddBurn(mark, markSparks, WaveMarkNoiseScale);

        Animator animator = AddAnimator(root, controller);
        UI_WaveIndicator indicator = root.gameObject.AddComponent<UI_WaveIndicator>();
        Wire(indicator, "_dotsRoot", dots.gameObject);
        WireArray(indicator, "_dots", new Object[] { dot0, dot1 });
        Wire(indicator, "_currentGlow", glow.rectTransform);
        Wire(indicator, "_doneSprite", LoadSprite("Wave/HUD_WaveDot_Done.png"));
        Wire(indicator, "_currentSprite", LoadSprite(WaveDotNowSprite));
        Wire(indicator, "_nextSprite", LoadSprite("Wave/HUD_WaveDot_Next.png"));
        Wire(indicator, "_markNumeral", numeral);
        WireArray(indicator, "_markSprites", new Object[] { LoadSprite("Wave/HUD_WaveMark_I.png"), LoadSprite("Wave/HUD_WaveMark_II.png") });
        Wire(indicator, "_animator", animator);
        Wire(indicator, "_fire", fire);
        return SavePrefab(root, "HUD_WaveIndicator");
    }

    // 이미 만든 웨이브 표시 프리팹에 점 불(UI_WaveFire)만 더한다. 다른 부분은 건드리지 않아 씬의 연결 · 덮어쓴 값이 그대로 남는다.
    // 이미 있으면 지우고 다시 만든다(불 오브젝트는 다른 곳에서 참조하지 않는다)
    [MenuItem("Tools/HUD/웨이브 점 불 추가 · 갱신")]
    private static void AddWaveFireToPrefab()
    {
        string path = $"{PrefabRoot}/HUD_WaveIndicator.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogWarning($"[HudPrefabBuilder] {path} 가 없습니다. '프리팹 + 테스트 씬 생성'을 먼저 실행하세요.");
            return;
        }

        _defaultMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialRoot}/HUD_Default.mat");
        _additiveMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialRoot}/HUD_Additive.mat");
        if (_defaultMaterial == null || _additiveMaterial == null)
        {
            Debug.LogError($"[HudPrefabBuilder] {MaterialRoot} 의 HUD 머티리얼을 찾지 못했습니다.");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var points = root.transform.Find(WavePointsPath) as RectTransform;
            RectTransform firstDot = points != null ? points.Find(WaveFirstDotName) as RectTransform : null;
            UI_WaveIndicator indicator = root.GetComponent<UI_WaveIndicator>();
            if (points == null || firstDot == null || indicator == null)
            {
                Debug.LogWarning($"[HudPrefabBuilder] {path} 에서 {WavePointsPath}/{WaveFirstDotName} 또는 UI_WaveIndicator를 찾지 못했습니다.");
                return;
            }

            RemoveWaveFire(points);
            UI_WaveFire fire = AddWaveFire(points, firstDot);
            Wire(indicator, "_fire", fire);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[HudPrefabBuilder] 웨이브 표시 프리팹에 점 불을 더했습니다.");
    }

    // 점 불: 불씨 고리 · 불꽃은 점 뒤에, 타서 없어질 붉은 공(덮개) · 불티는 점 앞에 둔다. 처음엔 첫 점 위치에 두고, 실행 중에 지금 점으로 옮긴다.
    // 불씨 고리는 점 아래에서부터 둘레를 따라 번지도록 원형으로 채운다
    private static UI_WaveFire AddWaveFire(RectTransform points, RectTransform firstDot)
    {
        Sprite[] frames = LoadWaveFireFrames();
        float x = firstDot.anchoredPosition.x;
        float y = -firstDot.anchoredPosition.y;
        int behindIndex = firstDot.GetSiblingIndex();

        Image heat = ImageTopLeftCentered(points, WaveFirePrefix + "Heat", WaveFireEmberSprite, x, y, _additiveMaterial, 0f);
        Image flame = ImageTopLeftCentered(points, WaveFirePrefix + "Flame", string.Format(WaveFireFrameFormat, 0), x, y, _additiveMaterial, 0f);
        flame.rectTransform.pivot = new Vector2(0.5f, WaveFireBaseV);
        SetFilled(heat, Image.FillMethod.Radial360, (int)Image.Origin360.Bottom);
        heat.fillAmount = 0f;
        heat.transform.SetSiblingIndex(behindIndex);
        flame.transform.SetSiblingIndex(behindIndex + 1);

        Image cover = ImageTopLeftCentered(points, WaveFirePrefix + "Cover", WaveDotBallSprite, x, y, null, 0f);
        RectTransform sparkRoot = CreateRect(WaveFirePrefix + "Sparks", points);
        Stretch(sparkRoot);
        var sparks = new Object[WaveFireSparkCount];
        for (int i = 0; i < WaveFireSparkCount; i++)
        {
            Image spark = ImageTopLeftCentered(sparkRoot, $"Spark{i}", "Common/HUD_EmberGlow.png", x, y, _additiveMaterial, 0f);
            spark.rectTransform.sizeDelta = new Vector2(WaveFireSparkSize, WaveFireSparkSize);
            sparks[i] = spark;
        }

        UI_WaveFire fire = points.gameObject.AddComponent<UI_WaveFire>();
        Wire(fire, "_flame", flame);
        WireArray(fire, "_flameFrames", frames);
        Wire(fire, "_heat", heat);
        Wire(fire, "_cover", cover);
        WireArray(fire, "_sparks", sparks);
        Wire(fire, "_noise", LoadTexture(BurnNoiseSprite));
        return fire;
    }

    private static void RemoveWaveFire(RectTransform points)
    {
        UI_WaveFire existing = points.GetComponent<UI_WaveFire>();
        if (existing != null)
            Object.DestroyImmediate(existing);

        for (int i = points.childCount - 1; i >= 0; i--)
        {
            Transform child = points.GetChild(i);
            if (child.name.StartsWith(WaveFirePrefix, System.StringComparison.Ordinal))
                Object.DestroyImmediate(child.gameObject);
        }
    }

    // 웨이브 점 불꽃 프레임. 새로 넣은 PNG는 스프라이트로 바꿔 들여온다
    private static Sprite[] LoadWaveFireFrames()
    {
        EnsureSpriteImport(SpriteRoot + WaveFireEmberSprite);
        EnsureSpriteImport(SpriteRoot + WaveDotBallSprite);
        var frames = new Sprite[WaveFireFrameCount];
        for (int i = 0; i < WaveFireFrameCount; i++)
        {
            string path = string.Format(WaveFireFrameFormat, i);
            EnsureSpriteImport(SpriteRoot + path);
            frames[i] = LoadSprite(path);
        }

        return frames;
    }

    private static GameObject BuildCanvas(params GameObject[] children)
    {
        var root = new GameObject("HUD_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.layer = LayerMask.NameToLayer(UiLayerName);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = CanvasSortingOrder;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = CanvasMatch;

        foreach (GameObject child in children)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(child, root.transform);

            // 중첩 프리팹에 의도치 않은 덮어쓰기(예: Animator Controller가 비는 것)가 남지 않게 원본 값으로 되돌린다
            PrefabUtility.RevertPrefabInstance(instance, InteractionMode.AutomatedAction);
            RestoreControllers(instance);
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/HUD_Canvas.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    // 중첩 인스턴스의 Animator Controller가 비어 있으면 원본 프리팹의 Controller로 다시 채운다
    private static void RestoreControllers(GameObject instance)
    {
        foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
        {
            if (animator.runtimeAnimatorController != null)
                continue;

            Animator source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(animator);
            if (source != null)
                animator.runtimeAnimatorController = source.runtimeAnimatorController;
        }
    }

    // ---------------- 테스트용 ----------------

    // HUD_Canvas + 더미 테스터를 한 프리팹으로 묶는다. 아무 씬에 끌어다 놓고 Play하면 키보드로 HUD를 시험할 수 있다.
    private static GameObject BuildTestRig(GameObject canvasPrefab)
    {
        var root = new GameObject("HUD_TestRig");
        var canvasInstance = (GameObject)PrefabUtility.InstantiatePrefab(canvasPrefab, root.transform);
        RestoreControllers(canvasInstance);
        UI_HudDummyTester dummy = root.AddComponent<UI_HudDummyTester>();
        WireTester(dummy, canvasInstance);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/HUD_TestRig.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void WireTester(UI_HudDummyTester dummy, GameObject canvasInstance)
    {
        UI_ResourceBar[] vitalsBars = canvasInstance.transform.Find("HUD_PlayerVitals").GetComponentsInChildren<UI_ResourceBar>(true);
        foreach (UI_ResourceBar bar in vitalsBars)
        {
            if (bar.name == "HpBar")
                Wire(dummy, "_hpBar", bar);
            else if (bar.name == "StaminaBar")
                Wire(dummy, "_staminaBar", bar);
        }

        Wire(dummy, "_gauge", canvasInstance.GetComponentInChildren<UI_DualBladeGauge>(true));
        Wire(dummy, "_screenBorder", canvasInstance.GetComponentInChildren<UI_ScreenBorder>(true));
        Wire(dummy, "_eliteBar", canvasInstance.transform.Find(EliteSpec.PrefabName).GetComponent<UI_EliteBar>());
        Wire(dummy, "_bossBar", canvasInstance.transform.Find(BossSpec.PrefabName).GetComponent<UI_EliteBar>());
        Wire(dummy, "_waveIndicator", canvasInstance.GetComponentInChildren<UI_WaveIndicator>(true));
    }

    private static void BuildTestScene(GameObject testRig)
    {
        if (testRig == null)
            return;

        bool canOverwrite = !File.Exists(ScenePath) || EditorUtility.DisplayDialog("HUD 테스트 씬",
            $"{ScenePath} 이(가) 이미 있습니다. 새로 만들까요?", "새로 만들기", "그대로 두기");
        if (!canOverwrite)
            return;

        // 지금 열려 있는 씬은 건드리지 않도록 추가로 열어 만들고 저장한 뒤 닫는다
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Additive);
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            Camera sceneCamera = rootObject.GetComponent<Camera>();
            if (sceneCamera == null)
                continue;

            sceneCamera.clearFlags = CameraClearFlags.SolidColor;
            sceneCamera.backgroundColor = SceneBackground;
        }

        PrefabUtility.InstantiatePrefab(testRig, scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorSceneManager.CloseScene(scene, true);
    }

    // ---------------- 배치 도우미 ----------------

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = LayerMask.NameToLayer(UiLayerName);
        var rect = (RectTransform)gameObject.transform;
        if (parent != null)
            rect.SetParent(parent, false);

        return rect;
    }

    private static void PlaceAnchored(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // 부모의 왼쪽 아래를 기준으로 왼쪽 아래 모서리 위치
    private static void PlaceBottomLeft(RectTransform rect, float x, float y, float width, float height)
    {
        PlaceAnchored(rect, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(width, height));
        rect.anchoredPosition = new Vector2(x, y);
    }

    // 부모의 왼쪽 위를 기준으로 왼쪽 위 모서리 위치 (시안 좌표 그대로, y는 아래로)
    private static void PlaceTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        PlaceAnchored(rect, Vector2.up, Vector2.up, Vector2.up, new Vector2(width, height));
        rect.anchoredPosition = new Vector2(x, -y);
    }

    // 부모의 왼쪽 위를 기준으로 중심 위치
    private static void PlaceTopLeftCentered(RectTransform rect, float centerX, float centerY, float width, float height)
    {
        PlaceAnchored(rect, Vector2.up, Vector2.up, new Vector2(0.5f, 0.5f), new Vector2(width, height));
        rect.anchoredPosition = new Vector2(centerX, -centerY);
    }

    private static Image ImageBottomLeft(Transform parent, string name, string sprite, float x, float y)
    {
        Sprite loaded = LoadSprite(sprite);
        Vector2 size = DesignSize(loaded);
        RectTransform rect = CreateRect(name, parent);
        PlaceBottomLeft(rect, x, y, size.x, size.y);
        return AddImage(rect, loaded, null, 1f);
    }

    private static Image ImageTopLeft(Transform parent, string name, string sprite, float x, float y)
    {
        Sprite loaded = LoadSprite(sprite);
        Vector2 size = DesignSize(loaded);
        RectTransform rect = CreateRect(name, parent);
        PlaceTopLeft(rect, x, y, size.x, size.y);
        return AddImage(rect, loaded, null, 1f);
    }

    private static Image ImageTopLeftCentered(Transform parent, string name, string sprite, float centerX, float centerY,
        Material material, float alpha)
    {
        Sprite loaded = LoadSprite(sprite);
        Vector2 size = DesignSize(loaded);
        RectTransform rect = CreateRect(name, parent);
        PlaceTopLeftCentered(rect, centerX, centerY, size.x, size.y);
        return AddImage(rect, loaded, material, alpha);
    }

    // 부모 가운데에 스프라이트 크기 그대로
    private static Image ImageCentered(Transform parent, string name, string sprite, Material material, float alpha)
    {
        Sprite loaded = LoadSprite(sprite);
        RectTransform rect = CreateRect(name, parent);
        var center = new Vector2(0.5f, 0.5f);
        PlaceAnchored(rect, center, center, center, DesignSize(loaded));
        return AddImage(rect, loaded, material, alpha);
    }

    private static Image ImageStretch(Transform parent, string name, string sprite, Material material, float alpha)
    {
        RectTransform rect = CreateRect(name, parent);
        Stretch(rect);
        return AddImage(rect, LoadSprite(sprite), material, alpha);
    }

    private static Image AddImage(RectTransform rect, Sprite sprite, Material material, float alpha)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.material = material != null ? material : _defaultMaterial;
        image.raycastTarget = false;
        SetColor(image, Color.white, alpha);
        return image;
    }

    private static void SetColor(Graphic graphic, Color color, float alpha)
    {
        graphic.color = new Color(color.r, color.g, color.b, alpha);
    }

    private static void SetFilled(Image image, Image.FillMethod method, int origin)
    {
        image.type = Image.Type.Filled;
        image.fillMethod = method;
        image.fillOrigin = origin;
        image.fillAmount = 1f;
    }

    private static Animator AddAnimator(RectTransform rect, AnimatorController controller)
    {
        Animator animator = rect.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return animator;
    }

    private static GameObject SavePrefab(RectTransform root, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, $"{PrefabRoot}/{name}.prefab");
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    // ---------------- 애니메이션 도우미 ----------------

    // timeValues: 시간, 값, 시간, 값 ...
    private static void Curve(AnimationClip clip, string path, System.Type type, string property, params float[] timeValues)
    {
        var keys = new Keyframe[timeValues.Length / 2];
        for (int i = 0; i < keys.Length; i++)
            keys[i] = new Keyframe(timeValues[i * 2], timeValues[i * 2 + 1]);

        var curve = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
        }

        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), curve);
    }

    private static void Alpha(AnimationClip clip, string path, params float[] timeValues)
    {
        Curve(clip, path, typeof(Image), "m_Color.a", timeValues);
    }

    private static void TextAlpha(AnimationClip clip, string path, params float[] timeValues)
    {
        Curve(clip, path, typeof(Text), "m_Color.a", timeValues);
    }

    private static void GroupAlpha(AnimationClip clip, string path, params float[] timeValues)
    {
        Curve(clip, path, typeof(CanvasGroup), "m_Alpha", timeValues);
    }

    private static void ImageColor(AnimationClip clip, string path, Color color)
    {
        Curve(clip, path, typeof(Image), "m_Color.r", 0f, color.r);
        Curve(clip, path, typeof(Image), "m_Color.g", 0f, color.g);
        Curve(clip, path, typeof(Image), "m_Color.b", 0f, color.b);
    }

    // RectMask2D 왼쪽(x)·오른쪽(z) 여백을 한 시점 값으로 고정한다
    private static void Padding(AnimationClip clip, string path, float time, float left, float right)
    {
        Curve(clip, path, typeof(RectMask2D), "m_Padding.x", time, left);
        Curve(clip, path, typeof(RectMask2D), "m_Padding.z", time, right);
    }

    private static AnimationClip SaveClip(AnimationClip clip, string name, bool isLoop)
    {
        clip.name = name;
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = isLoop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        return CreateOrReplace(clip, $"{AnimationRoot}/{name}.anim");
    }

    // 이미 있으면 지우지 않고 비워서 다시 쓴다.
    // 지우고 새로 만들면 열려 있는 씬의 프리팹 인스턴스가 Controller를 잃어(None) "Animator is not playing" 경고가 난다.
    private static AnimatorController CreateController(string name)
    {
        string path = $"{AnimationRoot}/{name}.controller";
        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (existing == null)
            return AnimatorController.CreateAnimatorControllerAtPath(path);

        for (int i = existing.layers.Length - 1; i > 0; i--)
            existing.RemoveLayer(i);

        AnimatorStateMachine machine = existing.layers[0].stateMachine;
        foreach (ChildAnimatorState child in machine.states)
            machine.RemoveState(child.state);

        foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            machine.RemoveAnyStateTransition(transition);

        foreach (AnimatorControllerParameter parameter in existing.parameters)
            existing.RemoveParameter(parameter);

        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static AnimatorStateMachine AddLayer(AnimatorController controller, string name)
    {
        controller.AddLayer(name);
        AnimatorControllerLayer[] layers = controller.layers;
        int index = layers.Length - 1;
        layers[index].defaultWeight = 1f;
        controller.layers = layers;
        return controller.layers[index].stateMachine;
    }

    private static AnimatorState AddState(AnimatorStateMachine machine, string name, Motion motion)
    {
        AnimatorState state = machine.AddState(name);
        state.motion = motion;
        state.writeDefaultValues = true;
        return state;
    }

    private static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, float duration)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.exitTime = 0f;
        transition.duration = duration;
        return transition;
    }

    private static AnimatorStateTransition ExitTransition(AnimatorState from, AnimatorState to, float duration)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = true;
        transition.exitTime = 1f;
        transition.duration = duration;
        return transition;
    }

    // ---------------- 에셋 도우미 ----------------

    private static Sprite LoadSprite(string relativePath)
    {
        if (string.IsNullOrEmpty(relativePath))
            return null;

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteRoot + relativePath);
        if (sprite == null)
            Debug.LogError($"[HudPrefabBuilder] 스프라이트를 찾지 못했습니다: {SpriteRoot}{relativePath} (Texture Type이 Sprite인지 확인)");

        return sprite;
    }

    private static Texture2D LoadTexture(string relativePath)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(SpriteRoot + relativePath);
    }

    private static Vector2 DesignSize(Sprite sprite)
    {
        return sprite == null ? Vector2.zero : sprite.rect.size / SpriteScale;
    }

    private static T CreateOrReplace<T>(T asset, string path) where T : Object
    {
        // 에셋 이름을 파일 이름과 맞춘다(다르면 Unity가 경고한다)
        asset.name = Path.GetFileNameWithoutExtension(path);
        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        EditorUtility.CopySerialized(asset, existing);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static void Wire(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
        {
            Debug.LogError($"[HudPrefabBuilder] {target.GetType().Name}.{field} 필드를 찾지 못했습니다.");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void WireArray(Object target, string field, Object[] values)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
        {
            Debug.LogError($"[HudPrefabBuilder] {target.GetType().Name}.{field} 필드를 찾지 못했습니다.");
            return;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
