using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// 보스 사망 연출 (스토리보드 4컷, 약 18초). 2페이즈 체력이 다 닳으면 BossController 가 사망 동작 대신 TryRequest 로 연출 매니저(CinematicManager)에 재생을 맡긴다.
// 첫 암전 동안 보스를 처형(연무) 자리(_executionStagePosition, 풀에 가리지 않는 곳)로 옮기고, 대역은 정해 둔 쪽(_runFromPosition)에서
// 쌍검으로 바꾼 뒤 보스를 향해 달려와, 어디서 쓰러뜨렸든 같은 자리 · 같은 구도로 찍는다 (둘 다 월드 좌표, 높이는 땅에 맞춘다).
// 달리기 시작하는 자리는 그쪽으로, 1컷 동안 달려 2컷 시작 자리에 닿는 거리만큼 떨어뜨린다 (컷 길이가 바뀌지 않게).
// 자리 고정을 끄면 쓰러뜨린 자리에서, 그때 플레이어가 서 있던 쪽에서 달려온다.
// 1컷 (5초) : 보스는 쓰러지지 않고 선 채 멈춰 있다. 플레이어가 쌍검으로 바꾼 뒤 보스를 향해 달린다. 옆에서 찍고 플레이어는 화면 왼쪽에 둔다
// 2컷 (5초) : 보스 등 뒤에서 달려오는 플레이어를 보다가, 플레이어가 보스를 처형한다 (플레이어 Execution_02, 보스 Target_02 를 함께 재생)
// 3컷 (3초) : 쓰러진 보스의 얼굴을 가운데, 몸을 화면 왼쪽 위에 둔다. 보스의 영혼(얼굴 VFX)이 꺼지고 길잡이(길 안내 빛무리)가 빠져나와 날아간다
// 4컷 (5초) : 달을 화면 가운데 위에 두고, 길잡이가 플레이어 주위를 자유롭게 날다가 달 쪽으로 떠난다
// 연출 동안 진짜 플레이어는 숨기고 조작을 막은 채, 플레이어 모델을 복제한 대역이 대신 움직인다 (플레이어 코드·애니메이터 컨트롤러는 건드리지 않는다).
// 연출 전용 카메라(BossCinematicCamera)로 찍고, HUD 를 숨기고 레터박스를 띄운다. 끝나면 암전 동안 진짜 플레이어를 대역 자리로 옮겨 돌려준다.
// 보스는 처형당해 쓰러진 자세로 4컷에서 일반 몬스터처럼 타들어 가며 (디졸브) 사라지고, 불씨가 날린다.
// 씬에 이 오브젝트를 하나 두면 된다 (없으면 보스는 원래 사망 동작을 재생한다)
[DefaultExecutionOrder(ExecutionOrder)]
public class BossDeathCinematic : MonoBehaviour
{
    // 플레이어 스크립트(0)와 Cinemachine(카메라 이동)이 돈 뒤에 연출 카메라·대역 자리를 정한다
    private const int ExecutionOrder = 200;

    [Header("연출 자리 고정 : 첫 암전 동안 보스를 처형 자리로 옮기고, 대역은 정해 둔 쪽에서 달려온다 (월드 좌표, 높이는 땅에 맞춘다)")]
    [SerializeField] private bool _useFixedStage = true;

    // 보스가 서서 처형당하는 자리 (연무가 시작되는 자리). 처형 동작 동안 둘은 달려온 방향 쪽으로 몇 m 함께 나아간다
    [SerializeField] private Vector3 _executionStagePosition = new Vector3(-106.9f, 75.157f, -999.02f);

    // 대역이 달려오는 쪽 (방향만 쓴다). 이 자리 → 처형 자리 방향으로 달려오고, 달리기 시작하는 거리는 1컷 길이에 맞춰 정한다
    [SerializeField] private Vector3 _runFromPosition = new Vector3(-120.96f, 75.89f, -999.57f);

    [Header("시작 : 마지막 일격 뒤 멈춰 있는 시간, 암전 (어두워짐 → 머묾 → 밝아짐, 초)")]
    [SerializeField, Min(0f)] private float _startDelay = 0.8f;

    [SerializeField, Min(0.01f)] private float _fadeOutDuration = 0.6f;
    [SerializeField, Min(0f)] private float _blackHoldDuration = 0.4f;
    [SerializeField, Min(0.01f)] private float _fadeInDuration = 0.5f;

    [Header("플레이어 대역 클립 : 쌍검 전환(Sword2Blades_Transform_02_Root), 앞 달리기(Run_F_Anim), 처형(Execution_02), 서 있기(Idle_Anim)")]
    [SerializeField] private AnimationClip _weaponSwitchClip;

    [SerializeField] private AnimationClip _runClip;
    [SerializeField] private AnimationClip _executionClip;
    [SerializeField] private AnimationClip _standClip;

    [Header("쌍검 전환 VFX : 플레이어와 같은 응축(VFX_WeaponSwitch_Charge) · 해방(VFX_WeaponSwitch_Release) · 몸 기운(VFX_WeaponSwitch_BuffAura). " +
        "검 꼬리·검 기운은 대역(플레이어 모델 복제)의 검에 붙은 것을 쓴다")]
    [SerializeField] private GameObject _switchChargePrefab;

    [SerializeField] private GameObject _switchReleasePrefab;
    [SerializeField] private GameObject _switchBuffAuraPrefab;

    [Tooltip("쌍검 전환 클립에서 힘이 터지는 시점 (초, OnWeaponReveal 이벤트 시점). 이때 응축을 멈추고 해방을 터뜨리며 검·몸 기운을 켠다")]
    [SerializeField, Min(0f)] private float _weaponRevealTime = 0.88f;

    [Header("보스 클립 : 처형당하기(Target_02)")]
    [SerializeField] private AnimationClip _bossTargetClip;

    [Header("쌍검 전환 클립에서 왼손 검이 나타나는 시점과 오른손 검이 쌍검으로 바뀌는 시점 (초, OnWeaponDraw 이벤트 시점)")]
    [SerializeField, Min(0f)] private float _leftBladeDrawTime = 0.23f;

    [SerializeField, Min(0f)] private float _rightBladeDrawTime = 0.51f;

    [Header("달리기 속도 (m/s, 플레이어 달리기와 같게)와 클립을 섞는 시간 (초)")]
    [SerializeField, Min(0.1f)] private float _runSpeed = 5f;

    [SerializeField, Min(0f)] private float _runBlendDuration = 0.2f;
    [SerializeField, Min(0f)] private float _executionBlendDuration = 0.3f;
    [SerializeField, Min(0f)] private float _standBlendDuration = 0.4f;

    [Header("1컷 : 쌍검으로 바꾼 뒤 보스를 향해 달리는 플레이어를 옆에서 찍는다 (플레이어는 화면 왼쪽)")]
    [SerializeField, Min(0.1f)] private float _shot1Duration = 5f;

    [Tooltip("대역이 처음 서는 보스와의 최대 거리 (m). 1컷 동안 달린 뒤 2컷 시작 자리에 닿을 만큼 떨어뜨리되, 이보다 멀리 두지 않는다. " +
        "보스와 그 자리 사이에 벽이 있으면 벽 앞으로 당긴다")]
    [SerializeField, Min(1f)] private float _maxRunStartDistance = 25f;

    [Tooltip("카메라 : 달리는 방향 옆으로 떨어진 거리·높이 (m), 대역보다 보스 쪽을 바라보는 거리 (m, 클수록 대역이 화면 왼쪽으로 간다), 바라보는 높이 (m), 화각")]
    [SerializeField, Min(0.5f)] private float _shot1Distance = 4.5f;

    [SerializeField] private float _shot1Height = 1.3f;
    [SerializeField] private float _shot1LookAhead = 1.6f;
    [SerializeField] private float _shot1LookHeight = 1f;
    [SerializeField, Range(10f, 90f)] private float _shot1Fov = 45f;

    [Header("2컷 : 옆에서, 달려온 플레이어가 멈추지 않고 그대로 보스와 처형 동작(연무)을 함께 한다")]
    [SerializeField, Min(0.1f)] private float _shot2Duration = 4f;

    [Tooltip("처형을 시작할 때 대역이 서는 자리 = 보스 루트에서 두 처형 클립이 함께 쓰는 루트 방향 기준 (x = 오른쪽, y = 앞, m). " +
        "대역은 보스 등 뒤 몇 m 에서 뛰어올라 보스를 덮치고, 둘이 함께 앞으로 나가 대역이 쓰러진 보스 위에 올라탄 자세로 끝난다. " +
        "끝에 대역이 보스 위에 오도록 Play Mode 에서 맞춘다. 그리고 컷이 시작할 때 그 자리에서 더 떨어져 달려오는 거리 (m)")]
    [SerializeField] private Vector2 _executionOffset = new Vector2(-1f, -2.7f);

    [Tooltip("대역이 보스 등에 올라타는 구간 : 처형을 시작하고 대역을 보스 등 위로 붙이기 시작하는 시점과 다 붙기까지 걸리는 시간 (초). " +
        "다 붙은 뒤로는 처형이 끝날 때까지 보스 등 위에 붙어 함께 움직인다. 보스는 플레이어보다 커서 루트 모션만으로는 둘이 어긋나기 때문이다")]
    [SerializeField, Min(0f)] private float _mountStartTime = 0.3f;

    [SerializeField, Min(0.01f)] private float _mountBlendDuration = 0.4f;

    [Tooltip("대역 엉덩이를 둘 보스 등 위 자리 : 보스 엉덩이(0) ~ 머리(1) 사이 비율. 1 을 넘으면 머리보다 더 앞이다")]
    [SerializeField, Range(0f, 3f)] private float _mountSpineBlend = 1.3f;

    [Tooltip("켜면 올라탄 대역이 보스 발 쪽을 보게 돌린다 (다리가 보스 머리 쪽에 오고, 앞으로 내리꽂는 칼이 보스 등 위쪽 심장 쪽에 꽂힌다). " +
        "끄면 처형 클립 그대로의 방향이다")]
    [SerializeField] private bool _mountFacesBossFeet = true;

    [Tooltip("올라탄 대역 몸을 보스 발 쪽에서 더 돌리는 각도 (도, 음수 = 대역의 왼쪽). 내리꽂는 칼이 보스 왼쪽 가슴 (심장)에 오도록 맞춘다")]
    [SerializeField, Range(-90f, 90f)] private float _mountYawOffset = -20f;

    [Tooltip("내리꽂는 자리를 옆으로 옮기는 정도 : 보스 오른쪽 위팔 → 왼쪽 위팔 거리의 비율 (음수면 오른쪽으로). 보통은 몸 각도(_mountYawOffset)로 맞춘다")]
    [SerializeField, Range(-1f, 1f)] private float _mountHeartSide;

    [Tooltip("칼을 뽑을 때 보스 심장에서 터지는 피 (VFX_BossHitBloodDual)와, 처형을 시작하고 칼을 뽑는 시점 (초, Execution_02 에서 내리꽂은 왼손이 다시 올라오는 때), 크기 배율")]
    [SerializeField] private GameObject _heartBloodPrefab;

    [SerializeField, Min(0f)] private float _heartBloodTime = 1.65f;
    [SerializeField, Min(0.05f)] private float _heartBloodScale = 0.45f;

    [SerializeField, Min(0f)] private float _shot2RunDistance = 5f;

    [Tooltip("처형 두 클립(Execution_02 · Target_02)이 함께 쓰는 루트 방향 = 달려오는 방향에서 돈 각도 (도). " +
        "두 클립은 같은 루트 방향에서 대역이 보스 등 뒤에 붙어 함께 앞으로 나가도록 만들어졌고, 몸은 루트보다 약 50도 오른쪽을 본다. " +
        "그래서 몸이 달려오는 방향을 보도록 루트를 그만큼 왼쪽으로 돌린다")]
    [SerializeField] private float _executionRootYaw = -49.5f;

    [Tooltip("처형당하기 클립(Target_02)을 멈춰 둘 시점 (초). 클립 끝 부분은 반복을 위해 처음 선 자세로 돌아가므로, 그 앞의 누운 자세에서 멈춘다")]
    [SerializeField, Min(0f)] private float _bossTargetHoldTime = 2.05f;

    [Tooltip("처형 클립의 루트 모션으로 대역·보스를 움직일지 여부")]
    [SerializeField] private bool _executionPlayerRootMotion = true;

    [SerializeField] private bool _executionBossRootMotion = true;

    [Tooltip("칼이 꽂히는 시점 (처형 시작부터 초), 그때 화면 흔들림 세기 (m)·시간 (초)과 소리 (비워두면 없음)")]
    [SerializeField, Min(0f)] private float _executionImpactTime = 0.9f;

