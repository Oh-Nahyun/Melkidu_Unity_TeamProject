using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 보스 패턴 9 : 플레이어 스킬 모방 (2페이즈 전용)
// 플레이어가 지금 든 무기의 스킬을 같은 애니메이션·같은 수치·같은 연출로 따라 쓴다.
// - 한손검 스킬 : 360도 회전 베기 → 도약 내려찍기 (PlayerSkill 과 같은 클립·판정, 클립의 애니메이션 이벤트로 타격)
// - 쌍검 스킬 : 플레이어 둘레 분신 자리로 4번 돌진하며 베고, 제자리로 돌아오는 복귀 돌진이 플레이어에 닿는 순간 벤 대상을 한꺼번에 절단 (공격 5번, PlayerDualBladeSkill 과 같은 경로·타이밍).
//   분신 자리는 플레이어 쌍검 스킬이 보스·엘리트를 노릴 때처럼 대상(플레이어) 둘레 오각별 꼭짓점이다.
//   오각별 선은 대상 옆을 멀리 비켜 가므로, 돌진마다 시작 순간의 플레이어 옆 _dashPassDistance 거리를 스치도록 경로를 휜다 (복귀 돌진 포함, 몸을 뚫지 않게).
//   분신은 보스 모습 그대로 세우고, 보스가 닿으면 플레이어 분신처럼 몸 모양대로 타 없어진다 (BossCloneVfx).
//   분신이 나타나면 플레이어 카메라가 부드럽게 보스 쪽으로 돌며 뒤로 빠지고(패턴용 카메라), 보스가 시작 위치로 다 돌아올 때까지 보스를 비추며 몸도 그쪽으로 돌린다.
//   스킬 시작은 패턴 8 처럼 몸의 붉은 기운과 양손 칼의 빨간 연기로 알린다. 돌진은 기본적으로 패링할 수 없고,
//   정해 둔 패링 포인트 돌진만 빨강 칼날 섬광과 함께 패링 창을 연다.
//   돌진하는 동안 보스만 느리게 움직이고(_dashBaseSlowScale, 플레이어는 원래 속도), 돌진이 플레이어에게 다가올 때마다 닿기 직전부터 닿거나 패링될 때까지 거의 멈춘다.
//   마지막 공격(복귀 돌진 일괄 절단)도 기본 패링 포인트이고, 보스가 다가온 쪽에서 들어오므로 가드로도 막힌다.
//   패링한 돌진은 플레이어를 베지 않고, 베이지 않으면 마지막 일괄 절단도 받지 않는다. 일괄 절단 뒤 자세를 거두는 동작은 _finishRecoverSpeed 로 재생한다
// 보스는 2페이즈에 쌍검을 들고 있으므로 한손검 스킬도 쌍검을 든 채로 쓴다.
// 패턴 9 를 쓰기 시작하면 SkillCopyUsed 이벤트를 낸다 (모방한 스킬 종류). 플레이어 스킬 잠금 · 잠금 표시 UI 는 이 이벤트를 받아 각자 처리한다
public class BossSkillCopyPattern : BossPatternBase
{
    [Header("한손검 스킬 : 시작 전에 플레이어 쪽으로 몸을 돌리는 시간 (초)")]
    [SerializeField, Min(0f)] private float _turnDuration = 0.25f;

    [Header("한손검 스킬 : 회전 베기 피해와 반지름 (m). PlayerSkill 과 같은 값, 패링 불가(칼의 빨간 연기)")]
    [SerializeField, Min(0f)] private float _spinDamage = 20f;

    [SerializeField, Min(0f)] private float _spinRadius = 3f;

    [Header("한손검 스킬 : 내려찍기 피해와 반지름 (m). 칼끝이 바닥에 찍힌 자리가 중심")]
    [SerializeField, Min(0f)] private float _slamDamage = 35f;

    [SerializeField, Min(0f)] private float _slamRadius = 3f;

    [Header("한손검 스킬 : 내려찍기를 패링할 수 있는지(빨강 예고), 대시 무적을 무시하는 강 공격인지")]
    [SerializeField] private bool _isSlamParryable = true;

    [SerializeField] private bool _isSlamHeavy;

    [Header("한손검 스킬 : 내려찍기가 바닥에 닿는 시점 (SkillCopySlam 정규화 시간, 클립의 OnSkillImpact 이벤트 위치)")]
    [SerializeField, Range(0f, 1f)] private float _slamImpactTiming = 0.4f;

    [Header("쌍검 스킬 : 대상(플레이어) 중심에서 분신 자리까지 거리 (m). 플레이어 쌍검 스킬과 같은 값")]
    [SerializeField, Min(0f)] private float _cloneRadius = 4.5f;

    [Header("쌍검 스킬 : 플레이어 몸 반지름과, 그 바깥으로 분신을 두는 최소 거리 (m). 분신 거리는 이 합과 _cloneRadius 중 큰 쪽")]
    [SerializeField, Min(0f)] private float _targetBodyRadius = 0.4f;

    [SerializeField, Min(0f)] private float _clonePadding = 2.5f;

    [Header("쌍검 스킬 : 돌진이 플레이어를 지나가도록 경로를 휘는 최대 거리 (m). 돌진을 시작할 때 플레이어 위치를 돌진 한가운데에서 지나간다. 0 이면 분신 자리끼리 곧게 돌진")]
    [SerializeField, Min(0f)] private float _dashHomingMaxOffset = 3f;

    [Header("쌍검 스킬 : 돌진이 플레이어 옆을 스치고 지나가는 거리 (m, 플레이어 중심 기준). 돌진 판정 반지름 + 플레이어 몸 반지름보다 작아야 벤다")]
    [SerializeField, Min(0f)] private float _dashPassDistance = 1f;

    [Header("쌍검 스킬 : 공격 범위 반지름 (m). 스킬을 시작할 때 플레이어가 서 있던 자리(분신 원의 중심)가 중심. " +
        "플레이어가 이 밖으로 나가면 더는 플레이어를 공격하지 않고, 보스가 원래 속도로 돌아와 스킬을 빨리 끝낸다")]
    [SerializeField, Min(0f)] private float _attackRangeRadius = 6f;

    [Header("쌍검 스킬 : 패링 포인트 (패링할 수 있는 돌진 번호. 0~3 돌진, 4 복귀 = 마지막 일괄 절단)")]
    [SerializeField] private int[] _parryPointSegments = { 1, 3, 4 };

    [Header("쌍검 스킬 : 돌진하는 동안 보스만 거는 기본 재생 속도 (0~1, 1 이면 원래 속도). 플레이어 · 게임 속도는 그대로")]
    [SerializeField, Range(0.05f, 1f)] private float _dashBaseSlowScale = 0.25f;

    [Header("쌍검 스킬 : 보스 속도가 빨라질 때 따라가는 시간 (초, 실제 시간). 느려질 때는 닿기 전에 걸리도록 바로 바뀐다")]
    [SerializeField, Min(0.01f)] private float _speedBlendTime = 0.12f;

    [Header("쌍검 스킬 : 돌진이 플레이어에게 다가올 때마다 보스에 거는 재생 속도 (0~1, 거의 멈춤)와, 닿기 몇 초(클립 원래 속도 기준) 전부터 걸지. 닿거나 패링되면 기본 속도로 돌아온다")]
    [SerializeField, Range(0.01f, 1f)] private float _dashSlowScale = 0.05f;

    [Header("쌍검 스킬 : 일괄 절단 뒤 보스가 자세를 거두는 동작의 재생 속도 (0~1, 1 이면 원래 속도). 패턴이 끝나면 원래 속도로 돌아온다")]
    [SerializeField, Range(0.05f, 1f)] private float _finishRecoverSpeed = 0.5f;

    [Header("쌍검 스킬 손맛 : 돌진이 플레이어를 벨 때 · 패링될 때 · 마지막 일괄 절단 때 보스(와 보스 이펙트)만 멈추는 시간 (초, 실제 시간). 플레이어는 그대로")]
    [SerializeField, Min(0f)] private float _hitStopDuration = 0.05f;

    [SerializeField, Min(0f)] private float _parryHitStopDuration = 0.08f;
    [SerializeField, Min(0f)] private float _finishHitStopDuration = 0.15f;

    [Header("쌍검 스킬 손맛 : 카메라 흔들림 (돌진 · 패링용, 일괄 절단용, 비워두면 없음)과 세기")]
    [SerializeField] private CameraShakePreset _dashShake;