    [SerializeField, Min(0f)] private float _impactShakeAmplitude = 0.06f;
    [SerializeField, Min(0.01f)] private float _impactShakeDuration = 0.4f;
    [SerializeField] private SoundCue _executionImpactCue;

    [Tooltip("카메라 : 1컷과 같은 쪽 옆에서 대역과 보스 가운데를 본다. 가운데에서 떨어진 거리·높이 (m, 덤불 위로 조금 내려다본다), 바라보는 높이 (m), 화각, " +
        "컷 동안 다가가는 거리 (m), 가운데를 따라가는 부드러움 (초)")]
    [SerializeField, Min(0.5f)] private float _shot2SideDistance = 5f;

    [SerializeField] private float _shot2Height = 2.1f;
    [SerializeField] private float _shot2LookHeight = 0.8f;
    [SerializeField, Range(10f, 90f)] private float _shot2Fov = 42f;
    [SerializeField, Min(0f)] private float _shot2Push = 0.8f;
    [SerializeField, Min(0.01f)] private float _shot2FollowSmoothTime = 0.35f;

    [Header("3컷 : 보스의 영혼(얼굴 VFX)이 꺼지고 길잡이가 빠져나와 날아간다 (보스 몸은 화면 왼쪽 위, 얼굴은 가운데)")]
    [SerializeField, Min(0.1f)] private float _shot3Duration = 3.5f;

    [Tooltip("카메라 : 얼굴에서 떨어진 거리·높이 (m), 화각, 컷 동안 다가가는 거리 (m)")]
    [SerializeField, Min(0.2f)] private float _shot3Distance = 0.9f;

    [SerializeField] private float _shot3Height = 0.85f;
    [SerializeField, Range(10f, 90f)] private float _shot3Fov = 34f;
    [SerializeField, Min(0f)] private float _shot3Push = 0.2f;

    [Tooltip("몸이 화면 왼쪽 위로 가도록 카메라를 돌리는 각도 (도). 0 이면 몸이 화면 위쪽 가운데, 90 이면 왼쪽 가운데")]
    [SerializeField, Range(0f, 90f)] private float _shot3BodyScreenAngle = 45f;

    [Tooltip("영혼(얼굴 VFX)이 꺼지기 시작하는 시점과 꺼지는 시간 (초). 마지막으로 한 번 부풀었다가 깜빡이며 오그라들어 꺼진다")]
    [SerializeField, Min(0f)] private float _soulFadeTime = 0.3f;

    [SerializeField, Min(0.05f)] private float _soulFadeDuration = 0.9f;

    [Tooltip("길잡이가 빠져나오는 시점 (컷 시작부터 초)과, 빠져나오는 자리를 머리에서 정수리 쪽으로 옮기는 거리 (m)")]
    [SerializeField, Min(0f)] private float _guideEmergeTime = 1f;

    [SerializeField, Min(0f)] private float _guideEmergeHeadOffset = 0.25f;

    [Tooltip("길잡이가 날아오르는 높이와 화면 오른쪽으로 가는 거리 (m)")]
    [SerializeField] private float _guideEscapeHeight = 3.5f;

    [SerializeField] private float _guideEscapeSide = 2f;

    [Header("길잡이(영혼) : 길 안내 빛무리 프리팹 (03.Prefabs/Stage/LightSwarm). 안내 스크립트는 떼고 빛만 쓴다")]
    [SerializeField] private GameObject _guidePrefab;

    [SerializeField, Min(0.01f)] private float _guideFadeInDuration = 0.4f;

    [Tooltip("길잡이가 나타날 때 소리 (비워두면 없음)")]
    [SerializeField] private SoundCue _guideAppearCue;

    [Header("4컷 : 길잡이가 플레이어 주위를 자유롭게 날다가 달 쪽으로 떠난다 (달은 화면 가운데 위)")]
    [SerializeField, Min(0.1f)] private float _shot4Duration = 5f;

    [Header("4컷 : 쓰러진 보스가 일반 몬스터처럼 타들어 가며 (디졸브) 사라지고, 실사풍 불씨가 날린다")]
    [Tooltip("실사풍으로 불타는 디졸브 머티리얼 (Boss/BurnDissolveLit 셰이더, M_BossDeathBurnDissolve). 비워 두면 보스는 사라지지 않는다")]
    [SerializeField] private Material _bossDissolveMaterial;

    [Tooltip("4컷이 시작되고 타들어 가기 시작하는 시점과 다 사라지기까지 걸리는 시간 (초)")]
    [SerializeField, Min(0f)] private float _bossDissolveStartTime = 0.4f;

    [SerializeField, Min(0.1f)] private float _bossDissolveDuration = 3.5f;

    [Tooltip("타들어 가는 동안 보스 몸 둘레에서 날리는 실사풍 불씨 (VFX_BossDeathEmbers)와 1초에 나오는 최대 수 (타는 가운데쯤 가장 많다)")]
    [SerializeField] private GameObject _bossEmberPrefab;

    [SerializeField, Min(0f)] private float _bossEmberRate = 160f;

    [Tooltip("카메라 : 플레이어 뒤로 떨어진 거리·높이 (m), 화각")]
    [SerializeField, Min(0.5f)] private float _shot4Distance = 4.5f;

    [SerializeField] private float _shot4Height = 0.8f;
    [SerializeField, Range(10f, 90f)] private float _shot4Fov = 55f;

    [Tooltip("달을 화면 가운데보다 위로 올리는 각도 (도). 클수록 달이 위로 가고 플레이어가 화면 가운데로 온다")]
    [SerializeField, Range(0f, 40f)] private float _moonScreenRaise = 8f;

    [Tooltip("달 자리 (비워두면 하늘 머티리얼의 달 방향(_MoonDir), 그것도 없으면 해(Directional Light) 반대 방향)")]
    [SerializeField] private Transform _moonPoint;

    [Tooltip("길잡이가 플레이어 주위를 도는 반지름 (m), 바퀴 수, 높이 (시작 → 끝, m), 도는 시간 비율 (나머지 시간은 달 쪽으로 날아간다)")]
    [SerializeField, Min(0.1f)] private float _guideOrbitRadius = 1.3f;

    [SerializeField, Min(0f)] private float _guideOrbitTurns = 1.25f;
    [SerializeField] private float _guideOrbitStartHeight = 0.4f;
    [SerializeField] private float _guideOrbitEndHeight = 2.2f;
    [SerializeField, Range(0.1f, 0.9f)] private float _guideOrbitRatio = 0.55f;

    [Tooltip("달 쪽으로 날아가는 거리 (m)와, 끝에서 빛이 사그라드는 시간 비율")]
    [SerializeField, Min(1f)] private float _guideDepartDistance = 25f;

    [SerializeField, Range(0f, 1f)] private float _guideFadeOutRatio = 0.25f;

    // 정해 둔 시점(기준 순간부터 Delay 초)에 내는 연출 효과음 하나
    [Serializable]
    private struct TimedSound
    {
        public SoundCue Cue;
        public float Delay;

        public TimedSound(SoundCue cue, float delay)
        {
            Cue = cue;
            Delay = delay;
        }
    }

    [Header("연출 효과음 (2D 소리, 비워두면 없음) : 처형 동작이 시작된 뒤 몇 초에 낼지 (2컷)")]
    [SerializeField] private TimedSound[] _executionSounds;

    [Header("연출 효과음 : 3컷(영혼 · 길잡이), 4컷(달) 이 시작된 뒤 몇 초에 낼지")]
    [SerializeField] private TimedSound[] _soulShotSounds;

    [SerializeField] private TimedSound[] _moonShotSounds;

    [Header("건너뛸 때 남은 연출 효과음을 줄여 끄는 시간 (초)")]
    [SerializeField, Min(0f)] private float _skipSoundFadeTime = 0.3f;

    // 지금 연출에서 낸 효과음. 건너뛰면 줄여 끈다
    private readonly List<SoundHandle> _cinematicSounds = new List<SoundHandle>();

    [Header("끝 : 암전 뒤 플레이어 화면으로 돌아간다 (어두워짐 → 머묾 → 밝아짐, 초)")]
    [SerializeField, Min(0.01f)] private float _endFadeOutDuration = 0.75f;

    [SerializeField, Min(0f)] private float _endBlackHoldDuration = 0.5f;
    [SerializeField, Min(0.01f)] private float _endFadeInDuration = 0.6f;

    [Header("화면 · 카메라 흔들림")]
    [SerializeField, Range(0f, 0.3f)] private float _letterboxHeight = 0.11f;

    [SerializeField, Min(0f)] private float _handheldAmplitude = 0.02f;
    [SerializeField, Min(0f)] private float _handheldFrequency = 0.5f;

    private enum Shot
    {
        None,
        Side,
        SideExecution,
        BossFace,
        Moon
    }

    // Input System 프로젝트 액션 중 플레이어 조작 맵 이름. 연출 동안 통째로 끈다
    private const string PlayerActionMapName = "Player";

    private const string StandInName = "BossDeathStandIn";
    private const string BossGraphName = "BossDeathTarget";

    // 플레이어 프리팹의 무기 소켓 이름 (PlayerDualBlade 가 켜고 끄는 것과 같다)
    private const string LeftBladeName = "WeaponSocket_L";
    private const string RightBladeName = "Socket_Weapon_R";
    private const string RightDualBladeName = "Socket_Weapon_R_Dual";

    // 대역 클립 순서
    private const int SwitchClip = 0;
    private const int RunClip = 1;
    private const int ExecutionClip = 2;
    private const int StandClip = 3;

    private const int BossTargetClip = 0;

    // 대역 검에 붙은 쌍검 전환 VFX 이름 (플레이어 프리팹의 검 아래)
    private const string BladeTrailName = "VFX_WeaponSwitch_BladeTrail";
    private const string BladeAuraName = "VFX_WeaponSwitch_BladeAura";

    /// <summary>
    /// 쌍검 전환 응축·몸 기운 VFX 를 대역 발밑에서 띄우는 높이 (m, 플레이어 프리팹과 같게)
    /// </summary>
    private const float SwitchChargeHeight = 1f;

    private const float SwitchGroundHeight = 0.05f;

    /// <summary>
    /// 2컷에서 대역·보스 바깥으로 화면에 남기는 여유 (m)와, 화면 비율을 모를 때 쓰는 값
    /// </summary>
    private const float ExecutionFrameMargin = 1.2f;

    private const float DefaultAspect = 16f / 9f;

    /// <summary>
    /// 2컷 카메라가 가리면 돌려 볼 각도 (도, 처음 옆자리 기준. 180 은 반대쪽 옆), 처형하며 둘이 함께 달려오던 쪽으로 나가는 어림 거리
    /// (m, Execution_02·Target_02 루트 모션), 시야를 가린다고 볼 레이어와 소품 메시 범위의 최대 크기 (m)
    /// </summary>
    private static readonly float[] ExecutionSideAngles = { 0f, 30f, -30f, 60f, -60f, 180f, 150f, -150f, 120f, -120f };

    private const float ExecutionTravelEstimate = 3.5f;

    private static readonly int ViewBlockMask = (1 << Layers.Environment) | (1 << Layers.Destructible) | (1 << Layers.Barrier);

    private const float MaxViewBlockerSize = 12f;

    /// <summary>
    /// 멈춘 응축·터진 해방 VFX 를 지우기까지 기다리는 시간 (초)
    /// </summary>
    private const float EffectCleanupDelay = 2.5f;

    /// <summary>
    /// 다 탄 보스의 디졸브 보이는 정도. 디졸브 셰이더는 0 이면 알파 클리핑이 꺼져 다시 다 보이므로 0 보다 조금 크게 둔다
    /// </summary>
    private const float BurnedVisibility = 0.002f;

    /// <summary>
    /// 대역 머리 높이를 믿을 수 있는 최소값 (m). 이보다 낮으면 (엎드림 등) 보스 크기 비율을 재지 않는다
    /// </summary>
    private const float MinStandInHeadHeight = 0.5f;

    /// <summary>
    /// 칼을 뽑을 때 피가 나오는 심장 자리 : 두 위팔 가운데에서 왼쪽 위팔 쪽으로 옮기는 비율, 엉덩이 쪽으로 내리는 비율,
    /// 엎드린 등 위로 띄우는 높이 (m)
    /// </summary>
    private const float HeartSideBlend = 0.4f;

    private const float HeartDownBlend = 0.2f;

    private const float HeartBloodSurfaceLift = 0.12f;

    /// <summary>
    /// 심장에서 터진 피 VFX 를 지우기까지 기다리는 시간 (초)
    /// </summary>
    private const float HeartBloodLifetime = 4f;

    /// <summary>
    /// 1컷에서 달릴 거리가 짧을 때 서 있지 않고 느리게 달려 맞출 수 있는 최소 속도 (달리기 속도 기준 비율). 더 느려야 하면 서 있다가 달린다
    /// </summary>
    private const float MinFittedRunSpeedRatio = 0.7f;

    /// <summary>
    /// 이 거리(m)보다 가까우면 달려가던 자리에 닿은 것으로 본다
    /// </summary>
    private const float ArriveDistance = 0.1f;

    /// <summary>
    /// 땅을 찾는 레이를 쏘는 높이와 길이 (m)
    /// </summary>
    private const float GroundRayStartHeight = 2f;

    private const float GroundRayDistance = 6f;

    private static readonly int GroundMask = (1 << Layers.Ground) | (1 << Layers.Environment);

    /// <summary>
    /// 달리는 길을 막는다고 볼 레이어와, 길을 볼 높이 (m), 막혔을 때 벽 앞에 남기는 거리 (m)
    /// </summary>
    private static readonly int RunBlockMask = (1 << Layers.Environment) | (1 << Layers.Barrier);

    private const float RunBlockCheckHeight = 1f;
    private const float RunBlockMargin = 1f;

    /// <summary>
    /// 머리·엉덩이를 찾지 못할 때 쓰는 높이 (m)
    /// </summary>
    private const float FallbackHeadHeight = 1.4f;

    private const float FallbackHipsHeight = 0.9f;

    /// <summary>
    /// 길잡이가 처음 나타나는 자리를 얼굴에서 띄우는 높이 (m)
    /// </summary>
    private const float GuideEmergeLift = 0.05f;

    /// <summary>
    /// 3컷 길잡이가 날아가며 처음에 반대쪽으로 살짝 휘는 정도 (오르는 높이·옆 거리 비율)
    /// </summary>
    private const float GuideEscapeCurveHeight = 0.4f;

    private const float GuideEscapeCurveSide = -0.4f;

    /// <summary>
    /// 영혼이 꺼질 때 : 부푸는 구간 비율과 부푸는 정도, 깜빡이기 시작하는 비율과 깜빡이는 빠르기 (초당), 가장 작게 줄어드는 크기 비율
    /// </summary>
    private const float SoulSwellRatio = 0.25f;

    private const float SoulSwellAmount = 0.35f;
    private const float SoulFlickerStart = 0.35f;
    private const float SoulFlickerRate = 14f;
    private const float SoulMinScale = 0.01f;

    /// <summary>
    /// 4컷 길잡이가 플레이어 주위를 돌기 시작하는 각도 (카메라에서 본 플레이어 왼쪽 아래, 도)
    /// </summary>
    private const float GuideOrbitStartAngle = 200f;

    private const float FullTurnDegrees = 360f;

    private static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
    private static readonly int IdleHash = Animator.StringToHash("Idle");

    public static BossDeathCinematic Instance { get; private set; }

    /// <summary>
    /// 연출이 끝까지 재생되고 플레이어 화면으로 돌아왔을 때 발생한다 (게임 클리어 화면 등)
    /// </summary>
    public event Action Finished;

    public bool IsPlaying => _isPlaying;

    private bool _isPlaying;
    private Coroutine _routine;
    private Shot _shot;

    // 연출 매니저에 맡긴 재생 요청 (끝나면 매니저에 알린다)
    private BossCinematicRequest _request;
    private float _shotElapsed;

    private BossCinematicCamera _camera;
    private BossIntroScreen _screen;

    // 보스
    private BossController _boss;
    private Transform _bossTransform;
    private Animator _bossAnimator;
    private BossCinematicClipPlayer _bossClips;

    // 진짜 플레이어 (숨기고 조작을 막는다)
    private Transform _player;
    private PlayerMovement _playerMovement;
    private Animator _playerModel;

    // 대역이 쌍검으로 바꾸고 달릴 때 인게임과 같은 소리를 내는 진짜 플레이어의 효과음 (없으면 소리 없음)
    private PlayerSound _playerSound;

    // 숨긴 진짜 플레이어 모델의 애니메이션 이벤트를 꺼 두었다가 되돌린다 (숨긴 채 소리를 내지 않게)
    private bool _playerModelFiredEvents;
    private bool _isPlayerModelMuted;
    private InputActionMap _playerActions;
    private Renderer[] _playerRenderers;
    private bool[] _playerRendererStates;

    // 플레이어 대역과 무기 소켓
    private GameObject _standIn;

    // 3컷 동안 숨긴 대역 렌더러와 원래 켜짐 상태 (숨기지 않았으면 null)
    private Renderer[] _standInRenderers;
    private bool[] _standInRendererStates;
    private Animator _standInAnimator;
    private BossCinematicClipPlayer _standInClips;
    private GameObject _leftBlade;
    private GameObject _rightBlade;
    private GameObject _rightDualBlade;

    // 대역의 쌍검 전환 VFX : 검 꼬리·검 기운 (대역 검에 붙어 있다)과, 응축 VFX (힘이 터질 때 멈춘다)
    private ParticleSystem[] _bladeTrails;
    private ParticleSystem[] _bladeAuras;
    private GameObject _switchCharge;

    // 처형을 시작할 때 대역을 처형 자리·방향으로 섞는 동안 옮길 거리·각도
    private Vector3 _alignOffset;
    private float _alignYaw;
    private float _alignDuration;
    private float _alignElapsed;

    // 처형 중 대역을 보스 등 위로 붙이는 중인지와, 처형을 시작하고 흐른 시간
    private bool _isMounting;
    private float _mountElapsed;

    // 처형 중 큰 보스에 맞춰 대역을 땅에서 띄우는 높이 (m)
    private float _mountLift;

    // 보스가 대역보다 몇 배 큰지 (처형을 시작할 때 잰다. 1 이면 띄우지 않는다)
    private float _mountSizeRatio = 1f;

    // 4컷에서 보스를 타들어 가게 하는 디졸브 (보스 메시 머티리얼을 잠시 바꾼다)와 그 코루틴, 날리는 불씨
    private BossSwordDissolver _bossDissolver;
    private Coroutine _bossDissolveRoutine;
    private ParticleSystem _bossEmbers;

    // 2컷 카메라가 따라가는 대역·보스 가운데
    private Vector3 _shot2Focus;
    private Vector3 _shot2FocusVelocity;
    private Vector3 _shot2Side;
    private float _shot2Distance;
    private float _shot2DistanceVelocity;

    // 대역이 달려가는 자리. 닿으면 멈추고, standOnArrive 면 서 있기 클립으로 바꾼다
    private bool _isRunning;
    private bool _standOnArrive;
    private Vector3 _runTarget;

    // 지금 달리는 속도 (m/s). 보통은 _runSpeed, 1컷에서 달릴 거리가 조금 짧으면 그만큼 느리게
    private float _currentRunSpeed;

    // 보스 → 플레이어 반대 방향 (대역이 달리는 방향, 수평)
    private Vector3 _runDirection;

    // 컷마다 시작할 때 정해 두는 카메라 자리
    private Vector3 _shotCameraStart;
    private Vector3 _shotLookAt;
    private Quaternion _shotRotation;

    // 길잡이와 4컷 달 방향
    private GuideLight _guide;
    private Vector3 _moonDirection;

    // Domain Reload 를 꺼도 이전 플레이의 상태가 남지 않게 한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    // 보스가 진짜로 죽을 때 부른다. 연출 매니저에 재생을 맡겼거나 이미 맡겨 두었으면 true.
    // 씬에 연출이 없으면 false (보스는 원래 사망 동작을 재생한다)
    public static bool TryRequest(BossController boss)
    {
        if (Instance == null || boss == null || !Instance.isActiveAndEnabled) return false;
        if (Instance._request != null) return true;

        Instance.Request(boss);
        return true;
    }

    private void Request(BossController boss)
    {
        _boss = boss;
        _request = new BossCinematicRequest(nameof(BossDeathCinematic), () => Play(boss), Skip);
        _request.Submit();
    }

    private void OnEnable()
    {
        Instance = this;
    }

    // 연출 도중 꺼지면 바꿔 둔 것을 모두 되돌린다. 차례를 기다리던 중이면 요청을 거두고 보스 사망을 바로 알린다
    private void OnDisable()
    {
        if (_isPlaying)
        {
            if (_routine != null)
                StopCoroutine(_routine);

            _routine = null;
            Finish(false);
        }
        else if (_request != null)
        {
            CompleteRequest();
        }

        if (Instance == this)
            Instance = null;
    }

    // 보스는 처형당한 자세로 남아 있으므로 연출 오브젝트가 사라질 때 보스 그래프를 지운다
    private void OnDestroy()
    {
        if (_bossClips != null)
        {
            _bossClips.Destroy();
            _bossClips = null;
        }
    }

    private void Update()
    {
        if (_standInClips != null)
            _standInClips.Tick(Time.deltaTime);

        if (_bossClips != null)
            _bossClips.Tick(Time.deltaTime);
    }

    private void LateUpdate()
    {
        if (!_isPlaying) return;

        UpdateRun();
        UpdateAlign();
        UpdateMount();
        KeepStandInOnGround();
        UpdateCamera();

        if (_camera != null)
            _camera.Apply();
    }

    private void Play(BossController boss)
    {
        _boss = boss;
        _bossTransform = boss.transform;
        _bossAnimator = boss.GetComponent<Animator>();
        _isPlaying = true;
        _routine = StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        yield return new WaitForSeconds(_startDelay);

        _screen = new BossIntroScreen();
        yield return Fade(0f, 1f, _fadeOutDuration);

        if (!BeginCinematicView())
        {
            yield return Fade(1f, 0f, _fadeInDuration);
            _routine = null;
            Finish(false);
            yield break;
        }

        yield return new WaitForSeconds(_blackHoldDuration);
        StartCoroutine(Fade(1f, 0f, _fadeInDuration));
        _cinematicSounds.Clear();

        yield return RunShot();
        yield return ExecutionShot();
        StartTimedSounds(_soulShotSounds);
        yield return SoulShot();
        StartTimedSounds(_moonShotSounds);
        yield return MoonShot();

        // 암전 동안 진짜 플레이어를 대역 자리로 옮겨 돌려준다
        yield return Fade(0f, 1f, _endFadeOutDuration);
        RestoreGameplay();
        yield return new WaitForSeconds(_endBlackHoldDuration);
        yield return Fade(1f, 0f, _endFadeInDuration);

        _routine = null;
        Finish(true);
    }

    // 첫 암전 동안 : 조작을 막고 HUD 를 숨기고, 연출 카메라·레터박스를 켠 뒤 대역을 달리기 시작할 자리에 세운다
    private bool BeginCinematicView()
    {
        if (!LockPlayer()) return false;

        _screen.HideHud();
        _screen.SetLetterbox(_letterboxHeight);
        _camera = new BossCinematicCamera(_handheldAmplitude, _handheldFrequency);

        // 보스는 정해 둔 자리로 옮기고, 대역은 정해 둔 쪽에서 달려온다 (어디서 쓰러뜨렸든 같은 구도).
        // 자리를 정하지 못하면 쓰러뜨린 때 플레이어 쪽에서 달려온다
        _runDirection = Flatten(_bossTransform.position - _player.position);

        if (_runDirection.sqrMagnitude <= Mathf.Epsilon)
            _runDirection = -Flatten(_bossTransform.forward);

        MoveBossToStage();

        // 검 던지기 도중 쓰러졌으면 던진 검이 사라진 뒤에야 손에 다시 생겨나, 연출 도중 검이 갑자기 나타난다. 지금 바로 두 손에 쥐여 둔다
        foreach (BossDodgeSwordThrowPattern throwPattern in _boss.GetComponentsInChildren<BossDodgeSwordThrowPattern>(true))
        {
            throwPattern.RestoreHeldSwordsNow();
        }

        // 진짜 플레이어가 보이는 모습 그대로 복제한 뒤 숨긴다
        Vector3 start = GetRunStart();
        CreateStandIn(start, Quaternion.LookRotation(_runDirection));
        HidePlayer();

        // 보스는 쓰러지지 않고 선 채 멈춰 있다. 처형 클립이 대역을 보스 등 뒤에 붙도록 만들어져, 달려오는 플레이어에게 등을 보이고 선다
        HoldBossStandingPose();

        return true;
    }