    [SerializeField] private CameraShakePreset _finishShake;
    [SerializeField, Min(0f)] private float _hitShakeStrength = 0.6f;
    [SerializeField, Min(0f)] private float _parryShakeStrength = 1f;
    [SerializeField, Min(0f)] private float _finishShakeStrength = 1.5f;

    [Header("쌍검 스킬 손맛 : 순간 줌인 세기 (m, 0 이면 없음)")]
    [SerializeField, Min(0f)] private float _hitZoomPunch = 0.3f;

    [SerializeField, Min(0f)] private float _parryZoomPunch = 0.5f;
    [SerializeField, Min(0f)] private float _finishZoomPunch = 0.8f;

    [SerializeField, Min(0.005f)] private float _parrySlowLeadTime = 0.025f;

    [Header("쌍검 스킬 : 플레이어 카메라 · 몸을 보스 쪽으로 붙잡아 둘지 (마우스로 돌릴 수 없다), 보스를 비추는 높이 (플레이어 발 기준 m). 카메라 회전 중심 높이와 같으면 위아래로 기울지 않는다")]
    [SerializeField] private bool _focusCameraOnDash = true;

    [SerializeField, Min(0f)] private float _cameraFocusHeight = 1.6f;

    [Header("쌍검 스킬 : 패턴 동안 카메라 거리 변화 (m, + 면 뒤로 빼고 - 면 다가간다, 0 이면 그대로)와 바뀌는 시간 · 돌아오는 시간 (초)")]
    [SerializeField] private float _dashCameraWideOffset = -1.5f;

    [SerializeField, Min(0.01f)] private float _dashCameraWideOutTime = 0.3f;
    [SerializeField, Min(0.01f)] private float _dashCameraWideInTime = 1f;

    [Header("쌍검 스킬 : 첫 자세로 멈춘 채 분신을 보여 주는 시간 (초)")]
    [SerializeField, Min(0f)] private float _summonHoldTime = 0.35f;

    [Header("쌍검 스킬 : 클립(Skill_02) 안 돌진 4번과 복귀 구간 (정규화 시간 x~y)")]
    [SerializeField]
    private Vector2[] _dashWindows =
    {
        new Vector2(0f, 0.045f),
        new Vector2(0.091f, 0.136f),
        new Vector2(0.182f, 0.227f),
        new Vector2(0.273f, 0.318f)
    };

    [SerializeField] private Vector2 _returnWindow = new Vector2(0.364f, 0.655f);

    [Header("쌍검 스킬 : 클립 속 돌진 방향 (시작 방향 기준, 도). 경로 방향에서 빼서 몸을 돌린다")]
    [SerializeField] private float[] _clipDashYaws = { 0f, 57f, -67f, 73f };

    [SerializeField] private float _clipReturnYaw = 180f;

    [Header("쌍검 스킬 : 돌진 피해와 판정 반지름 (m), 복귀 순간 일괄 절단 피해")]
    [SerializeField, Min(0f)] private float _dashDamage = 8f;

    [SerializeField, Min(0f)] private float _dashHitRadius = 1.3f;
    [SerializeField, Min(0f)] private float _finishDamage = 30f;