    // 처형당하기 클립(Target_02)의 첫 자세로 세워 둔다 (대기 동작 대신). 처형이 시작되면 같은 클립이 이 자세부터 이어 재생돼,
    // 자세가 갑자기 바뀌며 대기 자세에서 몸에 가려져 있던 왼손 검이 그때서야 보이는 일이 없다. 클립이 없으면 대기 동작을 쓴다
    private void HoldBossStandingPose()
    {
        _bossTransform.rotation = GetBossStandingRotation();

        if (_bossAnimator == null) return;

        if (_bossTargetClip == null)
        {
            _bossAnimator.CrossFade(IdleHash, 0f, 0, 0f);
            return;
        }

        _bossAnimator.applyRootMotion = false;

        if (_bossClips == null)
            _bossClips = new BossCinematicClipPlayer(_bossAnimator, BossGraphName, new[] { _bossTargetClip });

        _bossClips.Play(BossTargetClip, 0f, false, 0f);
    }

    // 달려오는 플레이어에게 등을 보이고 선 방향. 처형당하기 클립의 첫 자세는 몸이 루트보다 오른쪽을 보므로 처형 루트 방향을 쓴다
    private Quaternion GetBossStandingRotation()
    {
        return (_bossTargetClip != null) ? GetExecutionRootRotation() : Quaternion.LookRotation(_runDirection);
    }

    // 어디서 쓰러뜨렸든 같은 자리 · 같은 구도로 찍도록 보스를 옮기고 대역이 달려올 방향을 정한다 (암전 동안)
    private void MoveBossToStage()
    {
        if (!_useFixedStage) return;

        _bossTransform.position = SnapToGround(_executionStagePosition);

        Vector3 runDirection = Flatten(_executionStagePosition - _runFromPosition);

        if (runDirection.sqrMagnitude > Mathf.Epsilon)
            _runDirection = runDirection;
    }

    // 1컷에서 대역이 쌍검으로 바꾸고 달리기 시작하는 자리 : 1컷 동안 달린 뒤 2컷 시작 자리에 닿도록 달려오는 방향 뒤로 떨어뜨린 자리.
    // 보스와 그 자리 사이에 벽이 있으면 벽 앞으로 당긴다 (그만큼 쌍검으로 바꾼 뒤 서 있다가 달려 컷 길이는 그대로다)
    private Vector3 GetRunStart()
    {
        float switchLength = (_weaponSwitchClip != null) ? _weaponSwitchClip.length : 0f;
        float runTime = Mathf.Max(0f, _shot1Duration - Mathf.Max(0f, switchLength - _runBlendDuration));
        float distance = GetExecutionDistance() + _shot2RunDistance + _runSpeed * runTime;
        distance = Mathf.Min(distance, _maxRunStartDistance);

        Vector3 origin = _bossTransform.position + Vector3.up * RunBlockCheckHeight;

        if (Physics.Raycast(origin, -_runDirection, out RaycastHit hit, distance, RunBlockMask, QueryTriggerInteraction.Ignore))
            distance = Mathf.Max(GetExecutionDistance() + _shot2RunDistance, hit.distance - RunBlockMargin);

        return SnapToGround(_bossTransform.position - _runDirection * distance);
    }

    // 1컷 : 제자리에서 쌍검으로 바꾸고 보스를 향해 달린다. 카메라는 옆에서 따라가며 대역을 화면 왼쪽에 둔다
    private IEnumerator RunShot()
    {
        BeginShot(Shot.Side);

        _standInClips.Play(SwitchClip, 0f, false);
        PlaySwitchCharge();

        // 인게임 쌍검 전환을 시작할 때와 같은 기운 소리 (검을 뽑는 소리는 전환 클립의 이벤트로 낸다)
        if (_playerSound != null)
            _playerSound.PlayWeaponSwitchEnergy();

        float switchLength = _standInClips.HasClip(SwitchClip) ? _standInClips.GetLength(SwitchClip) : 0f;
        float switchEndTime = Mathf.Max(0f, switchLength - _runBlendDuration);
        Vector3 shot2Start = GetShot2Start();

        // 컷이 끝날 때 2컷 시작 자리에 닿도록 달린다 (컷 길이 _shot1Duration 이 달라지지 않게).
        // 달릴 거리가 조금 짧으면 (시작 거리 상한 · 벽에 걸림) 쌍검으로 바꾸자마자 조금 느리게 달린다.
        // 잠깐 서 있다가 달리면 서 있기 → 달리기로 짧게 바뀌며 몸을 떠는 것처럼 보인다. 많이 짧을 때만 서 있다가 늦게 달린다
        Vector3 toShot2 = shot2Start - _standIn.transform.position;
        toShot2.y = 0f;
        float runDuration = Mathf.Max(_shot1Duration - switchEndTime, Mathf.Epsilon);
        float fittedSpeed = Mathf.Min(_runSpeed, toShot2.magnitude / runDuration);
        bool runsSlower = fittedSpeed >= _runSpeed * MinFittedRunSpeedRatio;
        float runSpeed = runsSlower ? fittedSpeed : _runSpeed;
        float runStartTime = runsSlower ? switchEndTime : Mathf.Max(switchEndTime, _shot1Duration - toShot2.magnitude / _runSpeed);
        bool isWaiting = false;
        bool isRunStarted = false;
        bool hasRevealed = false;

        // 달려가던 대역이 2컷 시작 자리에 닿으면 (멈추는 모습이 보이기 전에) 바로 끊는다
        while (_shotElapsed < _shot1Duration && !(isRunStarted && !_isRunning))
        {
            if (_shotElapsed >= _leftBladeDrawTime || switchLength <= 0f)
                SetActive(_leftBlade, true);

            if (_shotElapsed >= _rightBladeDrawTime || switchLength <= 0f)
                ShowRightDualBlade();

            // 플레이어 쌍검 전환과 같이 : 힘이 터지는 순간 응축을 멈추고 해방을 터뜨리며 검·몸 기운을 켠다
            if (!hasRevealed && (_shotElapsed >= _weaponRevealTime || switchLength <= 0f))
            {
                hasRevealed = true;
                PlaySwitchRelease();
            }

            if (!isWaiting && !isRunStarted && _shotElapsed >= switchEndTime && runStartTime > switchEndTime)
            {
                isWaiting = true;
                _standInClips.Play(StandClip, _standBlendDuration, true);
            }

            if (!isRunStarted && _shotElapsed >= runStartTime)
            {
                isRunStarted = true;
                StartRun(shot2Start, false, runSpeed);
            }

            yield return null;
        }

        SetActive(_leftBlade, true);
        ShowRightDualBlade();
    }

    // 쌍검 전환 시작 : 대역 몸에 힘이 모이고 두 검에 빛 꼬리가 생긴다
    private void PlaySwitchCharge()
    {
        _switchCharge = SpawnOnStandIn(_switchChargePrefab, Vector3.up * SwitchChargeHeight);
        PlayParticles(_bladeTrails, true);
    }

    // 쌍검 전환 해방 : 응축·빛 꼬리를 멈추고 발밑에서 해방이 터지며, 검 기운·몸 기운이 피어오른다 (연출이 끝날 때까지 유지)
    private void PlaySwitchRelease()
    {
        StopEffect(_switchCharge);
        _switchCharge = null;
        PlayParticles(_bladeTrails, false);

        GameObject release = SpawnOnStandIn(_switchReleasePrefab, Vector3.up * SwitchGroundHeight);

        if (release != null)
        {
            release.transform.SetParent(null, true);
            Destroy(release, GetEffectDuration(release) + EffectCleanupDelay);
        }

        SpawnOnStandIn(_switchBuffAuraPrefab, Vector3.up * SwitchGroundHeight);
        PlayParticles(_bladeAuras, true);
    }

    // 대역 아래에 VFX 를 띄우고 재생한다 (대역과 함께 사라진다)
    private GameObject SpawnOnStandIn(GameObject prefab, Vector3 localPosition)
    {
        if (prefab == null || _standIn == null) return null;

        GameObject effect = Instantiate(prefab, _standIn.transform);
        effect.transform.SetLocalPositionAndRotation(localPosition, Quaternion.identity);

        foreach (ParticleSystem particle in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            particle.Play(false);
        }

        return effect;
    }

    private static float GetEffectDuration(GameObject effect)
    {
        float duration = 0f;

        foreach (ParticleSystem particle in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            duration = Mathf.Max(duration, particle.main.duration + particle.main.startLifetime.constantMax);
        }

        return duration;
    }