    [Header("한 단계를 기다리는 최대 시간 (초)")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    [Header("효과음 : 한손검 스킬 (플레이어 스킬과 같은 구성). 시작할 때 베기와 도약 소리를 함께 내고, 도약하면 베기 소리를 줄이며, 아래로 벨 때 베기 소리를 한 번 더 낸다. 내려찍으면 착지 소리를 내고 앞 소리들을 줄인다")]
    [SerializeField] private SoundCue _oneHandSlashCue;

    [SerializeField] private SoundCue _oneHandUpperCue;
    [SerializeField] private SoundCue _oneHandFinalCue;

    [Header("효과음 : 한손검 스킬에서 앞 소리를 줄여 끄는 시간 (초)")]
    [SerializeField, Min(0f)] private float _oneHandSoundFadeTime = 0.3f;

    [Header("효과음 : 쌍검 스킬 (플레이어 스킬과 같은 구성). 분신 소환, 돌진 1~4, 복귀 돌진(두 소리를 겹쳐 낸다), 일괄 절단")]
    [SerializeField] private SoundCue _dualSummonCue;

    [SerializeField] private SoundCue _dualDashCue;
    [SerializeField] private SoundCue _dualLastDashCue;
    [SerializeField] private SoundCue _dualReturnCue;
    [SerializeField] private SoundCue _dualFinishCue;

    /// <summary>
    /// 패턴 9 를 쓰기 시작할 때 알리는 액션 (모방한 플레이어 스킬 종류). 플레이어 스킬 잠금 · 잠금 표시 UI 가 구독한다
    /// </summary>
    public event Action<PlayerSkillSlot> SkillCopyUsed;

    // ==========================
    // 예전 스킬 잠금 API (껍데기)
    // ==========================
    // 패턴 9 는 더 이상 플레이어 스킬을 잠그지 않는다 (잠금 시간은 플레이어 쪽이 SkillCopyUsed 를 받아 정한다).
    // 스킬 칸 UI(UI_SkillSlotBinder)가 아직 아래 이름을 쓰고 있어, 머지 순서와 상관없이 컴파일되도록 이름만 남겨 둔다.
    // 잠금 이벤트는 보내지 않고, 잠김 여부는 늘 false 다. 플레이어 · UI 가 SkillCopyUsed 로 옮기면 함께 지운다
    private const string ObsoleteLockMessage = "패턴 9 는 더 이상 스킬을 잠그지 않습니다. SkillCopyUsed 를 구독해 플레이어 쪽에서 잠그세요.";

    [Obsolete(ObsoleteLockMessage)]
    public event Action<PlayerSkillSlot> SkillLocked
    {
        add { }
        remove { }
    }

    [Obsolete(ObsoleteLockMessage)]
    public event Action<PlayerSkillSlot> SkillUnlocked
    {
        add { }
        remove { }
    }

    [Obsolete(ObsoleteLockMessage)]
    public bool IsSkillLocked(PlayerSkillSlot slot)
    {
        return false;
    }

    [Obsolete(ObsoleteLockMessage)]
    public float GetLockRemainingTime(PlayerSkillSlot slot)
    {
        return 0f;
    }

    /// <summary>
    /// 보스 애니메이터 파라미터 해쉬값
    /// </summary>
    private static readonly int UseSkillCopyOneHandHash = Animator.StringToHash("UseSkillCopyOneHand");

    private static readonly int UseSkillCopyDualHash = Animator.StringToHash("UseSkillCopyDual");
    private static readonly int SkillCopyDualSpeedHash = Animator.StringToHash("SkillCopyDualSpeed");
    private static readonly int SkillCopySpinStateHash = Animator.StringToHash("SkillCopySpin");
    private static readonly int SkillCopySlamStateHash = Animator.StringToHash("SkillCopySlam");
    private static readonly int SkillCopyDualDashStateHash = Animator.StringToHash("SkillCopyDualDash");

    /// <summary>
    /// 쌍검 돌진이 맞히는 레이어와 판정 결과 버퍼
    /// </summary>
    private static readonly int DashTargetLayerMask = (1 << Layers.Player) | (1 << Layers.Destructible);

    private const int DashHitBufferSize = 8;

    /// <summary>
    /// 분신 자리가 벽 너머에 생기지 않게 막는 장애물 레이어, 검사 높이·반지름 (m)
    /// </summary>
    private static readonly int ObstacleLayerMask = (1 << Layers.Environment) | (1 << Layers.Barrier);

    private const float ObstacleCheckHeight = 1f;
    private const float ObstacleCheckRadius = 0.35f;

    /// <summary>
    /// 돌진 판정 캡슐 높이와, 일괄 절단 타격 지점 높이 (m)
    /// </summary>
    private const float DashHitHeight = 1f;

    private const float FinishHitHeight = 1f;

    /// <summary>
    /// 오각별의 선이 꼭짓점에서 원 중심 방향과 벌어지는 각도 ((180 - 144) / 2, 플레이어 쌍검 스킬과 같은 값)와 한 바퀴 각도
    /// </summary>
    private const float StarChordAngle = 18f;

    private const float FullCircle = 360f;

    /// <summary>
    /// 돌진 클립의 원래 재생 속도 (일괄 절단 뒤 · 패턴이 끝날 때 되돌린다)
    /// </summary>
    private const float NormalBossSpeed = 1f;

    /// <summary>
    /// 카메라로 보스를 비추는 최대 시간 (초, 실제 시간). 실제로는 일괄 절단 때나 패턴이 끊길 때 먼저 끝낸다
    /// </summary>
    private const float CameraFocusHoldDuration = 30f;

    /// <summary>
    /// 돌진이 플레이어에 처음 닿는 시점을 찾을 때 돌진 하나를 나눠 보는 수
    /// </summary>
    private const int ImpactSampleCount = 32;

    // 플레이어 : 지금 든 무기를 알려 주는 쌍검 상태, 돌진 동안 보스 쪽으로 돌려 둘 카메라 · 몸
    private PlayerDualBlade _playerDualBlade;
    private PlayerCamera _playerCamera;
    private Transform _player;

    // 쌍검 돌진 동안 플레이어와 부딪히지 않게 할 보스 몸 충돌체, 지금 충돌을 끄고 있는지
    private CharacterController _playerController;
    private readonly List<Collider> _bossBodyColliders = new List<Collider>();
    private bool _isIgnoringPlayerCollision;

    // 카메라가 비추는 지점 (보스 위치, 높이는 플레이어 기준)과 지금 카메라를 붙잡고 있는지
    private Transform _cameraFocusAnchor;
    private bool _isHoldingCamera;

    // 지금 준비해 둔 돌진이 플레이어에 처음 닿는 클립 정규화 시간 (패링 순간 느린 연출 기준)
    private float _impactNormalizedTime;

    // 플레이어와 같은 연출 (보스에 붙여 둔 플레이어 스킬 연출 컴포넌트, 없으면 연출 없이 판정만).
    // 쌍검 스킬의 분신만은 보스 모습 그대로 세우는 보스 분신 연출을 쓴다
    private PlayerSkillVfx _oneHandVfx;
    private PlayerDualBladeSkillVfx _dualBladeVfx;
    private BossCloneVfx _cloneVfx;

    // 패턴을 시작할 때 보스 몸에 두르는 붉은 기운 (패턴 8 X자 검기와 같은 연출, 보스 루트에 BossRageAura 가 없으면 없음)
    private BossRageAura _rageAura;

    // 테스트용 : 다음 한 번은 플레이어 무기와 상관없이 이 스킬을 쓴다
    private PlayerSkillSlot? _forcedNextSlot;

    // 한손검 스킬이 진행 중인지 (클립 애니메이션 이벤트를 받아들일지), 내려찍기가 끝났는지
    private bool _isOneHandSkillActive;
    private bool _hasSlammed;

    // 한손검 스킬의 베기 · 도약 소리. 도약 · 착지할 때 줄여 끄려고 들고 있는다
    private SoundHandle _oneHandSlashSound;
    private SoundHandle _oneHandUpperSound;

    /// <summary>
    /// 한손검 스킬 클립에서 회전 베기 뒤 아래로 베는 OnSkillSlash 번호 (플레이어 PlayerController 와 같은 값)
    /// </summary>
    private const int OneHandDownSlashIndex = 1;

    // 쌍검 스킬 경로 : _nodes[0] 은 시작 위치, 1~4 는 분신 자리. 복귀는 시작 위치로 돌아온다
    private readonly List<Vector3> _nodes = new List<Vector3>();
    private readonly List<Pose> _clonePoses = new List<Pose>();
    private readonly Collider[] _dashHitColliders = new Collider[DashHitBufferSize];
    private readonly HashSet<IDamageable> _dashHitTargets = new HashSet<IDamageable>();
    private readonly List<IDamageable> _markedTargets = new List<IDamageable>();
    private readonly List<Vector3> _finishPoints = new List<Vector3>();

    // 복귀 돌진에 닿은 플레이어와 그때 보스가 돌진하던 방향. 일괄 절단을 보스가 다가온 쪽에서 들어온 공격으로 줘서 가드할 수 있게 한다
    private IDamageable _finishContactTarget;
    private Vector3 _finishContactDirection;

    private int _currentSegment;
    private Vector3 _plannedPosition;

    // 지금 돌진의 곡선 조절점과 그 돌진 번호 (돌진을 시작할 때 플레이어 위치로 한 번 정한다)
    private Vector3 _dashControlPoint;
    private int _curveSegment;
    private bool _hasFinished;

    // 지금 패링 포인트의 패링 공격이 진행 중인지 (빨강 예고부터, 돌진이 플레이어를 지나 베거나 끝나면 닫는다)
    private bool _isDashStrikeOpen;

    // 패링 공격을 건 돌진 번호, 이미 플레이어에 닿았거나 끝나 다시 느리게 하지 않을 돌진 번호
    private int _strikeSegment;
    private int _resolvedSlowSegment;

    // 돌진 클립 길이 (원래 속도 기준 초)와 지금 보스 재생 속도. 플레이어에 닿을 시점까지 남은 시간을 셀 때 쓴다
    private float _dashClipLength;
    private float _bossDashSpeed = NormalBossSpeed;

    // 쌍검 스킬 동안 보스가 만든 이펙트 (보스와 같은 빠르기로 재생한다)
    private readonly BossVfxSpeedGroup _vfxSpeed = new BossVfxSpeedGroup();

    // 닿는 순간 보스만 멈춰 두는 끝 시각 (실제 시간)
    private float _bossFreezeEndTime;

    // 쌍검 스킬 공격 범위의 중심 (스킬을 시작할 때 플레이어 자리)과, 플레이어가 범위 밖으로 나갔는지 (한 번 나가면 스킬이 끝날 때까지 그대로)
    private Vector3 _attackCenter;
    private bool _isPlayerOutOfRange;

    /// <summary>
    /// 보스가 마지막으로 모방한 스킬
    /// </summary>
    public PlayerSkillSlot LastCopiedSlot { get; private set; }

    protected override void Awake()
    {
        base.Awake();

        _oneHandVfx = GetComponentInParent<PlayerSkillVfx>();
        _dualBladeVfx = GetComponentInParent<PlayerDualBladeSkillVfx>();
        _cloneVfx = GetComponentInParent<BossCloneVfx>();
        BossMove.TryGetComponent(out _rageAura);

        var player = GameObject.FindWithTag("Player");

        if (player == null) return;

        _playerDualBlade = player.GetComponentInChildren<PlayerDualBlade>();
        _playerCamera = player.GetComponentInChildren<PlayerCamera>();
        _playerController = player.GetComponentInChildren<CharacterController>();
        _player = player.transform;

        // 보스 몸 충돌체 (트리거가 아닌 것 : 루트의 몸통 캡슐)
        foreach (Collider bodyCollider in BossMove.GetComponentsInChildren<Collider>(true))
        {
            if (!bodyCollider.isTrigger)
                _bossBodyColliders.Add(bodyCollider);
        }
    }

    // 쌍검 돌진은 보스 위치를 경로대로 바로 옮기므로, 보스 몸 캡슐이 플레이어(CharacterController)와 겹쳐 플레이어를 위로 밀어 올린다.
    // 스킬 동안만 보스 몸과 플레이어 사이 충돌을 끄고 끝나면 되돌린다 (다른 적과 플레이어 사이 충돌은 그대로)
    private void SetPlayerCollisionIgnored(bool isIgnored)
    {
        if (_isIgnoringPlayerCollision == isIgnored || _playerController == null) return;

        _isIgnoringPlayerCollision = isIgnored;

        foreach (Collider bodyCollider in _bossBodyColliders)
        {
            if (bodyCollider != null)
                Physics.IgnoreCollision(bodyCollider, _playerController, isIgnored);
        }
    }

    // 테스트용 : 다음 패턴 한 번은 플레이어 무기와 상관없이 slot 스킬을 모방한다
    public void ForceNextSkill(PlayerSkillSlot slot)
    {
        _forcedNextSlot = slot;
    }

    protected override IEnumerator RunPattern()
    {
        BossMove.Stop();

        PlayerSkillSlot slot = ChooseSkillToCopy();
        LastCopiedSlot = slot;
        SkillCopyUsed?.Invoke(slot);

        if (slot == PlayerSkillSlot.DualBlade)
        {
            yield return RunDualBladeSkill();
            yield break;
        }

        yield return RunOneHandSkill();
    }

    protected override void CleanUp()
    {
        Animator.ResetTrigger(UseSkillCopyOneHandHash);
        Animator.ResetTrigger(UseSkillCopyDualHash);
        _bossFreezeEndTime = 0f;
        SetBossDashSpeed(NormalBossSpeed);
        _vfxSpeed.Clear();

        _isOneHandSkillActive = false;
        FadeOutOneHandSounds();
        CloseDashStrike();
        SetPlayerCollisionIgnored(false);
        EndDashCamera();

        if (_oneHandVfx != null)
            _oneHandVfx.EndSkill();

        if (_dualBladeVfx != null)
            _dualBladeVfx.EndSkill();

        if (_cloneVfx != null)
            _cloneVfx.VanishAll();

        if (_rageAura != null)
            _rageAura.Stop();

        // 쌍검 스킬 동안 꺼 둔 루트 모션도 Stop 이 원래대로 돌린다
        BossMove.Stop();
    }

    // 패링할 수 없는 스킬의 시작 : 칼에서 빨간 연기를 뿜는다 (칼날 섬광은 패링 포인트에만 쓴다).
    // isDualBlade 면 몸에 붉은 기운도 맥동시키고 양손 칼 모두에서 뿜는다 (예고음 없이. 분신 소환음이 함께 난다). 한손검 스킬은 예고음과 연기를 쓴다
    private void PlaySkillStartWarning(bool isDualBlade)
    {
        SmokeWeapon(withWarningSound: !isDualBlade);

        if (!isDualBlade) return;

        SmokeWeapon(true, false);

        if (_rageAura != null)
            _rageAura.Play();
    }

    // 플레이어가 지금 든 무기의 스킬을 고른다 (테스트로 정해 둔 스킬이 있으면 그것)
    private PlayerSkillSlot ChooseSkillToCopy()
    {
        if (_forcedNextSlot.HasValue)
        {
            PlayerSkillSlot forced = _forcedNextSlot.Value;
            _forcedNextSlot = null;
            return forced;
        }

        bool isPlayerDualBlade = _playerDualBlade != null && _playerDualBlade.IsDualBladeMode;

        return isPlayerDualBlade ? PlayerSkillSlot.DualBlade : PlayerSkillSlot.OneHand;
    }

    // ==========================
    // 한손검 스킬 : 회전 베기 → 도약 내려찍기
    // ==========================
    private IEnumerator RunOneHandSkill()
    {
        yield return TurnToPlayer();

        // 회전 베기는 패링할 수 없으므로 칼의 빨간 연기로 알리고, 이어지는 내려찍기는 빨강 칼날 섬광(패링 가능)으로 알린다
        PlaySkillStartWarning(false);

        if (_oneHandVfx != null)
            _oneHandVfx.PlayCharge();

        _isOneHandSkillActive = true;
        _hasSlammed = false;
        Animator.SetTrigger(UseSkillCopyOneHandHash);

        _oneHandSlashSound = BossSound.Follow(_oneHandSlashCue, BossMove.transform);
        _oneHandUpperSound = BossSound.Follow(_oneHandUpperCue, BossMove.transform);

        yield return WaitUntilState(SkillCopySpinStateHash);
        yield return WaitForSlam();
        yield return WaitWhileOneHandSkill();

        _isOneHandSkillActive = false;
    }

    // 내려찍기 동작에 들어가면 빨강 예고를 띄우고, 바닥에 닿기 직전에 패링 창을 연다. 타격은 클립의 OnSkillImpact 가 한다
    private IEnumerator WaitForSlam()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;
        bool hasWarned = false;

        while (!_hasSlammed && Time.time < timeoutTime)
        {
            if (TryGetSecondsToTiming(SkillCopySlamStateHash, _slamImpactTiming, out float secondsToImpact))
            {
                if (!hasWarned)
                {
                    hasWarned = true;
                    WarnSlam();
                }

                TickParryableStrike(secondsToImpact);
            }

            yield return null;
        }
    }

    private void WarnSlam()
    {
        if (_isSlamParryable)
        {
            BeginParryableStrike(_isSlamHeavy);
            return;
        }

        SmokeWeapon();
    }

    private IEnumerator WaitWhileOneHandSkill()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (IsInOneHandSkillState() && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    private bool IsInOneHandSkillState()
    {
        int current = Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;

        if (current == SkillCopySpinStateHash || current == SkillCopySlamStateHash) return true;
        if (!Animator.IsInTransition(0)) return false;

        int next = Animator.GetNextAnimatorStateInfo(0).shortNameHash;

        return next == SkillCopySpinStateHash || next == SkillCopySlamStateHash;
    }

    // 플레이어 스킬 클립의 애니메이션 이벤트. 보스 애니메이터가 같은 클립을 재생하면 여기로 들어온다
    public void OnSkillSlash(int slashIndex)
    {
        if (!_isOneHandSkillActive) return;

        // 아래로 베는 순간 베기 소리를 한 번 더 낸다 (도약 소리 위에 얹힌다)
        if (slashIndex == OneHandDownSlashIndex && !_hasSlammed)
            _oneHandSlashSound = BossSound.Follow(_oneHandSlashCue, BossMove.transform);

        if (_oneHandVfx != null)
            _oneHandVfx.PlaySlash(slashIndex);
    }

    // 회전 베기 판정 : 보스 둘레 360도
    public void OnSkillHit(int hitIndex)
    {
        if (!_isOneHandSkillActive) return;

        DealMeleeDamage(BossMove.transform.position, _spinRadius, _spinDamage, false, false, false);
    }

    // 내려찍기 판정 : 칼끝을 바닥 높이로 내린 자리를 중심으로 원형 판정
    public void OnSkillImpact()
    {
        if (!_isOneHandSkillActive || _hasSlammed) return;

        _hasSlammed = true;

        bool wasParried = _isSlamParryable && EndParryableStrike();
        Vector3 impactPoint = GetSlamImpactPoint();

        DealMeleeDamage(impactPoint, _slamRadius, _slamDamage, _isSlamHeavy, wasParried, _isSlamParryable);

        if (_oneHandVfx != null)
            _oneHandVfx.PlayImpact(impactPoint);

        // 착지 소리를 내고, 베기 · 도약 소리는 줄여 끈다 (착지 소리 꼬리는 끝까지 남긴다)
        BossSound.Play(_oneHandFinalCue, impactPoint);
        FadeOutOneHandSounds();
    }

    // 플레이어 스킬이 카메라를 넓히는 도약 순간. 보스는 카메라는 쓰지 않고, 시작 베기 소리만 줄여 도약 소리로 넘긴다
    public void OnSkillCameraWide()
    {
        if (!_isOneHandSkillActive || _hasSlammed) return;

        _oneHandSlashSound.Stop(_oneHandSoundFadeTime);
    }

    // 한손검 스킬의 베기 · 도약 소리를 줄여 끈다 (착지할 때, 내려찍기 전에 패턴이 끊겼을 때)
    private void FadeOutOneHandSounds()
    {
        _oneHandSlashSound.Stop(_oneHandSoundFadeTime);
        _oneHandUpperSound.Stop(_oneHandSoundFadeTime);
        _oneHandSlashSound = SoundHandle.None;
        _oneHandUpperSound = SoundHandle.None;
    }

    private Vector3 GetSlamImpactPoint()
    {
        Transform bossTransform = BossMove.transform;
        var swordTrail = BossSwordTrail.FindRightHand(bossTransform);
        Vector3 tipPosition = (swordTrail != null) ? swordTrail.TipPosition : bossTransform.position;

        return new Vector3(tipPosition.x, bossTransform.position.y, tipPosition.z);
    }

    // ==========================
    // 쌍검 스킬 : 분신 돌진 4번 → 복귀 → 일괄 절단
    // ==========================
    private IEnumerator RunDualBladeSkill()
    {
        Transform bossTransform = BossMove.transform;
        Vector3 forward = GetFlatDirectionToPlayer();

        bossTransform.rotation = Quaternion.LookRotation(forward);
        BuildPath(bossTransform.position, forward);
        BuildClonePoses();

        _currentSegment = -1;
        _curveSegment = -1;
        _plannedPosition = _nodes[0];
        _hasFinished = false;
        _isPlayerOutOfRange = false;
        _isDashStrikeOpen = false;
        _strikeSegment = -1;
        _resolvedSlowSegment = -1;
        _markedTargets.Clear();
        _dashHitTargets.Clear();
        _finishContactTarget = null;
        _finishContactDirection = Vector3.zero;

        // 이동은 클립의 루트 모션 대신 경로를 따라간다. 돌진이 플레이어를 지나가도 밀어 올리지 않게 몸 충돌을 끈다
        SetPlayerCollisionIgnored(true);
        Animator.applyRootMotion = false;
        Animator.SetFloat(SkillCopyDualSpeedHash, 0f);
        Animator.SetTrigger(UseSkillCopyDualHash);

        yield return WaitUntilState(SkillCopyDualDashStateHash);

        // 첫 자세로 멈춘 채 분신을 보여 준다. 돌진 대부분은 패링할 수 없으므로 붉은 기운과 양손 칼의 빨간 연기로 알리고,
        // 패링 포인트는 그때 빨강 칼날 섬광으로 따로 알린다
        if (_cloneVfx != null)
            _cloneVfx.SummonClones(_clonePoses);

        BossSound.Follow(_dualSummonCue, BossMove.transform);

        PlaySkillStartWarning(true);

        // 분신이 나타나는 순간부터 플레이어 카메라가 보스 쪽으로 부드럽게 돌며 뒤로 빠지고, 몸도 카메라를 따라 돈다
        BeginDashCamera();
        float summonEndTime = Time.time + _summonHoldTime;

        while (Time.time < summonEndTime)
        {
            HoldDashFacing();
            yield return null;
        }

        // 돌진하는 동안 보스만 느리게 움직인다 (플레이어는 원래 속도). 멈춘 자세에서 기본 속도까지 부드럽게 빨라진다
        AnimatorClipInfo[] dashClips = Animator.GetCurrentAnimatorClipInfo(0);
        _dashClipLength = (dashClips.Length > 0) ? dashClips[0].clip.length : 0f;
        _bossFreezeEndTime = 0f;
        SetBossDashSpeed(0f);

        yield return FollowDashPath();
    }

    // 보스가 느리게 움직여 전체 시간이 길어지므로, 대기 시간 제한은 클립이 멈춰 더 나아가지 않을 때만 센다
    private IEnumerator FollowDashPath()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;
        float lastNormalizedTime = -1f;

        while (Time.time < timeoutTime)
        {
            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);

            if (stateInfo.shortNameHash != SkillCopyDualDashStateHash) yield break;

            if (stateInfo.normalizedTime > lastNormalizedTime)
            {
                lastNormalizedTime = stateInfo.normalizedTime;
                timeoutTime = Time.time + _maxStepWaitTime;
            }

            UpdatePlayerRange();
            MoveAlongPath(stateInfo.normalizedTime);

            bool hasReturned = stateInfo.normalizedTime >= _returnWindow.y;

            if (!_hasFinished && hasReturned)
                Finish();

            // 카메라는 일괄 절단 뒤에도 보스가 시작 위치로 다 돌아올 때까지 따라간다
            if (hasReturned)
                EndDashCamera();

            HoldDashFacing();
            UpdateBossSpeed(stateInfo.normalizedTime);

            yield return null;
        }
    }

    // 플레이어가 공격 범위 밖으로 나가면 더는 플레이어를 공격하지 않는다 : 열어 둔 패링 창을 닫고, 일괄 절단 목록에서 빼고,
    // 보스를 붙잡던 카메라를 풀어 준다. 보스는 UpdateBossSpeed 에서 원래 속도로 돌아와 남은 동작을 빨리 끝낸다
    private void UpdatePlayerRange()
    {
        if (_isPlayerOutOfRange || !BossMove.TryGetPlayerPosition(out Vector3 playerPosition)) return;

        Vector3 offset = playerPosition - _attackCenter;
        offset.y = 0f;

        if (offset.sqrMagnitude <= _attackRangeRadius * _attackRangeRadius) return;

        _isPlayerOutOfRange = true;
        _bossFreezeEndTime = 0f;
        CloseDashStrike();
        _markedTargets.RemoveAll(IsPlayerTarget);

        if (_finishContactTarget != null && IsPlayerTarget(_finishContactTarget))
            _finishContactTarget = null;

        EndDashCamera();
    }

    // 대상이 플레이어(또는 그 자식에 붙은 피격 컴포넌트)인지
    private bool IsPlayerTarget(IDamageable target)
    {
        return _player != null && target is Component component && component != null
               && component.transform.IsChildOf(_player);
    }

    // 패턴용 카메라로 바꾼다 : 플레이어 카메라의 비추기(FocusOn)로 위아래 · 좌우를 함께 부드럽게 보스 쪽으로 돌리고, 카메라를 뒤로 빼 분신 자리까지 담는다.
    // 비추는 동안에는 보스를 계속 따라가고 마우스로 돌릴 수 없다
    private void BeginDashCamera()
    {
        if (!_focusCameraOnDash || _playerCamera == null || _player == null) return;

        if (_cameraFocusAnchor == null)
            _cameraFocusAnchor = new GameObject("BossSkillCopyCameraFocus").transform;

        UpdateCameraFocusAnchor();
        _playerCamera.FocusOn(_cameraFocusAnchor, CameraFocusHoldDuration);

        if (!Mathf.Approximately(_dashCameraWideOffset, 0f))
            _playerCamera.BeginSkillWideShot(_dashCameraWideOffset, _dashCameraWideOutTime);

        _isHoldingCamera = true;
    }

    // 분신이 나타날 때부터 보스가 시작 위치로 다 돌아올 때까지 : 카메라가 비추는 지점을 보스에 맞추고, 플레이어 몸을 카메라 방향으로 돌린다.
    // 패링은 보스가 플레이어 몸 앞쪽에 있어야 받아지므로 (PlayerParry 의 막는 각도) 몸도 함께 돌린다.
    // 몸이 카메라와 같은 방향이라 제자리 돌기 애니메이션(PlayerTurn)도 나오지 않는다
    private void HoldDashFacing()
    {
        if (!_isHoldingCamera) return;

        UpdateCameraFocusAnchor();
        _player.rotation = Quaternion.Euler(0f, _playerCamera.YawAngle, 0f);
    }

    // 보스 위치를, 플레이어 발에서 _cameraFocusHeight 높이로 비춘다 (보스 키와 상관없이 위아래로 기울지 않게)
    private void UpdateCameraFocusAnchor()
    {
        Vector3 bossPosition = BossMove.transform.position;
        _cameraFocusAnchor.position = new Vector3(bossPosition.x, _player.position.y + _cameraFocusHeight, bossPosition.z);
    }

    // 패턴용 카메라를 끝낸다. 비추기는 지금 방향 그대로 멈추고 (원래 시점으로 되돌아가면 보스를 잃는다), 뒤로 뺀 거리만 천천히 되돌린다
    private void EndDashCamera()
    {
        if (!_isHoldingCamera) return;

        _isHoldingCamera = false;

        if (_playerCamera == null) return;

        _playerCamera.LookTowards(_playerCamera.Forward);

        if (!Mathf.Approximately(_dashCameraWideOffset, 0f))
            _playerCamera.EndSkillWideShot(_dashCameraWideInTime);
    }

    private void OnDestroy()
    {
        if (_cameraFocusAnchor != null)
            Destroy(_cameraFocusAnchor.gameObject);
    }

    // 돌진하는 동안 보스만 기본 속도(_dashBaseSlowScale)로 느리게 하고, 돌진이 플레이어에게 다가올 때마다
    // (닿기 직전부터 닿거나 패링될 때까지) 거의 멈추듯(_dashSlowScale) 더 느리게 한다. 패링 포인트가 아닌 돌진도 같다.
    // 닿는 순간에는 잠깐 완전히 멈추고(PlayImpactFeel), 일괄 절단 뒤에는 자세를 거두는 속도(_finishRecoverSpeed)로 둔다.
    // 느려질 때는 바로 바뀌고, 빨라질 때는 _speedBlendTime 동안 부드럽게 따라가 속도가 툭툭 끊기지 않게 한다.
    // 게임 속도(Time.timeScale)는 건드리지 않으므로 플레이어는 원래 속도로 움직인다
    private void UpdateBossSpeed(float normalizedTime)
    {
        if (Time.unscaledTime < _bossFreezeEndTime)
        {
            SetBossDashSpeed(0f);
            return;
        }

        float target;

        // 플레이어가 공격 범위 밖으로 나갔으면 느린 연출 없이 원래 속도로 남은 동작을 빨리 끝낸다
        if (_isPlayerOutOfRange)
            target = NormalBossSpeed;
        else if (_hasFinished)
            target = _finishRecoverSpeed;
        else if (IsDashImpactMoment(normalizedTime))
            target = Mathf.Min(_dashSlowScale, _dashBaseSlowScale);
        else
            target = _dashBaseSlowScale;

        if (target <= _bossDashSpeed)
        {
            SetBossDashSpeed(target);
            return;
        }

        float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime / _speedBlendTime);
        SetBossDashSpeed(Mathf.Lerp(_bossDashSpeed, target, blend));
    }

    // 돌진 클립(SkillCopyDualDash)의 재생 속도. 보스 위치는 클립 진행에 맞춰 경로를 따라가므로 이동도 함께 느려진다
    // 보스가 만든 이펙트(돌진 · 피격 · 분신이 타는 연기 · 붉은 기운)도 같은 빠르기로 맞춘다
    private void SetBossDashSpeed(float speed)
    {
        _bossDashSpeed = speed;
        Animator.SetFloat(SkillCopyDualSpeedHash, speed);
        _vfxSpeed.SetSpeed(speed);

        if (_rageAura != null)
            _rageAura.SetPlaybackSpeed(speed);
    }

    // 다음(또는 지금) 돌진이 아직 플레이어에 닿지 않았으면 그 돌진이 닿기 직전인지 알려 준다. 패링 포인트면 빨강 예고도 띄운다
    private bool IsDashImpactMoment(float normalizedTime)
    {
        int segment = GetUpcomingSegment(normalizedTime);

        if (segment < 0 || segment == _resolvedSlowSegment) return false;

        if (IsParryPoint(segment))
            WarnParryPoint(segment);

        PrepareDashCurve(segment);

        return IsNearDashImpact(normalizedTime);
    }

    // 돌진이 플레이어에 닿기 직전인지 (클립 원래 속도 기준 초). 다음 프레임에 지나쳐 버리지 않도록 지난 프레임에 클립이 나아간 만큼 미리 본다.
    // 플레이어가 피해 닿지 않아도 닿을 시점을 조금 지나면 풀린다
    private bool IsNearDashImpact(float normalizedTime)
    {
        if (_dashClipLength <= 0f) return false;

        float clipSecondsToImpact = (_impactNormalizedTime - normalizedTime) * _dashClipLength;
        float clipSecondsPerFrame = Time.deltaTime * _bossDashSpeed;

        return clipSecondsToImpact <= _parrySlowLeadTime + clipSecondsPerFrame && clipSecondsToImpact >= -_parrySlowLeadTime;
    }

    // 지금 돌고 있거나 다음에 시작할 돌진 번호 (0~3 돌진, 4 복귀). 복귀까지 끝났으면 -1
    private int GetUpcomingSegment(float normalizedTime)
    {
        int dashCount = Mathf.Min(_dashWindows.Length, _nodes.Count - 1);

        for (int i = 0; i < dashCount; i++)
        {
            if (normalizedTime <= _dashWindows[i].y) return i;
        }

        return (normalizedTime <= _returnWindow.y) ? dashCount : -1;
    }

    // 시작 위치로 돌아오는 마지막 돌진인지
    private bool IsReturnSegment(int segment)
    {
        return segment >= Mathf.Min(_dashWindows.Length, _nodes.Count - 1);
    }

    private bool IsParryPoint(int segment)
    {
        return segment >= 0 && _parryPointSegments != null
               && Array.IndexOf(_parryPointSegments, segment) >= 0;
    }

    // 패링 포인트 돌진을 패링할 수 있는 공격으로 준비한다. 빨강 칼날 섬광과 패링 창은 그 돌진이 실제로 시작될 때
    // (패링 · 가드 타이밍) 함께 띄운다 (StartDashSegment)
    private void WarnParryPoint(int segment)
    {
        if (_strikeSegment == segment) return;

        CloseDashStrike();
        _strikeSegment = segment;
        BeginParryableStrike(flashesWeapon: false);
        _isDashStrikeOpen = true;
    }

    // 플레이어 쌍검 스킬이 보스 · 엘리트 하나를 노릴 때와 같은 오각별 경로 (PlayerDualBladeSkill.BuildSingleTargetStar).
    // 시작 위치가 원 밖 · 안 어디에 있어도 복귀 돌진까지 대상을 지나도록, 첫 돌진과 복귀가 비켜 가는 각도를 먼저 정하고
    // 남은 회전을 가운데 돌진에 고르게 나눈다 (시작 위치가 원 위면 144 도씩, 오각별 꼭짓점)
    private void BuildPath(Vector3 start, Vector3 forward)
    {
        _nodes.Clear();
        _nodes.Add(start);

        Vector3 center = start + forward;

        if (BossMove.TryGetPlayerPosition(out Vector3 playerPosition))
            center = new Vector3(playerPosition.x, start.y, playerPosition.z);

        _attackCenter = center;
        float cloneRadius = Mathf.Max(_cloneRadius, _targetBodyRadius + _clonePadding);
        Vector3 fromCenter = start - center;
        float distance = fromCenter.magnitude;
        Vector3 startDirection = (distance > Mathf.Epsilon) ? fromCenter / distance : -forward;

        float passOffset = Mathf.Min(cloneRadius * Mathf.Sin(StarChordAngle * Mathf.Deg2Rad), distance);
        float startTurn = (distance > Mathf.Epsilon) ? Mathf.Asin(passOffset / distance) * Mathf.Rad2Deg : 0f;
        float edgeTurn = startTurn + (Mathf.Asin(passOffset / cloneRadius) * Mathf.Rad2Deg);

        int dashCount = _dashWindows.Length;
        float firstAngle = (FullCircle * 0.5f) - edgeTurn;
        float middleStep = (FullCircle + (2f * edgeTurn)) / Mathf.Max(dashCount - 1, 1);

        for (int i = 0; i < dashCount; i++)
        {
            Vector3 node = center + (Quaternion.Euler(0f, firstAngle + (middleStep * i), 0f) * startDirection * cloneRadius);
            _nodes.Add(ClampToObstacle(_nodes[_nodes.Count - 1], node));
        }
    }

    // 분신은 각 자리에서 다음으로 돌진할 방향을 바라본다. 마지막 분신은 시작 위치(복귀 지점)를 본다
    private void BuildClonePoses()
    {
        _clonePoses.Clear();

        for (int i = 1; i < _nodes.Count; i++)
        {
            Vector3 next = (i + 1 < _nodes.Count) ? _nodes[i + 1] : _nodes[0];
            Vector3 toNext = next - _nodes[i];
            toNext.y = 0f;

            Quaternion facing = (toNext.sqrMagnitude > Mathf.Epsilon)
                ? Quaternion.LookRotation(toNext)
                : BossMove.transform.rotation;

            _clonePoses.Add(new Pose(_nodes[i], facing));
        }
    }

    // 벽 앞에서 멈춰, 분신 자리가 벽 너머에 생기지 않게 한다
    private static Vector3 ClampToObstacle(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        offset.y = 0f;
        float distance = offset.magnitude;

        if (distance <= Mathf.Epsilon) return to;

        Vector3 direction = offset / distance;
        Vector3 origin = from + Vector3.up * ObstacleCheckHeight;

        if (!Physics.SphereCast(origin, ObstacleCheckRadius, direction, out RaycastHit hit, distance, ObstacleLayerMask,
                QueryTriggerInteraction.Ignore))
        {
            return to;
        }

        return from + direction * Mathf.Max(0f, hit.distance - ObstacleCheckRadius);
    }

    // 클립 시간에 맞는 경로 위 위치로 옮기고, 지나온 길에 있는 대상을 벤다. 높이는 BossMove 가 바닥에 맞춘다
    private void MoveAlongPath(float normalizedTime)
    {
        Vector3 target = EvaluatePath(normalizedTime, out int segment, out Vector3 direction, out float clipYaw);
        Transform bossTransform = BossMove.transform;

        if (segment != _currentSegment)
        {
            // 돌진 하나가 끝나면 그 도착점의 분신이 플레이어 분신처럼 몸 모양대로 타 없어지고, 그 돌진의 패링 창을 닫는다
            if (_currentSegment >= 0 && _cloneVfx != null)
            {
                int rootMark = _vfxSpeed.MarkRoots();
                _cloneVfx.BurnClone(_currentSegment);
                _vfxSpeed.CaptureSince(rootMark);
            }

            // 돌진 사이 멈춤(-1)에서 넘어올 때는 닫지 않는다 : 그사이 다음 패링 포인트의 예고를 이미 띄웠을 수 있다
            if (_currentSegment >= 0)
                CloseDashStrike();

            _currentSegment = segment;
            _dashHitTargets.Clear();

            if (segment >= 0)
                StartDashSegment(segment, direction, clipYaw);
        }

        // 일괄 절단(마지막 공격)이 끝난 뒤 나머지 복귀 길은 베지 않는다
        if (segment >= 0 && !_hasFinished)
            HitAlong(_plannedPosition, target);

        _plannedPosition = target;
        bossTransform.position = new Vector3(target.x, bossTransform.position.y, target.z);
    }

    // 클립 속 돌진 방향만큼 빼서 몸을 돌려, 자세가 실제 이동 방향을 향하게 하고 잔상·속도선을 남긴다
    private void StartDashSegment(int segment, Vector3 direction, float clipYaw)
    {
        Transform bossTransform = BossMove.transform;

        if (direction.sqrMagnitude > Mathf.Epsilon)
        {
            float yaw = Quaternion.LookRotation(direction).eulerAngles.y - clipYaw;
            bossTransform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // 패링 포인트 돌진이면 패링 창을 바로 연다. 돌진이 짧아 (0.1 초 안팎) 타격 직전에 여는 대신 돌진 내내 열어 둔다.
        // 패링 · 가드 타이밍을 알리도록 이때 칼끝 빨강 섬광을 띄운다 (예고음은 내지 않는다). 플레이어가 공격 범위 밖이면 띄우지 않는다
        if (!_isPlayerOutOfRange && IsParryPoint(segment))
        {
            WarnParryPoint(segment);
            TickParryableStrike(0f);
            FlashWeapon(BossTelegraphType.Parryable, withWarningSound: false);
        }

        PlayDashSound(segment);

        if (_dualBladeVfx == null) return;

        Vector3 to = (segment + 1 < _nodes.Count) ? _nodes[segment + 1] : _nodes[0];
        int rootMark = _vfxSpeed.MarkRoots();
        _dualBladeVfx.PlayDash(bossTransform.position, to);
        _vfxSpeed.CaptureSince(rootMark);
    }

    // segment : 0~3 돌진, 4 복귀, -1 멈춤
    private Vector3 EvaluatePath(float normalizedTime, out int segment, out Vector3 direction, out float clipYaw)
    {
        segment = -1;
        direction = Vector3.zero;
        clipYaw = 0f;

        int dashCount = Mathf.Min(_dashWindows.Length, _nodes.Count - 1);

        for (int i = 0; i < dashCount; i++)
        {
            Vector2 window = _dashWindows[i];

            if (normalizedTime < window.x) return _nodes[i];
            if (normalizedTime > window.y) continue;

            segment = i;
            clipYaw = (i < _clipDashYaws.Length) ? _clipDashYaws[i] : 0f;

            float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(window.x, window.y, normalizedTime));
            Vector3 point = GetDashPoint(i, _nodes[i], _nodes[i + 1], progress);
            direction = _dashControlPoint - _nodes[i];
            return point;
        }

        Vector3 lastNode = _nodes[dashCount];

        if (normalizedTime < _returnWindow.x) return lastNode;
        if (normalizedTime > _returnWindow.y) return _nodes[0];

        segment = dashCount;
        clipYaw = _clipReturnYaw;

        float returnProgress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_returnWindow.x, _returnWindow.y, normalizedTime));
        Vector3 returnPoint = GetDashPoint(dashCount, lastNode, _nodes[0], returnProgress);
        direction = _dashControlPoint - lastNode;
        return returnPoint;
    }

    // from → to 돌진 위의 progress(0~1) 지점. 한가운데에서 플레이어를 지나는 2차 곡선을 따른다
    private Vector3 GetDashPoint(int segment, Vector3 from, Vector3 to, float progress)
    {
        PrepareDashCurve(segment);

        return GetCurvePoint(from, to, progress);
    }

    private Vector3 GetCurvePoint(Vector3 from, Vector3 to, float progress)
    {
        float remain = 1f - progress;

        return (remain * remain * from) + (2f * remain * progress * _dashControlPoint) + (progress * progress * to);
    }

    // 돌진 하나의 곡선(조절점)과 플레이어에 처음 닿는 시점을 그 돌진에 처음 쓸 때 한 번 정한다.
    // 패링 포인트는 앞 돌진이 끝난 멈춤 동안 미리 정해 두어, 돌진이 시작되자마자 닿을 시점을 알 수 있게 한다
    private void PrepareDashCurve(int segment)
    {
        if (segment == _curveSegment) return;

        _curveSegment = segment;
        GetSegmentEnds(segment, out Vector3 from, out Vector3 to, out Vector2 window);
        _dashControlPoint = GetDashControlPoint(from, to);
        _impactNormalizedTime = FindImpactNormalizedTime(from, to, window);
    }

    // 돌진 번호의 출발 · 도착 지점과 클립 구간. 마지막 번호는 마지막 분신 자리에서 시작 위치로 돌아오는 복귀 돌진
    private void GetSegmentEnds(int segment, out Vector3 from, out Vector3 to, out Vector2 window)
    {
        int dashCount = Mathf.Min(_dashWindows.Length, _nodes.Count - 1);

        from = _nodes[Mathf.Min(segment, dashCount)];
        to = (segment < dashCount) ? _nodes[segment + 1] : _nodes[0];
        window = (segment < dashCount) ? _dashWindows[segment] : _returnWindow;
    }

    // 곡선을 따라가며 돌진 판정이 플레이어 몸에 처음 닿는 클립 정규화 시간을 찾는다. 끝까지 닿지 않으면 돌진 한가운데
    private float FindImpactNormalizedTime(Vector3 from, Vector3 to, Vector2 window)
    {
        if (!BossMove.TryGetPlayerPosition(out Vector3 playerPosition))
            return Mathf.Lerp(window.x, window.y, 0.5f);

        float hitDistance = _dashHitRadius + _targetBodyRadius;
        float hitDistanceSqr = hitDistance * hitDistance;

        for (int i = 0; i <= ImpactSampleCount; i++)
        {
            float t = (float)i / ImpactSampleCount;
            Vector3 offset = GetCurvePoint(from, to, Mathf.SmoothStep(0f, 1f, t)) - playerPosition;
            offset.y = 0f;

            if (offset.sqrMagnitude <= hitDistanceSqr)
                return Mathf.Lerp(window.x, window.y, t);
        }

        return Mathf.Lerp(window.x, window.y, 0.5f);
    }

    // 2차 곡선의 한가운데 = (from + 2 × 조절점 + to) / 4 이므로, 그 점이 지나갈 자리가 되도록 조절점을 정한다.
    // 지나갈 자리는 플레이어 몸을 뚫지 않도록 플레이어 옆 _dashPassDistance 거리 (곧은 경로가 원래 지나던 쪽).
    // 곧은 경로가 이미 그보다 가까이 지나가면 휘지 않고, 멀리 있어도 _dashHomingMaxOffset 까지만 휜다
    private Vector3 GetDashControlPoint(Vector3 from, Vector3 to)
    {
        var middle = Vector3.Lerp(from, to, 0.5f);

        if (_dashHomingMaxOffset <= 0f || !BossMove.TryGetPlayerPosition(out Vector3 playerPosition)) return middle;

        Vector3 fromPlayer = middle - playerPosition;
        fromPlayer.y = 0f;

        if (fromPlayer.magnitude <= _dashPassDistance) return middle;

        Vector3 passPoint = playerPosition + fromPlayer.normalized * _dashPassDistance;
        Vector3 toPass = passPoint - middle;
        toPass.y = 0f;

        return middle + (2f * Vector3.ClampMagnitude(toPass, _dashHomingMaxOffset));
    }

    // from → to 사이를 지나며 닿은 대상을 돌진 하나에 한 번씩 벤다. 벤 대상은 일괄 절단 목록에 더한다
    private void HitAlong(Vector3 from, Vector3 to)
    {
        Vector3 bottom = from + Vector3.up * DashHitHeight;
        Vector3 top = to + Vector3.up * DashHitHeight;

        int hitCount = Physics.OverlapCapsuleNonAlloc(bottom, top, _dashHitRadius, _dashHitColliders,
            DashTargetLayerMask, QueryTriggerInteraction.Ignore);

        Vector3 dashDirection = to - from;
        dashDirection.y = 0f;
        dashDirection = (dashDirection.sqrMagnitude > Mathf.Epsilon) ? dashDirection.normalized : BossMove.transform.forward;

        bool isReturn = IsReturnSegment(_currentSegment);
        bool isFinishReached = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _dashHitColliders[i];
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();

            if (damageable == null) continue;

            // 플레이어에 닿는 순간 이 돌진의 패링 창을 닫는다. 그 전에 패링했으면 플레이어는 베지 않고 일괄 절단 목록에도 넣지 않는다
            bool isPlayer = hit.gameObject.layer == Layers.Player;

            // 공격 범위 밖으로 나간 플레이어는 베지 않는다
            if (isPlayer && _isPlayerOutOfRange) continue;

            if (!_dashHitTargets.Add(damageable)) continue;

            // 플레이어에 닿은 돌진은 거의 멈춘 느린 연출을 끝낸다
            if (isPlayer)
                _resolvedSlowSegment = _currentSegment;

            if (isPlayer && CloseDashStrike())
            {
                // 복귀 돌진(마지막 공격)을 패링하면 일괄 절단도 받지 않는다
                if (isReturn)
                    _markedTargets.Remove(damageable);

                PlayImpactFeel(hit.bounds.center, _parryHitStopDuration, _dashShake, _parryShakeStrength, _parryZoomPunch);
                continue;
            }

            // 복귀 돌진은 따로 베지 않고, 플레이어에 닿는 순간 일괄 절단으로 한 번에 벤다 (마지막 공격은 한 번)
            if (isReturn)
            {
                if (!_markedTargets.Contains(damageable))
                    _markedTargets.Add(damageable);

                if (isPlayer)
                {
                    isFinishReached = true;
                    _finishContactTarget = damageable;
                    _finishContactDirection = dashDirection;
                }

                continue;
            }

            Vector3 hitPoint = hit.bounds.center;
            damageable.TakeDamage(new DamageInfo(_dashDamage, hitPoint, dashDirection, false, isParryable: isPlayer && IsParryPoint(_currentSegment)));

            if (!_markedTargets.Contains(damageable))
                _markedTargets.Add(damageable);

            if (_dualBladeVfx != null)
            {
                int rootMark = _vfxSpeed.MarkRoots();
                _dualBladeVfx.PlayHit(hitPoint, dashDirection);
                _vfxSpeed.CaptureSince(rootMark);
            }

            if (isPlayer)
                PlayImpactFeel(hitPoint, _hitStopDuration, _dashShake, _hitShakeStrength, _hitZoomPunch);
        }

        if (isFinishReached)
            Finish();
    }

    // 돌진 소리 : 분신 자리로 가는 돌진은 돌진 소리, 복귀 돌진은 마지막 돌진 소리와 복귀 소리를 겹쳐 낸다 (플레이어 쌍검 스킬과 같다)
    private void PlayDashSound(int segment)
    {
        Transform bossTransform = BossMove.transform;

        if (!IsReturnSegment(segment))
        {
            BossSound.Follow(_dualDashCue, bossTransform);
            return;
        }

        BossSound.Follow(_dualLastDashCue, bossTransform);
        BossSound.Follow(_dualReturnCue, bossTransform);
    }

    // 마지막 공격 : 돌진에 베인 대상 모두를 한꺼번에 절단한다. 복귀 돌진이 플레이어에 닿는 순간,
    // 닿지 않았으면 복귀가 끝날 때 한 번만 한다. 그 뒤 자세를 거두는 동작은 _finishRecoverSpeed 로 재생한다
    private void Finish()
    {
        if (_hasFinished) return;

        _hasFinished = true;
        CloseDashStrike();
        ApplyFinish();

        // 절단한 대상이 있으면 절단 소리를 내고, 가장 길게 멈추고 크게 흔들어 끝났다는 느낌을 준다
        if (_finishPoints.Count > 0)
        {
            BossSound.Play(_dualFinishCue, _finishPoints[0]);
            PlayImpactFeel(_finishPoints[0], _finishHitStopDuration, _finishShake, _finishShakeStrength, _finishZoomPunch);
        }
    }

    // 닿는 순간의 손맛 : 보스(와 보스 이펙트)만 잠깐 멈추고, 카메라를 흔들고, 순간 줌인한다. 플레이어는 멈추지 않는다
    private void PlayImpactFeel(Vector3 position, float freezeDuration, CameraShakePreset shake, float shakeStrength,
        float zoomPunch)
    {
        if (freezeDuration > 0f)
        {
            _bossFreezeEndTime = Mathf.Max(_bossFreezeEndTime, Time.unscaledTime + freezeDuration);
            SetBossDashSpeed(0f);
        }

        if (shake != null && shakeStrength > 0f)
            shake.Play(position, shakeStrength);

        if (_playerCamera != null && zoomPunch > 0f)
            _playerCamera.PlayZoomPunch(zoomPunch);
    }

    // 지금 패링 포인트의 패링 창을 닫고, 그 돌진은 다시 느리게 하지 않는다. 창이 열려 있는 동안 플레이어가 패링했으면 true
    private bool CloseDashStrike()
    {
        if (!_isDashStrikeOpen) return false;

        _isDashStrikeOpen = false;
        _resolvedSlowSegment = _strikeSegment;
        return EndParryableStrike();
    }

    // 복귀 순간 돌진에 베인 대상 모두에게 큰 피해를 한꺼번에 준다.
    // 복귀 돌진에 닿은 플레이어는 보스가 다가온 쪽에서 맞으므로 보스를 보고 가드하면 막히고, 복귀 돌진이 패링 포인트면 빨강 공격으로 준다
    private void ApplyFinish()
    {
        _finishPoints.Clear();

        foreach (IDamageable target in _markedTargets)
        {
            if (target is not Component component || component == null) continue;

            bool isContactTarget = target == _finishContactTarget && _finishContactDirection.sqrMagnitude > Mathf.Epsilon;
            Vector3 direction = isContactTarget ? _finishContactDirection : GetFinishDirection(component.transform.position);
            Vector3 hitPoint = component.transform.position + Vector3.up * FinishHitHeight;

            target.TakeDamage(new DamageInfo(_finishDamage, hitPoint, direction, false,
                isParryable: isContactTarget && IsParryPoint(_currentSegment)));
            _finishPoints.Add(hitPoint);
        }

        if (_dualBladeVfx != null && _finishPoints.Count > 0)
        {
            int rootMark = _vfxSpeed.MarkRoots();
            _dualBladeVfx.PlayFinish(_finishPoints);
            _vfxSpeed.CaptureSince(rootMark);
        }
    }

    // 복귀 돌진에 닿지 않은 대상이 맞는 방향 : 지금 보스 자리에서 대상 쪽 (보스를 보고 가드하면 막힌다)
    private Vector3 GetFinishDirection(Vector3 targetPosition)
    {
        Vector3 toTarget = targetPosition - BossMove.transform.position;
        toTarget.y = 0f;

        return (toTarget.sqrMagnitude > Mathf.Epsilon) ? toTarget.normalized : BossMove.transform.forward;
    }

    // ==========================
    // 공통
    // ==========================
    private IEnumerator TurnToPlayer()
    {
        float endTime = Time.time + _turnDuration;

        while (Time.time < endTime)
        {
            BossMove.LookAtPlayer();
            yield return null;
        }
    }

    private IEnumerator WaitUntilState(int stateHash)
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Animator.GetCurrentAnimatorStateInfo(0).shortNameHash != stateHash && Time.time < timeoutTime)
        {
            yield return null;
        }
    }

    private Vector3 GetFlatDirectionToPlayer()
    {
        Transform bossTransform = BossMove.transform;

        if (BossMove.TryGetPlayerPosition(out Vector3 playerPosition))
        {
            var toPlayer = Vector3.ProjectOnPlane(playerPosition - bossTransform.position, Vector3.up);

            if (toPlayer.sqrMagnitude > Mathf.Epsilon)
                return toPlayer.normalized;
        }

        return bossTransform.forward;
    }
}