    // 반복 VFX 를 새로 뿜지 않게 멈추고, 남은 입자가 사라진 뒤 지운다
    private static void StopEffect(GameObject effect)
    {
        if (effect == null) return;

        foreach (ParticleSystem particle in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        effect.transform.SetParent(null, true);
        Destroy(effect, EffectCleanupDelay);
    }

    private static void PlayParticles(ParticleSystem[] particles, bool isPlaying)
    {
        if (particles == null) return;

        foreach (ParticleSystem particle in particles)
        {
            if (particle == null) continue;

            if (isPlaying)
                particle.Play(true);
            else
                particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    // 2컷 : 옆에서 본다. 대역이 보스 등 뒤로 달려와 멈추지 않고 그대로 보스와 함께 처형 동작(연무)을 한다
    private IEnumerator ExecutionShot()
    {
        Vector3 executionPoint = GetExecutionPoint();

        // 컷이 바뀌는 순간 대역을 달려오는 자리에 둔다
        _standIn.transform.SetPositionAndRotation(GetShot2Start(), Quaternion.LookRotation(_runDirection));
        _bossTransform.rotation = GetBossStandingRotation();
        BeginShot(Shot.SideExecution);

        StartRun(executionPoint, false);

        while (_isRunning && _shotElapsed < _shot2Duration)
        {
            yield return null;
        }

        StartExecution(executionPoint);
        StartTimedSounds(_executionSounds);

        float executionStart = _shotElapsed;
        bool hasImpacted = false;
        bool hasBled = false;

        while (_shotElapsed < _shot2Duration)
        {
            if (!hasImpacted && _shotElapsed - executionStart >= _executionImpactTime)
            {
                hasImpacted = true;
                PlayImpact();
            }

            if (!hasBled && _shotElapsed - executionStart >= _heartBloodTime)
            {
                hasBled = true;
                PlayHeartBlood();
            }

            yield return null;
        }
    }

    // 기준 순간(처형 시작, 컷 시작)에 부른다. 효과음을 정해 둔 시간마다 낸다
    private void StartTimedSounds(TimedSound[] sounds)
    {
        if (sounds == null || sounds.Length == 0) return;

        StartCoroutine(PlayTimedSounds(sounds));
    }

    private IEnumerator PlayTimedSounds(TimedSound[] sounds)
    {
        float lastDelay = 0f;

        foreach (TimedSound sound in sounds)
        {
            lastDelay = Mathf.Max(lastDelay, sound.Delay);
        }

        float previous = float.NegativeInfinity;
        float elapsed = 0f;

        while (true)
        {
            // 지난 프레임 뒤부터 지금까지 시간이 된 소리를 낸다 (순서와 상관없이 한 번씩)
            foreach (TimedSound sound in sounds)
            {
                if (sound.Delay > previous && sound.Delay <= elapsed)
                    PlayCinematicSound(sound.Cue);
            }

            if (elapsed >= lastDelay) yield break;

            previous = elapsed;
            yield return null;
            elapsed += Time.deltaTime;
        }
    }

    // 연출 효과음은 연출 카메라가 보는 장면에 맞춘 2D 소리라 자리와 상관없이 같은 크기로 들린다 (큐의 Spatial Blend 0)
    private void PlayCinematicSound(SoundCue cue)
    {
        SoundHandle handle = BossSound.Play(cue, transform.position);

        if (handle.IsPlaying)
            _cinematicSounds.Add(handle);
    }

    // 건너뛰면 남은 연출 효과음을 줄여 끈다
    private void FadeOutCinematicSounds()
    {
        foreach (SoundHandle handle in _cinematicSounds)
        {
            handle.Stop(_skipSoundFadeTime);
        }

        _cinematicSounds.Clear();
    }

    // 칼을 뽑는 순간 엎드린 보스의 심장 (등 쪽 왼쪽 가슴)에서 피가 위로 뿜어져 나온다
    private void PlayHeartBlood()
    {
        if (_heartBloodPrefab == null) return;

        // 심장 = 두 위팔 가운데 (가슴 위쪽)에서 왼쪽 위팔 쪽 · 엉덩이 쪽으로 조금 옮긴 곳. 엎드린 등 위로 조금 띄운다.
        // 어깨 · 가슴 뼈는 휴머노이드에서 선택 뼈라 빠져 있으면 엉뚱한 자리가 되므로, 반드시 있는 위팔 · 엉덩이 뼈로 구한다
        Vector3 leftArm = GetBonePosition(HumanBodyBones.LeftUpperArm, FallbackHipsHeight);
        Vector3 rightArm = GetBonePosition(HumanBodyBones.RightUpperArm, FallbackHipsHeight);
        Vector3 hips = GetBonePosition(HumanBodyBones.Hips, FallbackHipsHeight);
        Vector3 chestTop = (leftArm + rightArm) * 0.5f;
        Vector3 heart = Vector3.Lerp(chestTop, leftArm, HeartSideBlend) + (hips - chestTop) * HeartDownBlend + Vector3.up * HeartBloodSurfaceLift;

        // 피 프리팹은 앞(+Z)으로 뿜어진다. 등에서 위로 뿜게 하고, 줄기(+X)는 달려온 방향과 나란히 눕힌다
        Vector3 streak = (_runDirection.sqrMagnitude > Mathf.Epsilon) ? _runDirection : Vector3.forward;
        GameObject blood = Instantiate(_heartBloodPrefab, heart, Quaternion.LookRotation(Vector3.up, Vector3.Cross(Vector3.up, streak)));
        blood.transform.localScale *= _heartBloodScale;

        // 피 프리팹은 끝나도 스스로 지워지지 않는다 (파티클 Stop Action 이 없다)
        Destroy(blood, HeartBloodLifetime);
    }

    // 3컷 : 쓰러진 보스 얼굴을 가운데 두고, 영혼(얼굴 VFX)을 끈 뒤 길잡이가 빠져나와 화면 오른쪽 위로 날아간다
    private IEnumerator SoulShot()
    {
        Vector3 head = GetBonePosition(HumanBodyBones.Head, FallbackHeadHeight);
        BeginShot(Shot.BossFace);

        // 보스 위에 올라탄 대역의 다리가 얼굴 클로즈업을 가리므로 이 컷 동안만 숨긴다 (4컷에서 다시 보인다)
        SetStandInVisible(false);

        // 길잡이는 영혼이 꺼진 머리에서, 몸이 아니라 정수리 쪽으로 빠져나와 날아간다
        Vector3 emergePoint = GetHeadTop(head) + Vector3.up * GuideEmergeLift;
        Vector3 right = _shotRotation * Vector3.right;
        Vector3 escapeEnd = emergePoint + Vector3.up * _guideEscapeHeight + Flatten(right) * _guideEscapeSide;
        Vector3 escapeControl = emergePoint + Vector3.up * (_guideEscapeHeight * GuideEscapeCurveHeight)
            + Flatten(right) * (_guideEscapeSide * GuideEscapeCurveSide);

        bool hasFadedSoul = false;
        float flightDuration = Mathf.Max(_shot3Duration - _guideEmergeTime, Mathf.Epsilon);

        while (_shotElapsed < _shot3Duration)
        {
            if (!hasFadedSoul && _shotElapsed >= _soulFadeTime)
            {
                hasFadedSoul = true;
                StartCoroutine(ExtinguishSoul());
            }

            if (_shotElapsed >= _guideEmergeTime)
            {
                float flight = _shotElapsed - _guideEmergeTime;

                if (_guide == null)
                    SpawnGuide(emergePoint);

                if (_guide != null)
                {
                    float t = EaseInOut(flight / flightDuration);
                    _guide.SetPosition(QuadraticBezier(emergePoint, escapeControl, escapeEnd, t));
                    _guide.SetIntensity(Mathf.Clamp01(flight / _guideFadeInDuration));
                }
            }

            yield return null;
        }
    }

    // 4컷 : 달을 화면 가운데 위에 두고 플레이어 등 뒤에서 본다. 길잡이가 플레이어 주위를 돌며 날아오르다 달 쪽으로 떠난다
    private IEnumerator MoonShot()
    {
        Transform standIn = _standIn.transform;
        _moonDirection = FindMoonDirection(standIn.position);

        Vector3 moonFlat = Flatten(_moonDirection);

        if (moonFlat.sqrMagnitude <= Mathf.Epsilon)
            moonFlat = _runDirection;

        // 처형을 마친 대역이 다시 보이며 달을 바라보고 선다
        SetStandInVisible(true);
        _isRunning = false;
        _isMounting = false;
        standIn.rotation = Quaternion.LookRotation(moonFlat);
        _standInAnimator.applyRootMotion = false;
        _standInClips.Play(StandClip, _standBlendDuration, true);

        BeginShot(Shot.Moon);

        if (_guide == null)
            SpawnGuide(standIn.position);

        // 쓰러진 보스가 타들어 가며 사라진다
        _bossDissolveRoutine = StartCoroutine(DissolveBoss());

        Vector3 center = standIn.position;
        float orbitDuration = _shot4Duration * _guideOrbitRatio;
        float departDuration = Mathf.Max(_shot4Duration - orbitDuration, Mathf.Epsilon);
        float startAngle = Quaternion.LookRotation(moonFlat).eulerAngles.y + GuideOrbitStartAngle;
        Vector3 orbitEnd = GetOrbitPoint(center, startAngle, 1f);
        Vector3 departEnd = orbitEnd + _moonDirection * _guideDepartDistance;
        Vector3 departControl = orbitEnd + Vector3.up * _guideOrbitRadius + moonFlat * _guideOrbitRadius;

        while (_shotElapsed < _shot4Duration)
        {
            if (_guide != null)
            {
                Vector3 position;

                if (_shotElapsed < orbitDuration)
                {
                    position = GetOrbitPoint(center, startAngle, EaseInOut(_shotElapsed / orbitDuration));
                }
                else
                {
                    float depart = EaseIn((_shotElapsed - orbitDuration) / departDuration);
                    position = QuadraticBezier(orbitEnd, departControl, departEnd, depart);
                }

                _guide.SetPosition(position);
                _guide.SetIntensity(GetMoonShotGuideIntensity());
            }

            yield return null;
        }

        DestroyGuide();
    }

    // 일반 몬스터처럼 보스의 모든 메시(몸 · 검)를 디졸브 머티리얼로 바꿔 타들어 가며 사라지게 하고, 그동안 몸 둘레에서 불씨를 날린다.
    // 다 사라지면 보스 몸에 남은 VFX 도 멈춘다. 연출이 끝까지 재생되면 사라진 채 둔다 (끊기면 Finish 가 되돌린다)
    private IEnumerator DissolveBoss()
    {
        if (_bossDissolveMaterial == null || _boss == null) yield break;

        yield return new WaitForSeconds(_bossDissolveStartTime);

        if (_boss == null) yield break;

        _bossDissolver = new BossSwordDissolver(_boss.gameObject, _bossDissolveMaterial);
        _bossDissolver.SetVisibility(1f);
        _bossEmbers = SpawnBossEmbers();
        float elapsed = 0f;

        while (elapsed < _bossDissolveDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / _bossDissolveDuration);

            // 디졸브 셰이더는 _Cutoff 가 알파 클리핑 기준이라 정확히 0 이면 다 다시 보인다. 0 보다 조금 큰 값까지만 내린다
            _bossDissolver.SetVisibility(Mathf.Max(BurnedVisibility, 1f - progress));

            // 불씨는 타는 가장자리가 가장 넓은 가운데쯤 가장 많이 날린다
            if (_bossEmbers != null)
            {
                ParticleSystem.EmissionModule emission = _bossEmbers.emission;
                emission.rateOverTimeMultiplier = _bossEmberRate * Mathf.Sin(progress * Mathf.PI);
            }

            yield return null;
        }

        StopBossEmbers();
        _bossDissolveRoutine = null;

        if (_boss == null) yield break;

        // 다 탄 보스는 그리지 않는다 (몸 · 검 렌더러를 끈다. 연출이 끝나도 다시 나타나지 않게)
        _bossDissolver.SetRenderersEnabled(false);

        foreach (ParticleSystem bossEffect in _boss.GetComponentsInChildren<ParticleSystem>())
        {
            bossEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    // 불씨를 더 뿜지 않게 하고, 날던 불씨가 다 사라진 뒤 지운다
    private void StopBossEmbers()
    {
        if (_bossEmbers == null) return;

        _bossEmbers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(_bossEmbers.gameObject, _bossEmbers.main.startLifetime.constantMax + EffectCleanupDelay);
        _bossEmbers = null;
    }

    // 쓰러진 보스 몸을 감싸는 상자 안에서 불씨를 뿜는다 (불씨 VFX 를 보스 몸 크기에 맞춘다)
    private ParticleSystem SpawnBossEmbers()
    {
        if (_bossEmberPrefab == null || _boss == null) return null;

        Bounds bodyBounds = default;
        bool hasBounds = false;

        foreach (SkinnedMeshRenderer body in _boss.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!hasBounds)
            {
                bodyBounds = body.bounds;
                hasBounds = true;
            }
            else
            {
                bodyBounds.Encapsulate(body.bounds);
            }
        }

        if (!hasBounds) return null;

        GameObject emberObject = Instantiate(_bossEmberPrefab, bodyBounds.center, Quaternion.identity);

        if (!emberObject.TryGetComponent(out ParticleSystem embers))
        {
            Destroy(emberObject);
            return null;
        }

        ParticleSystem.ShapeModule shape = embers.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.position = Vector3.zero;
        shape.rotation = Vector3.zero;
        shape.scale = bodyBounds.size;

        ParticleSystem.EmissionModule emission = embers.emission;
        emission.rateOverTimeMultiplier = 0f;

        embers.Play(true);
        return embers;
    }

    // 길잡이가 플레이어 주위를 돌며 오르는 길 위의 점 (progress 0 → 1)
    private Vector3 GetOrbitPoint(Vector3 center, float startAngle, float progress)
    {
        float angle = startAngle + _guideOrbitTurns * FullTurnDegrees * progress;
        float height = Mathf.Lerp(_guideOrbitStartHeight, _guideOrbitEndHeight, progress);

        return center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * _guideOrbitRadius + Vector3.up * height;
    }

    // 4컷 길잡이 빛 : 처음 나타날 때 밝아지고, 끝에서 사그라든다
    private float GetMoonShotGuideIntensity()
    {
        float fadeIn = Mathf.Clamp01(_shotElapsed / _guideFadeInDuration);
        float fadeOutStart = _shot4Duration * (1f - _guideFadeOutRatio);
        float fadeOutDuration = Mathf.Max(_shot4Duration - fadeOutStart, Mathf.Epsilon);
        float fadeOut = 1f - Mathf.Clamp01((_shotElapsed - fadeOutStart) / fadeOutDuration);

        return Mathf.Min(fadeIn, fadeOut);
    }

    private void BeginShot(Shot shot)
    {
        _shot = shot;
        _shotElapsed = 0f;

        switch (shot)
        {
            case Shot.SideExecution:
                PrepareSideExecutionShot();
                break;
            case Shot.BossFace:
                PrepareBossFaceShot();
                break;
            case Shot.Moon:
                PrepareMoonShot();
                break;
        }
    }

    // 2컷 카메라 : 1컷과 같은 쪽 옆에서 (화면 왼쪽 = 대역, 오른쪽 = 보스) 둘의 가운데를 본다.
    // 덤불·소품이 사이를 가리면 둘레로 돌려 가리지 않는 쪽을 고른다
    private void PrepareSideExecutionShot()
    {
        _shot2Side = FindClearExecutionSide(-Vector3.Cross(_runDirection, Vector3.up));
        _shot2Focus = GetExecutionFocus();
        _shot2FocusVelocity = Vector3.zero;
        _shot2Distance = GetExecutionCameraDistance(GetStandInDistance());
        _shot2DistanceVelocity = 0f;
    }

    // preferred 쪽부터 둘레로 돌려 가며, 대역이 달려오는 자리·처형 자리·둘이 함께 앞으로 나가 쓰러질 자리를 모두 가리지 않고 보는 쪽 (모두 가리면 preferred).
    // 카메라는 보스를 따라가므로 보스가 처음 선 자리와 쓰러질 자리 둘 다에서 본다
    private Vector3 FindClearExecutionSide(Vector3 preferred)
    {
        Vector3 boss = _bossTransform.position;
        Vector3 bossEnd = boss + _runDirection * ExecutionTravelEstimate;
        Vector3 lookUp = Vector3.up * _shot2LookHeight;

        Vector3[] targets =
        {
            GetShot2Start() + lookUp,
            boss + lookUp,
            bossEnd + lookUp
        };
        MeshRenderer[] sceneRenderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);

        foreach (float angle in ExecutionSideAngles)
        {
            Vector3 side = Quaternion.AngleAxis(angle, Vector3.up) * preferred;
            Vector3 offset = side * GetExecutionCameraDistance(Vector3.Distance(GetShot2Start(), boss)) + Vector3.up * _shot2Height;
            Vector3 atStart = boss + offset;
            Vector3 atEnd = bossEnd + side * _shot2SideDistance + Vector3.up * _shot2Height;

            if (!targets.Any(target => IsViewBlocked(atStart, target, sceneRenderers) || IsViewBlocked(atEnd, target, sceneRenderers))) return side;
        }

        return preferred;
    }

    // from → to 사이를 지형·환경 콜라이더나 (콜라이더 없는 덤불·소품의) 메시 범위가 가리는지. 보스·대역·플레이어 자신은 빼고 본다
    private bool IsViewBlocked(Vector3 from, Vector3 to, MeshRenderer[] sceneRenderers)
    {
        if (Physics.Linecast(from, to, ViewBlockMask, QueryTriggerInteraction.Ignore)) return true;

        var ray = new Ray(from, to - from);
        float length = Vector3.Distance(from, to);

        foreach (MeshRenderer sceneRenderer in sceneRenderers)
        {
            if (sceneRenderer == null || !sceneRenderer.enabled || !sceneRenderer.gameObject.activeInHierarchy) continue;
            if (IsCinematicActor(sceneRenderer.transform)) continue;

            // 건물·바닥처럼 아주 큰 메시는 범위 상자가 시야를 다 덮어 버려 빼고 본다
            Bounds bounds = sceneRenderer.bounds;

            if (bounds.size.sqrMagnitude > MaxViewBlockerSize * MaxViewBlockerSize) continue;

            if (bounds.IntersectRay(ray, out float distance) && distance < length) return true;
        }

        return false;
    }

    private bool IsCinematicActor(Transform target)
    {
        return target.IsChildOf(_bossTransform)
            || (_player != null && target.IsChildOf(_player))
            || (_standIn != null && target.IsChildOf(_standIn.transform));
    }

    // 화면 가운데에 둘 보스(엉덩이) 아래 바닥 자리
    private Vector3 GetExecutionFocus()
    {
        Vector3 focus = GetBonePosition(HumanBodyBones.Hips, FallbackHipsHeight);
        focus.y = _bossTransform.position.y;
        return focus;
    }

    // 2컷 카메라 : 보스를 화면 가운데에 두고 부드럽게 따라가며 천천히 다가간다. 달려오는 대역도 화면 안에 들도록 필요하면 물러난다
    private void UpdateSideExecutionCamera()
    {
        _shot2Focus = Vector3.SmoothDamp(_shot2Focus, GetExecutionFocus(), ref _shot2FocusVelocity, _shot2FollowSmoothTime);

        float push = _shot2Push * SmoothStep01(_shotElapsed / Mathf.Max(_shot2Duration, Mathf.Epsilon));
        float targetDistance = GetExecutionCameraDistance(GetStandInDistance()) - push;
        _shot2Distance = Mathf.SmoothDamp(_shot2Distance, targetDistance, ref _shot2DistanceVelocity, _shot2FollowSmoothTime);

        Vector3 lookAt = _shot2Focus + Vector3.up * _shot2LookHeight;
        Vector3 position = _shot2Focus + _shot2Side * _shot2Distance + Vector3.up * _shot2Height;

        _camera.Set(position, lookAt, _shot2Fov);
    }

    // 보스(엉덩이)와 대역 사이 수평 거리
    private float GetStandInDistance()
    {
        if (_standIn == null) return 0f;

        Vector3 boss = GetBonePosition(HumanBodyBones.Hips, FallbackHipsHeight);
        return Vector3.ProjectOnPlane(boss - _standIn.transform.position, Vector3.up).magnitude;
    }

    // 보스를 가운데 둔 채, standInDistance 만큼 떨어진 대역이 여유를 두고 화면 가로에 들어오는 카메라 거리 (기본 거리보다 가깝지 않게)
    private float GetExecutionCameraDistance(float standInDistance)
    {
        float aspect = (Screen.height > 0) ? (float)Screen.width / Screen.height : DefaultAspect;
        float halfFov = Mathf.Atan(Mathf.Tan(_shot2Fov * 0.5f * Mathf.Deg2Rad) * aspect);
        float fitDistance = (standInDistance + ExecutionFrameMargin) / Mathf.Tan(halfFov);

        return Mathf.Max(_shot2SideDistance, fitDistance);
    }

    // 3컷 카메라 : 얼굴을 가운데 두고, 얼굴 → 엉덩이(몸) 방향이 화면 왼쪽 위로 가도록 얼굴 위에서 비스듬히 내려다본다
    private void PrepareBossFaceShot()
    {
        Vector3 head = GetBonePosition(HumanBodyBones.Head, FallbackHeadHeight);
        Vector3 hips = GetBonePosition(HumanBodyBones.Hips, FallbackHipsHeight);
        Vector3 body = Flatten(hips - head);

        if (body.sqrMagnitude <= Mathf.Epsilon)
            body = Flatten(_bossTransform.forward);

        // 내려다보는 카메라의 화면 위쪽 = 카메라가 향한 수평 방향. 그 방향에서 몸 쪽을 왼쪽으로 돌려 둔다
        Vector3 heading = Quaternion.Euler(0f, _shot3BodyScreenAngle, 0f) * body;

        _shotLookAt = head;
        _shotCameraStart = head - heading * _shot3Distance + Vector3.up * _shot3Height;
        _shotRotation = Quaternion.LookRotation(_shotLookAt - _shotCameraStart);
    }

    // 4컷 카메라 : 플레이어 등 뒤 낮은 곳에서 달 쪽을 보되, 달이 화면 가운데보다 위에 오게 고개를 조금 숙인다
    private void PrepareMoonShot()
    {
        Vector3 moonFlat = Flatten(_moonDirection);

        if (moonFlat.sqrMagnitude <= Mathf.Epsilon)
            moonFlat = _runDirection;

        var right = Vector3.Cross(Vector3.up, moonFlat);
        Vector3 forward = Quaternion.AngleAxis(_moonScreenRaise, right) * _moonDirection;

        _shotCameraStart = _standIn.transform.position - moonFlat * _shot4Distance + Vector3.up * _shot4Height;
        _shotRotation = Quaternion.LookRotation(forward);
    }

    private void UpdateCamera()
    {
        if (_camera == null) return;

        _shotElapsed += Time.deltaTime;

        switch (_shot)
        {
            case Shot.Side:
                UpdateSideCamera();
                break;
            case Shot.SideExecution:
                UpdateSideExecutionCamera();
                break;
            case Shot.BossFace:
                _camera.Set(PushTowards(_shotCameraStart, _shotLookAt, _shot3Push, _shot3Duration), _shotLookAt, _shot3Fov);
                break;
            case Shot.Moon:
                _camera.SetRotation(_shotCameraStart, _shotRotation, _shot4Fov);
                break;
        }
    }

    // 1컷 카메라 : 달리는 방향이 화면 오른쪽이 되도록 옆에 서서 대역을 따라간다
    private void UpdateSideCamera()
    {
        Vector3 standIn = _standIn.transform.position;
        var forward = Vector3.Cross(_runDirection, Vector3.up);
        Vector3 position = standIn - forward * _shot1Distance + Vector3.up * _shot1Height;
        Vector3 lookAt = standIn + _runDirection * _shot1LookAhead + Vector3.up * _shot1LookHeight;

        _camera.Set(position, lookAt, _shot1Fov);
    }

    // 컷 동안 start 에서 lookAt 쪽으로 push 만큼 천천히 다가간다
    private Vector3 PushTowards(Vector3 start, Vector3 lookAt, float push, float duration)
    {
        float t = SmoothStep01(_shotElapsed / Mathf.Max(duration, Mathf.Epsilon));
        return start + (lookAt - start).normalized * (push * t);
    }

    // 2컷이 시작할 때 대역이 서 있는 자리 (처형 자리에서 달려오는 방향 뒤로 더 떨어진 곳)
    private Vector3 GetShot2Start()
    {
        return SnapToGround(GetExecutionPoint() - _runDirection * _shot2RunDistance);
    }

    // 처형을 시작할 때 대역이 서는 자리 (보스 루트 + 처형 루트 방향 기준 오프셋)
    private Vector3 GetExecutionPoint()
    {
        Vector3 offset = GetExecutionRootRotation() * new Vector3(_executionOffset.x, 0f, _executionOffset.y);
        return SnapToGround(_bossTransform.position + offset);
    }

    // 처형 자리가 보스에서 달려오는 방향 뒤로 떨어진 거리
    private float GetExecutionDistance()
    {
        return Mathf.Max(0f, Vector3.Dot(_bossTransform.position - GetExecutionPoint(), _runDirection));
    }

    // speed 를 주지 않으면 정해 둔 달리기 속도(_runSpeed)로 달린다
    private void StartRun(Vector3 target, bool standOnArrive, float speed = -1f)
    {
        _runTarget = target;
        _isRunning = true;
        _standOnArrive = standOnArrive;
        _currentRunSpeed = (speed > 0f) ? speed : _runSpeed;
        _standInAnimator.applyRootMotion = false;

        if (_standInClips.CurrentIndex != RunClip)
            _standInClips.Play(RunClip, _runBlendDuration, true);
    }

    // 대역을 달려가는 자리 쪽으로 돌리고 달리기 속도로 옮긴다. 닿으면 멈춘다
    private void UpdateRun()
    {
        if (!_isRunning || _standIn == null) return;

        Transform standIn = _standIn.transform;
        Vector3 toTarget = _runTarget - standIn.position;
        toTarget.y = 0f;

        float distance = toTarget.magnitude;

        if (distance <= ArriveDistance)
        {
            _isRunning = false;

            if (_standOnArrive)
                _standInClips.Play(StandClip, _standBlendDuration, true);

            return;
        }

        Vector3 direction = toTarget / distance;
        standIn.rotation = Quaternion.LookRotation(direction);
        standIn.position += direction * Mathf.Min(_currentRunSpeed * Time.deltaTime, distance);
    }

    // 두 처형 클립은 같은 루트(자리·방향)를 함께 쓰도록 만들어졌다 : 대역은 보스 등 뒤 처형 자리에서, 보스는 제자리에서
    // 같은 루트 방향으로 두 클립을 함께 처음부터 재생한다. 달려온 대역이 처형 자리와 조금 어긋나 있을 수 있어,
    // 클립을 섞는 동안 처형 자리·방향으로 천천히 맞춘다 (순간 이동하지 않게)
    private void StartExecution(Vector3 executionPoint)
    {
        _isRunning = false;

        Transform standIn = _standIn.transform;
        Quaternion executionRotation = GetExecutionRootRotation();
        _alignOffset = executionPoint - standIn.position;
        _alignOffset.y = 0f;
        _alignYaw = Mathf.DeltaAngle(standIn.eulerAngles.y, executionRotation.eulerAngles.y);
        _alignDuration = Mathf.Max(_executionBlendDuration, Mathf.Epsilon);
        _alignElapsed = 0f;
        _isMounting = true;
        _mountElapsed = 0f;
        _mountLift = 0f;
        _mountSizeRatio = MeasureMountSizeRatio();

        _standInAnimator.applyRootMotion = _executionPlayerRootMotion;
        _standInClips.Play(ExecutionClip, _executionBlendDuration, false);

        // 달리기에서 처형으로 섞이는 동안 달리기 클립의 발소리가 처형 소리 사이에 끼지 않게 이벤트를 끈다
        _standInAnimator.fireEvents = false;

        if (_bossAnimator == null || _bossTargetClip == null) return;

        // 처형당하기 클립의 첫 자세는 몸이 루트보다 오른쪽을 보므로, 루트를 돌려도 등을 보이고 선 몸 방향은 그대로다
        _bossTransform.rotation = executionRotation;
        _bossAnimator.applyRootMotion = _executionBossRootMotion;

        // 숨겨 둔 진짜 플레이어 자리에 처형당하는 동작이 막히지 않게 한다
        if (_boss.TryGetComponent(out BossMove bossMove))
            bossMove.SetPlayerDistanceKept(false);

        if (_bossClips == null)
            _bossClips = new BossCinematicClipPlayer(_bossAnimator, BossGraphName, new[] { _bossTargetClip });

        _bossClips.Play(BossTargetClip, 0f, false, _bossTargetHoldTime);
    }

    // 두 처형 클립이 함께 쓰는 루트 방향 (몸이 달려오는 방향을 보도록 돌린 방향)
    private Quaternion GetExecutionRootRotation()
    {
        return Quaternion.LookRotation(_runDirection) * Quaternion.Euler(0f, _executionRootYaw, 0f);
    }

    // StartExecution 이 정한 어긋남을 섞는 시간 동안 나눠서 옮긴다 (루트 모션 위에 더한다)
    private void UpdateAlign()
    {
        if (_standIn == null || _alignElapsed >= _alignDuration) return;

        float before = SmoothStep01(_alignElapsed / _alignDuration);
        _alignElapsed += Time.deltaTime;
        float step = SmoothStep01(_alignElapsed / _alignDuration) - before;

        Transform standIn = _standIn.transform;
        standIn.position += _alignOffset * step;
        standIn.rotation = Quaternion.Euler(0f, _alignYaw * step, 0f) * standIn.rotation;
    }

    // 처형 중 뛰어오른 대역을 보스 등 위(엉덩이 ~ 머리 사이)로 붙인다. 붙이는 세기가 1 이 된 뒤로는 보스가 앞으로 밀려나도 함께 움직인다.
    // 루트 모션·어긋남 맞추기가 끝난 뒤 수평 자리만 고친다 (높이는 KeepStandInOnGround 가 맞춘다)
    private void UpdateMount()
    {
        if (!_isMounting || _standIn == null || _standInAnimator == null || !_standInAnimator.isHuman) return;

        _mountElapsed += Time.deltaTime;
        float weight = SmoothStep01((_mountElapsed - _mountStartTime) / _mountBlendDuration);

        // 뛰어오르는 동안 (처형 시작 ~ 다 붙을 때까지) 보스 목 높이에 맞춰 서서히 띄운다 (KeepStandInOnGround 가 높이에 더한다)
        float liftWeight = SmoothStep01(_mountElapsed / Mathf.Max(_mountStartTime + _mountBlendDuration, Mathf.Epsilon));
        _mountLift = GetMountLift() * liftWeight;

        if (weight <= 0f) return;

        Transform standInHips = _standInAnimator.GetBoneTransform(HumanBodyBones.Hips);

        if (standInHips == null) return;

        Vector3 bossHips = GetBonePosition(HumanBodyBones.Hips, FallbackHipsHeight);
        Vector3 bossHead = GetBonePosition(HumanBodyBones.Head, FallbackHeadHeight);

        // 대역 몸이 보스 발 쪽을 보게 돌린다 (엉덩이를 축으로). 다리가 보스 머리 쪽에 오고, 앞으로 내리꽂는 칼이 보스 등 위쪽 (심장)에 꽂힌다
        if (_mountFacesBossFeet)
        {
            Vector3 facing = Flatten(_standInAnimator.bodyRotation * Vector3.forward);

            // 그대로 발 쪽을 보면 보스 오른쪽 가슴에 꽂힌다. 몸을 _mountYawOffset 만큼 더 돌려 (음수 = 왼쪽) 왼쪽 가슴 (심장)에 꽂히게 한다
            Vector3 towardFeet = Quaternion.AngleAxis(_mountYawOffset, Vector3.up) * Flatten(bossHips - bossHead);

            if (facing.sqrMagnitude > Mathf.Epsilon && towardFeet.sqrMagnitude > Mathf.Epsilon)
                _standIn.transform.RotateAround(standInHips.position, Vector3.up, Vector3.SignedAngle(facing, towardFeet, Vector3.up) * weight);
        }

        // 1 을 넘으면 머리보다 더 나간 자리다 (엉덩이 → 머리 방향으로 늘린다).
        // 보스 오른쪽 위팔 → 왼쪽 위팔 쪽으로 옮길 수도 있다 (_mountHeartSide). 어깨 뼈는 휴머노이드에서 선택 뼈라 빠져 있을 수 있어 위팔을 쓴다
        Vector3 shoulders = GetBonePosition(HumanBodyBones.LeftUpperArm, FallbackHipsHeight) - GetBonePosition(HumanBodyBones.RightUpperArm, FallbackHipsHeight);
        Vector3 target = Vector3.LerpUnclamped(bossHips, bossHead, _mountSpineBlend) + shoulders * _mountHeartSide;
        Vector3 error = target - standInHips.position;
        error.y = 0f;

        _standIn.transform.position += error * weight;
    }

    private void PlayImpact()
    {
        if (_camera != null)
            _camera.Shake(_impactShakeAmplitude, _impactShakeDuration);

        BossSound.Play(_executionImpactCue, GetBonePosition(HumanBodyBones.Chest, FallbackHipsHeight));
    }

    // 보스의 영혼(얼굴 VFX)이 꺼진다 : 새 불꽃을 더 내지 않고, 마지막으로 한 번 부풀었다가 점점 잦게 깜빡이며 오그라들어 사라진다
    private IEnumerator ExtinguishSoul()
    {
        GameObject soul = _boss.FaceEffect;

        if (soul == null || !soul.activeInHierarchy) yield break;

        Transform soulTransform = soul.transform;
        Vector3 baseScale = soulTransform.localScale;
        ParticleSystemRenderer[] renderers = soul.GetComponentsInChildren<ParticleSystemRenderer>();
        Light[] lights = soul.GetComponentsInChildren<Light>();
        float[] baseIntensities = lights.Select(light => light.intensity).ToArray();

        foreach (ParticleSystem particle in soul.GetComponentsInChildren<ParticleSystem>())
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        float elapsed = 0f;

        while (elapsed < _soulFadeDuration && soul != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _soulFadeDuration);

            // 앞쪽에 한 번 부풀고, 뒤쪽은 오그라든다
            float swell = (t < SoulSwellRatio) ? Mathf.Sin(t / SoulSwellRatio * Mathf.PI) * SoulSwellAmount : 0f;
            float shrink = 1f - SmoothStep01((t - SoulSwellRatio) / (1f - SoulSwellRatio));
            soulTransform.localScale = baseScale * Mathf.Max(SoulMinScale, shrink + swell);

            // 뒤로 갈수록 꺼져 있는 시간이 길어지는 깜빡임
            bool isVisible = t < SoulFlickerStart || Mathf.Repeat(elapsed * SoulFlickerRate, 1f) > (t - SoulFlickerStart) / (1f - SoulFlickerStart);
            SetRenderersEnabled(renderers, isVisible);

            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                    lights[i].intensity = isVisible ? baseIntensities[i] * (shrink + swell) : 0f;
            }

            yield return null;
        }

        if (soul == null) yield break;

        soul.SetActive(false);
        soulTransform.localScale = baseScale;
        SetRenderersEnabled(renderers, true);

        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null)
                lights[i].intensity = baseIntensities[i];
        }
    }

    private static void SetRenderersEnabled(ParticleSystemRenderer[] renderers, bool isEnabled)
    {
        foreach (ParticleSystemRenderer particleRenderer in renderers)
        {
            if (particleRenderer != null)
                particleRenderer.enabled = isEnabled;
        }
    }

    // 머리에서 목 반대쪽(정수리 쪽)으로 옮긴 자리. 쓰러져 있어도 몸이 아니라 머리 끝에서 빠져나오게 한다
    private Vector3 GetHeadTop(Vector3 head)
    {
        Transform neck = (_bossAnimator != null && _bossAnimator.isHuman) ? _bossAnimator.GetBoneTransform(HumanBodyBones.Neck) : null;
        Vector3 crown = (neck != null) ? head - neck.position : Vector3.up;

        return head + crown.normalized * _guideEmergeHeadOffset;
    }

    private void SpawnGuide(Vector3 position)
    {
        _guide = GuideLight.Create(_guidePrefab, position);

        if (_guide != null)
            BossSound.Play(_guideAppearCue, position);
    }

    private void DestroyGuide()
    {
        if (_guide == null) return;

        _guide.Destroy();
        _guide = null;
    }

    // 달 방향 : 정해 둔 달 자리 → 하늘 머티리얼의 달 방향 → 해 반대 방향 → 달리던 방향 위쪽 순으로 찾는다
    private Vector3 FindMoonDirection(Vector3 from)
    {
        if (_moonPoint != null)
        {
            Vector3 toMoon = _moonPoint.position - from;

            if (toMoon.sqrMagnitude > Mathf.Epsilon) return toMoon.normalized;
        }

        Material sky = RenderSettings.skybox;

        if (sky != null && sky.HasProperty(MoonDirId))
        {
            Vector3 skyMoon = sky.GetVector(MoonDirId);

            if (skyMoon.sqrMagnitude > Mathf.Epsilon) return skyMoon.normalized;
        }

        if (RenderSettings.sun != null) return -RenderSettings.sun.transform.forward;

        return (_runDirection + Vector3.up).normalized;
    }

    // 플레이어 조작을 막는다. 플레이어나 모델이 없으면 false
    private bool LockPlayer()
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();

        if (player == null) return false;

        _player = player.transform;
        _playerMovement = player.GetComponent<PlayerMovement>();
        _playerSound = player.GetComponent<PlayerSound>();
        _playerModel = player.GetComponentInChildren<Animator>();

        if (_playerModel == null) return false;

        _playerActions = InputSystem.actions != null ? InputSystem.actions.FindActionMap(PlayerActionMapName) : null;

        if (_playerActions != null)
            _playerActions.Disable();

        return true;
    }

    // 진짜 플레이어를 숨긴다. 켜져 있던 렌더러만 기억했다가 UnlockPlayer 에서 되돌린다
    private void HidePlayer()
    {
        _playerRenderers = _player.GetComponentsInChildren<Renderer>(true);
        _playerRendererStates = new bool[_playerRenderers.Length];

        for (int i = 0; i < _playerRenderers.Length; i++)
        {
            _playerRendererStates[i] = _playerRenderers[i].enabled;
            _playerRenderers[i].enabled = false;
        }

        // 숨긴 플레이어는 발소리 · 무기 소리를 내지 않는다 (소리는 대역이 낸다)
        if (_playerModel != null && !_isPlayerModelMuted)
        {
            _playerModelFiredEvents = _playerModel.fireEvents;
            _playerModel.fireEvents = false;
            _isPlayerModelMuted = true;
        }
    }

    // 플레이어 모델을 복제해 대역으로 쓴다. 비활성 부모 아래에서 복제해 스크립트의 Awake 가 돌기 전에 떼어 낸다
    private void CreateStandIn(Vector3 position, Quaternion rotation)
    {
        var holder = new GameObject(StandInName + "Holder");
        holder.SetActive(false);

        GameObject copy = Instantiate(_playerModel.gameObject, holder.transform);
        copy.name = StandInName;

        foreach (MonoBehaviour behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            DestroyImmediate(behaviour);
        }

        // 무기 판정 콜라이더가 보스나 소품에 닿지 않게 끈다
        foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false;
        }

        // 스킨 메시의 경계 상자는 기본 자세 기준이라, 보스 위에 웅크리는 처형 동작처럼 다리가 경계 밖으로 나가면
        // 몸 가운데가 화면 밖인 가까운 컷에서 다리 메시가 통째로 잘려(컬링) 보이지 않는다. 매 프레임 실제 자세로 경계를 다시 잰다
        foreach (SkinnedMeshRenderer skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skin.updateWhenOffscreen = true;
        }

        copy.transform.SetParent(null, false);
        copy.transform.SetPositionAndRotation(position, rotation);
        copy.transform.localScale = _playerModel.transform.lossyScale;
        Destroy(holder);

        _leftBlade = FindChild(copy.transform, LeftBladeName);
        _rightBlade = FindChild(copy.transform, RightBladeName);
        _rightDualBlade = FindChild(copy.transform, RightDualBladeName);
        _bladeTrails = FindParticles(copy.transform, BladeTrailName);
        _bladeAuras = FindParticles(copy.transform, BladeAuraName);

        copy.SetActive(true);

        // 진짜 플레이어가 쌍검 상태였더라도 연출의 쌍검 전환에서 다시 켠다
        foreach (ParticleSystem particle in _bladeTrails.Concat(_bladeAuras))
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        _standIn = copy;
        _standInAnimator = copy.GetComponent<Animator>();
        _standInAnimator.runtimeAnimatorController = null;
        _standInAnimator.applyRootMotion = false;

        // 플레이어 클립의 발소리 · 검 뽑기 이벤트는 대역용 받는 스크립트로 받아, 진짜 플레이어의 PlayerSound 로 인게임과 같은 소리를 낸다.
        // 달리기 클립의 발소리는 달리기 발소리로 낸다. 플레이어 효과음이 없으면 이벤트를 끈다
        if (_playerSound != null)
        {
            BossCinematicStandInEvents events = copy.AddComponent<BossCinematicStandInEvents>();
            events.Stepped += clipWeight => _playerSound.PlayFootstep(true, clipWeight);
            events.WeaponDrawn += _playerSound.PlayWeaponDraw;
        }

        _standInAnimator.fireEvents = _playerSound != null;

        _standInClips = new BossCinematicClipPlayer(
            _standInAnimator,
            StandInName,
            new[] { _weaponSwitchClip, _runClip, _executionClip, _standClip }
        );
    }

    // root 아래에서 이름이 같은 VFX 의 맨 위 파티클들
    private static ParticleSystem[] FindParticles(Transform root, string effectName)
    {
        return root.GetComponentsInChildren<ParticleSystem>(true)
            .Where(particle => particle.name == effectName)
            .ToArray();
    }

    private void ShowRightDualBlade()
    {
        SetActive(_rightBlade, false);
        SetActive(_rightDualBlade, true);
    }

    private static void SetActive(GameObject target, bool isActive)
    {
        if (target != null && target.activeSelf != isActive)
            target.SetActive(isActive);
    }

    private static GameObject FindChild(Transform root, string childName)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName) return child.gameObject;
        }

        return null;
    }

    private void KeepStandInOnGround()
    {
        if (_standIn == null) return;

        Transform standIn = _standIn.transform;
        standIn.position = SnapToGround(standIn.position) + Vector3.up * (_isMounting ? _mountLift : 0f);
    }

    // 처형 클립은 플레이어와 같은 크기의 상대를 덮치도록 만들어져, 큰 보스에게 그대로 쓰면 다리로 목을 조여야 할 때 허리쯤에 매달린다.
    // 보스 목 높이(땅 위)에서 같은 크기의 상대였다면의 목 높이를 뺀 만큼 대역을 띄운다. 보스가 쓰러질수록 목이 낮아져 저절로 줄어든다
    private float GetMountLift()
    {
        if (_mountSizeRatio <= 1f) return 0f;

        Vector3 neck = GetBonePosition(HumanBodyBones.Neck, FallbackHeadHeight);
        float neckHeight = Mathf.Max(0f, neck.y - SnapToGround(neck).y);
        return neckHeight * (1f - 1f / _mountSizeRatio);
    }

    // 보스가 대역보다 몇 배 큰지 : 처형을 시작할 때 (둘 다 서 있을 때) 땅에서 머리까지 높이로 잰다.
    // 아바타 크기 값(humanScale)은 모델 크기와 맞지 않을 수 있어 실제 뼈 높이를 쓴다
    private float MeasureMountSizeRatio()
    {
        if (_standInAnimator == null || !_standInAnimator.isHuman) return 1f;

        Transform standInHead = _standInAnimator.GetBoneTransform(HumanBodyBones.Head);

        if (standInHead == null) return 1f;

        Vector3 bossHead = GetBonePosition(HumanBodyBones.Head, FallbackHeadHeight);
        float bossHeight = bossHead.y - SnapToGround(bossHead).y;
        float standInHeight = standInHead.position.y - SnapToGround(standInHead.position).y;

        return (standInHeight > MinStandInHeadHeight) ? Mathf.Max(1f, bossHeight / standInHeight) : 1f;
    }

    // 암전 동안 : 대역을 없애고 진짜 플레이어를 대역 자리에 다시 보이게 하고, 연출 카메라·레터박스를 걷는다 (검은 화면은 남긴다)
    private void RestoreGameplay()
    {
        _shot = Shot.None;
        DestroyGuide();

        Vector3 position = (_standIn != null) ? _standIn.transform.position : Vector3.zero;
        Quaternion rotation = (_standIn != null) ? _standIn.transform.rotation : Quaternion.identity;
        bool hasStandIn = _standIn != null;

        DestroyStandIn();

        if (hasStandIn && _playerMovement != null)
            _playerMovement.Teleport(position, rotation);

        UnlockPlayer();

        if (_camera != null)
        {
            _camera.Destroy();
            _camera = null;
        }

        if (_screen != null)
        {
            _screen.SetLetterbox(0f);
            _screen.RestoreHud();
        }
    }

    // 연출 매니저가 건너뛰면 남은 컷을 멈추고, 플레이어를 돌려준 뒤 보스를 다 타서 사라진 모습으로 맞추고 끝낸다
    private void Skip()
    {
        if (!_isPlaying) return;

        StopAllCoroutines();
        _routine = null;
        _bossDissolveRoutine = null;
        FadeOutCinematicSounds();

        RestoreGameplay();
        BurnAwayBossNow();
        Finish(true);
    }

    // 끝까지 재생했을 때처럼 다 탄 보스를 그리지 않는다 (몸 · 검 렌더러를 끄고, 영혼 · 기운 등 보스에 붙은 VFX 를 멈춘다)
    private void BurnAwayBossNow()
    {
        if (_boss == null) return;

        if (_boss.FaceEffect != null)
            _boss.FaceEffect.SetActive(false);

        foreach (Renderer bossRenderer in _boss.GetComponentsInChildren<Renderer>())
            bossRenderer.enabled = false;

        foreach (ParticleSystem bossEffect in _boss.GetComponentsInChildren<ParticleSystem>())
            bossEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // 연출을 끝낸다 : 남아 있는 것을 모두 되돌린다. isCompleted 면 끝까지 재생한 것이라 Finished 를 알린다
    private void Finish(bool isCompleted)
    {
        _isPlaying = false;
        _isRunning = false;
        _isMounting = false;
        _shot = Shot.None;

        DestroyGuide();
        DestroyStandIn();
        UnlockPlayer();

        if (_camera != null)
        {
            _camera.Destroy();
            _camera = null;
        }

        if (_screen != null)
        {
            _screen.Destroy();
            _screen = null;
        }

        // 끝까지 재생했으면 타들어 사라진 보스를 그대로 두고, 도중에 끊겼으면 원래 머티리얼로 되돌린다
        if (_bossDissolveRoutine != null)
        {
            StopCoroutine(_bossDissolveRoutine);
            _bossDissolveRoutine = null;
        }

        StopBossEmbers();

        if (_bossDissolver != null)
        {
            if (!isCompleted)
                _bossDissolver.Restore();

            _bossDissolver = null;
        }

        CompleteRequest();

        if (isCompleted)
            Finished?.Invoke();
    }

    // 연출 매니저에 끝났다고 알린 뒤, 보스 사망을 다른 시스템에 알린다.
    // 연출이 다 끝난 뒤에야 알려, 클리어 연출·엔딩 화면이 그 뒤에 뜨게 한다
    private void CompleteRequest()
    {
        BossCinematicRequest request = _request;
        _request = null;
        request?.Complete();

        if (_boss != null)
            _boss.ReleaseDeathNotice();
    }

    // 대역을 잠깐 숨기거나 다시 보이게 한다. 애니메이션 · 검 기운은 그대로 돌게 두고 렌더러만 끈다 (켜져 있던 것만 기억했다가 다시 켠다)
    private void SetStandInVisible(bool isVisible)
    {
        if (_standIn == null) return;

        if (!isVisible)
        {
            if (_standInRenderers != null) return;

            _standInRenderers = _standIn.GetComponentsInChildren<Renderer>();
            _standInRendererStates = new bool[_standInRenderers.Length];

            for (int i = 0; i < _standInRenderers.Length; i++)
            {
                _standInRendererStates[i] = _standInRenderers[i].enabled;
                _standInRenderers[i].enabled = false;
            }

            return;
        }

        if (_standInRenderers == null) return;

        for (int i = 0; i < _standInRenderers.Length; i++)
        {
            if (_standInRenderers[i] != null)
                _standInRenderers[i].enabled = _standInRendererStates[i];
        }

        _standInRenderers = null;
        _standInRendererStates = null;
    }

    private void DestroyStandIn()
    {
        if (_standInClips != null)
        {
            _standInClips.Destroy();
            _standInClips = null;
        }

        if (_standIn != null)
            Destroy(_standIn);

        _standIn = null;
        _standInAnimator = null;
        _standInRenderers = null;
        _standInRendererStates = null;
        _leftBlade = null;
        _rightBlade = null;
        _rightDualBlade = null;
        _bladeTrails = null;
        _bladeAuras = null;

        if (_switchCharge != null)
            Destroy(_switchCharge);

        _switchCharge = null;
    }

    private void UnlockPlayer()
    {
        if (_isPlayerModelMuted && _playerModel != null)
            _playerModel.fireEvents = _playerModelFiredEvents;

        _isPlayerModelMuted = false;

        if (_playerRenderers != null)
        {
            for (int i = 0; i < _playerRenderers.Length; i++)
            {
                if (_playerRenderers[i] != null)
                    _playerRenderers[i].enabled = _playerRendererStates[i];
            }

            _playerRenderers = null;
            _playerRendererStates = null;
        }

        if (_playerActions != null)
        {
            _playerActions.Enable();
            _playerActions = null;
        }
    }

    private Vector3 GetBonePosition(HumanBodyBones bone, float fallbackHeight)
    {
        Transform boneTransform = (_bossAnimator != null && _bossAnimator.isHuman) ? _bossAnimator.GetBoneTransform(bone) : null;

        return (boneTransform != null) ? boneTransform.position : _bossTransform.position + Vector3.up * fallbackHeight;
    }

    private static Vector3 SnapToGround(Vector3 position)
    {
        var ray = new Ray(position + Vector3.up * GroundRayStartHeight, Vector3.down);

        if (Physics.Raycast(ray, out RaycastHit hit, GroundRayDistance, GroundMask, QueryTriggerInteraction.Ignore))
            position.y = hit.point.y;

        return position;
    }

    // 화면 전체 검은색을 from → to 로 duration 초 동안 바꾼다
    private IEnumerator Fade(float from, float to, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            if (_screen != null)
                _screen.SetFade(Mathf.Lerp(from, to, SmoothStep01(elapsed / duration)));

            yield return null;
        }

        if (_screen != null)
            _screen.SetFade(to);
    }

    private static Vector3 QuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    private static Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }

    private static float SmoothStep01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    private static float EaseInOut(float t)
    {
        return SmoothStep01(t);
    }

    private static float EaseIn(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t;
    }

    // 길잡이(영혼) 빛. 길 안내 빛무리 프리팹을 복제하고 안내 스크립트(LightSwarm)는 떼어 낸 뒤, 위치와 빛 세기만 직접 정한다
    private sealed class GuideLight
    {
        private const string ObjectName = "BossDeathGuide";

        private readonly GameObject _root;
        private readonly ParticleSystem[] _particles;
        private readonly float[] _baseRates;
        private readonly Light[] _lights;
        private readonly float[] _baseIntensities;

        private GuideLight(GameObject root)
        {
            _root = root;
            _particles = root.GetComponentsInChildren<ParticleSystem>(true);
            _baseRates = new float[_particles.Length];

            for (int i = 0; i < _particles.Length; i++)
            {
                _baseRates[i] = _particles[i].emission.rateOverTimeMultiplier;
                _particles[i].Clear(true);
                _particles[i].Play(true);
            }

            _lights = root.GetComponentsInChildren<Light>(true);
            _baseIntensities = new float[_lights.Length];

            for (int i = 0; i < _lights.Length; i++)
            {
                _baseIntensities[i] = _lights[i].intensity;
            }

            SetIntensity(0f);
        }

        public static GuideLight Create(GameObject prefab, Vector3 position)
        {
            if (prefab == null) return null;

            var holder = new GameObject(ObjectName + "Holder");
            holder.SetActive(false);

            GameObject copy = UnityEngine.Object.Instantiate(prefab, holder.transform);
            copy.name = ObjectName;

            // 빛무리 스크립트는 Awake 에서 스스로 숨고 길(GuideRoute)을 따라 날기 때문에, 돌기 전에 떼어 낸다
            foreach (LightSwarm swarm in copy.GetComponentsInChildren<LightSwarm>(true))
            {
                UnityEngine.Object.DestroyImmediate(swarm);
            }

            copy.transform.SetParent(null, false);
            copy.transform.position = position;
            UnityEngine.Object.Destroy(holder);
            copy.SetActive(true);

            return new GuideLight(copy);
        }

        public void SetPosition(Vector3 position)
        {
            if (_root != null)
                _root.transform.position = position;
        }

        // 파티클 방출량과 불빛 세기를 함께 조절한다 (0 ~ 1)
        public void SetIntensity(float intensity)
        {
            for (int i = 0; i < _particles.Length; i++)
            {
                if (_particles[i] == null) continue;

                ParticleSystem.EmissionModule emission = _particles[i].emission;
                emission.rateOverTimeMultiplier = _baseRates[i] * intensity;
            }

            for (int i = 0; i < _lights.Length; i++)
            {
                if (_lights[i] == null) continue;

                _lights[i].intensity = _baseIntensities[i] * intensity;
                _lights[i].enabled = intensity > 0f;
            }
        }

        public void Destroy()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
        }
    }
}
