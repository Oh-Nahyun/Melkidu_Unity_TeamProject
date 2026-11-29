using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 보스 패턴 9 : 플레이어 스킬 모방 (2페이즈 전용)
// 플레이어가 지금 든 무기의 스킬을 같은 애니메이션·같은 수치·같은 연출로 따라 쓴다.
// - 한손검 스킬 : 360도 회전 베기 → 도약 내려찍기 (PlayerSkill 과 같은 클립·판정, 클립의 애니메이션 이벤트로 타격)
// - 쌍검 스킬 : 플레이어 둘레 분신 자리로 4번 돌진하며 베고 제자리로 돌아온 뒤, 벤 대상을 한꺼번에 절단 (PlayerDualBladeSkill 과 같은 경로·타이밍).
//   분신 자리는 플레이어 쌍검 스킬이 보스·엘리트를 노릴 때처럼 대상(플레이어) 둘레 오각별 꼭짓점이다.
//   오각별 선은 대상 옆을 비켜 가므로, 돌진마다 시작 순간의 플레이어 위치를 한가운데에서 지나도록 경로를 휜다 (복귀 돌진 포함).
//   분신은 보스 모습 그대로 세우고, 보스가 닿으면 플레이어 분신처럼 몸 모양대로 타 없어진다 (BossCloneVfx).
//   분신이 나타날 때부터 일괄 절단까지 플레이어 카메라와 몸을 돌진이 오는 쪽(보스)으로 돌려 붙잡아 둔다.
//   스킬 시작은 패턴 8 처럼 몸의 붉은 기운과 양손 칼의 빨간 연기로 알린다. 돌진은 기본적으로 패링할 수 없고,
//   정해 둔 패링 포인트 돌진만 빨강 칼날 섬광과 함께 패링 창을 연다.
//   패링 포인트에서만 게임을 느리게 한다 : 보스가 앞 분신 자리에 서는 순간부터 그 돌진이 플레이어에 닿거나 패링될 때까지.
//   패링한 돌진은 플레이어를 베지 않고, 베이지 않으면 마지막 일괄 절단도 받지 않는다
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

    [Header("쌍검 스킬 : 패링 포인트 (패링할 수 있는 돌진 번호. 0~3 돌진, 4 복귀). 돌진 간격(약 0.17초)이 플레이어 재패링 잠금(0.3초)보다 짧으므로 한 칸 이상 띄워 고른다")]
    [SerializeField] private int[] _parryPointSegments = { 1, 4 };

    [Header("쌍검 스킬 : 패링 포인트에서만 거는 게임 속도 (0~1). 앞 돌진이 끝나 보스가 분신 자리에 선 순간부터, 그 돌진이 플레이어에 닿거나 패링될 때까지")]
    [SerializeField, Range(0.05f, 1f)] private float _dashSlowScale = 0.2f;

    [Header("쌍검 스킬 : 플레이어 카메라 · 몸을 돌진이 오는 쪽(보스)으로 돌려 붙잡아 둘지 (마우스로 돌릴 수 없다), 따라 도는 시간 (초, 실제 시간)")]
    [SerializeField] private bool _focusCameraOnDash = true;

    [SerializeField, Min(0.01f)] private float _dashFacingSmoothTime = 0.1f;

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
    /// 돌진하는 동안 매 프레임 거는 느린 연출 · 카메라 붙잡기 요청의 수명 (초, 실제 시간). 패턴이 끝나거나 끊기면 이 시간 안에 저절로 풀린다
    /// </summary>
    private const float DashSlowRequestLifetime = 0.05f;

    private const float NormalTimeScale = 1f;

    // 플레이어 : 지금 든 무기를 알려 주는 쌍검 상태, 돌진 동안 보스 쪽으로 돌려 둘 카메라 · 몸
    private PlayerDualBlade _playerDualBlade;
    private PlayerCamera _playerCamera;
    private Transform _player;

    // 쌍검 돌진 동안 플레이어와 부딪히지 않게 할 보스 몸 충돌체, 지금 충돌을 끄고 있는지
    private CharacterController _playerController;
    private readonly List<Collider> _bossBodyColliders = new List<Collider>();
    private bool _isIgnoringPlayerCollision;

    // 플레이어 카메라 · 몸을 돌진이 오는 쪽으로 돌리는 중인 방향 (도)과 그 회전 속도
    private float _dashFacingYaw;
    private float _dashFacingYawVelocity;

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

    // 쌍검 스킬 경로 : _nodes[0] 은 시작 위치, 1~4 는 분신 자리. 복귀는 시작 위치로 돌아온다
    private readonly List<Vector3> _nodes = new List<Vector3>();
    private readonly List<Pose> _clonePoses = new List<Pose>();
    private readonly Collider[] _dashHitColliders = new Collider[DashHitBufferSize];
    private readonly HashSet<IDamageable> _dashHitTargets = new HashSet<IDamageable>();
    private readonly List<IDamageable> _markedTargets = new List<IDamageable>();
    private readonly List<Vector3> _finishPoints = new List<Vector3>();

    private int _currentSegment;
    private Vector3 _plannedPosition;

    // 지금 돌진의 곡선 조절점과 그 돌진 번호 (돌진을 시작할 때 플레이어 위치로 한 번 정한다)
    private Vector3 _dashControlPoint;
    private int _curveSegment;
    private bool _hasFinished;

    // 지금 패링 포인트의 패링 공격이 진행 중인지 (빨강 예고부터, 돌진이 플레이어를 지나 베거나 끝나면 닫는다)
    private bool _isDashStrikeOpen;

    // 패링 공격을 건 돌진 번호, 이미 끝나 다시 느리게 하지 않을 돌진 번호
    private int _strikeSegment;
    private int _resolvedParrySegment;

    // GameTimeController 가 없어 Time.timeScale 을 직접 늦추고 있는지
    private bool _isSettingTimeScaleDirectly;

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
        Animator.SetFloat(SkillCopyDualSpeedHash, 1f);

        _isOneHandSkillActive = false;
        CloseDashStrike();
        ReleaseDashSlow();
        SetPlayerCollisionIgnored(false);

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
    // isDualBlade 면 몸에 붉은 기운도 맥동시키고 양손 칼 모두에서 뿜는다 (예고음은 한 번만). 한손검 스킬은 연기만 쓴다
    private void PlaySkillStartWarning(bool isDualBlade)
    {
        SmokeWeapon();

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
        if (!_isOneHandSkillActive || _oneHandVfx == null) return;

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
    }

    // 플레이어 카메라 연출용 이벤트라 보스는 쓰지 않는다 (받는 곳이 없으면 콘솔 오류가 나므로 받아만 둔다)
    public void OnSkillCameraWide()
    {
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
        _isDashStrikeOpen = false;
        _strikeSegment = -1;
        _resolvedParrySegment = -1;
        _markedTargets.Clear();
        _dashHitTargets.Clear();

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

        PlaySkillStartWarning(true);

        // 분신이 나타나는 순간부터 플레이어 카메라 · 몸이 보스 쪽으로 돌기 시작한다
        BeginDashFacing();
        float summonEndTime = Time.time + _summonHoldTime;

        while (Time.time < summonEndTime)
        {
            HoldDashFacing();
            UpdateParryPointSlow(0f);
            yield return null;
        }

        Animator.SetFloat(SkillCopyDualSpeedHash, 1f);

        yield return FollowDashPath();
    }

    private IEnumerator FollowDashPath()
    {
        float timeoutTime = Time.time + _maxStepWaitTime;

        while (Time.time < timeoutTime)
        {
            AnimatorStateInfo stateInfo = Animator.GetCurrentAnimatorStateInfo(0);

            if (stateInfo.shortNameHash != SkillCopyDualDashStateHash) yield break;

            MoveAlongPath(stateInfo.normalizedTime);

            if (!_hasFinished && stateInfo.normalizedTime >= _returnWindow.y)
            {
                _hasFinished = true;
                CloseDashStrike();
                ReleaseDashSlow();
                ApplyFinish();
            }

            if (!_hasFinished)
            {
                HoldDashFacing();
                UpdateParryPointSlow(stateInfo.normalizedTime);
            }

            yield return null;
        }
    }

    // 지금 플레이어 카메라 방향에서부터 보스 쪽으로 돌리기 시작한다
    private void BeginDashFacing()
    {
        _dashFacingYawVelocity = 0f;
        _dashFacingYaw = (_playerCamera != null) ? _playerCamera.YawAngle : (_player != null ? _player.eulerAngles.y : 0f);
    }

    // 분신이 나타날 때부터 일괄 절단까지 : 플레이어 카메라와 몸을 돌진이 오는 쪽(보스)으로 부드럽게 돌려 붙잡아 둔다.
    // 패링은 보스가 플레이어 몸 앞쪽에 있어야 받아지므로 (PlayerParry 의 막는 각도) 카메라뿐 아니라 몸도 돌린다.
    // 카메라는 연출이 끝나도 마지막으로 돌린 방향에 그대로 둔다 (원래 시점으로 되돌아가면 다시 보스를 잃는다)
    private void HoldDashFacing()
    {
        if (!_focusCameraOnDash || _player == null) return;

        Vector3 toBoss = BossMove.transform.position - _player.position;
        toBoss.y = 0f;

        if (toBoss.sqrMagnitude <= Mathf.Epsilon) return;

        // 느린 연출 중에도 같은 빠르기로 돌도록 실제 시간으로 따라간다
        float targetYaw = Quaternion.LookRotation(toBoss).eulerAngles.y;
        _dashFacingYaw = Mathf.SmoothDampAngle(_dashFacingYaw, targetYaw, ref _dashFacingYawVelocity, _dashFacingSmoothTime,
            Mathf.Infinity, Time.unscaledDeltaTime);

        var facing = Quaternion.Euler(0f, _dashFacingYaw, 0f);
        _player.rotation = facing;

        if (_playerCamera != null)
            _playerCamera.LookTowards(facing * Vector3.forward);
    }

    // 다음(또는 지금) 돌진이 패링 포인트이고 아직 끝나지 않았으면 빨강 예고를 띄우고 느리게 한다. 그 밖에는 원래 속도로 둔다.
    // 느린 연출은 짧게 끝나는 요청을 매 프레임 다시 거는 방식이라, 요청을 멈추면 곧 원래 속도로 돌아온다
    private void UpdateParryPointSlow(float normalizedTime)
    {
        int segment = GetUpcomingSegment(normalizedTime);

        if (!IsParryPoint(segment) || segment == _resolvedParrySegment)
        {
            ReleaseDashSlow();
            return;
        }

        WarnParryPoint(segment);
        ApplyDashSlow();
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

    private bool IsParryPoint(int segment)
    {
        return segment >= 0 && _parryPointSegments != null && Array.IndexOf(_parryPointSegments, segment) >= 0;
    }

    // 패링 포인트 돌진에 빨강 예고를 한 번 띄운다. 패링 창은 그 돌진이 실제로 시작될 때 연다 (StartDashSegment)
    private void WarnParryPoint(int segment)
    {
        if (_strikeSegment == segment) return;

        CloseDashStrike();
        _strikeSegment = segment;
        BeginParryableStrike();
        _isDashStrikeOpen = true;
    }

    // 게임 속도는 GameTimeController 에 요청한다. 없는 씬(보스 테스트 씬 등)에서만 Time.timeScale 을 직접 바꾸고,
    // 일괄 절단이나 패턴이 끊길 때 ReleaseDashSlow 로 되돌린다. 일시정지 · 히트 스톱처럼 이미 더 느리면 건드리지 않는다
    private void ApplyDashSlow()
    {
        if (_dashSlowScale >= NormalTimeScale) return;

        GameTimeController time = GameTimeController.Instance;

        if (time != null)
        {
            time.SlowMotion(_dashSlowScale, DashSlowRequestLifetime);
            return;
        }

        if (Time.timeScale < _dashSlowScale) return;

        Time.timeScale = _dashSlowScale;
        _isSettingTimeScaleDirectly = true;
    }

    private void ReleaseDashSlow()
    {
        if (!_isSettingTimeScaleDirectly) return;

        _isSettingTimeScaleDirectly = false;

        // 그사이 일시정지 등 다른 스크립트가 속도를 바꿨으면 그대로 둔다
        if (Mathf.Approximately(Time.timeScale, _dashSlowScale))
            Time.timeScale = NormalTimeScale;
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
                _cloneVfx.BurnClone(_currentSegment);

            // 돌진 사이 멈춤(-1)에서 넘어올 때는 닫지 않는다 : 그사이 다음 패링 포인트의 예고를 이미 띄웠을 수 있다
            if (_currentSegment >= 0)
                CloseDashStrike();

            _currentSegment = segment;
            _dashHitTargets.Clear();

            if (segment >= 0)
                StartDashSegment(segment, direction, clipYaw);
        }

        if (segment >= 0)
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

        // 패링 포인트 돌진이면 패링 창을 바로 연다. 돌진이 짧아 (0.1 초 안팎) 타격 직전에 여는 대신 돌진 내내 열어 둔다
        if (IsParryPoint(segment))
        {
            WarnParryPoint(segment);
            TickParryableStrike(0f);
        }

        if (_dualBladeVfx == null) return;

        Vector3 to = (segment + 1 < _nodes.Count) ? _nodes[segment + 1] : _nodes[0];
        _dualBladeVfx.PlayDash(bossTransform.position, to);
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
        if (segment != _curveSegment)
        {
            _curveSegment = segment;
            _dashControlPoint = GetDashControlPoint(from, to);
        }

        float remain = 1f - progress;

        return (remain * remain * from) + (2f * remain * progress * _dashControlPoint) + (progress * progress * to);
    }

    // 2차 곡선의 한가운데 = (from + 2 × 조절점 + to) / 4 이므로, 그 점이 플레이어 위치가 되도록 조절점을 정한다.
    // 플레이어가 곧은 경로에서 _dashHomingMaxOffset 보다 멀리 있으면 그만큼만 휜다
    private Vector3 GetDashControlPoint(Vector3 from, Vector3 to)
    {
        var middle = Vector3.Lerp(from, to, 0.5f);

        if (_dashHomingMaxOffset <= 0f || !BossMove.TryGetPlayerPosition(out Vector3 playerPosition)) return middle;

        Vector3 toPlayer = playerPosition - middle;
        toPlayer.y = 0f;

        return middle + (2f * Vector3.ClampMagnitude(toPlayer, _dashHomingMaxOffset));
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

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = _dashHitColliders[i];
            IDamageable damageable = hit.GetComponentInParent<IDamageable>();

            if (damageable == null || !_dashHitTargets.Add(damageable)) continue;

            // 플레이어에 닿는 순간 이 돌진의 패링 창을 닫는다. 그 전에 패링했으면 플레이어는 베지 않고 일괄 절단 목록에도 넣지 않는다
            bool isPlayer = hit.gameObject.layer == Layers.Player;

            if (isPlayer && CloseDashStrike()) continue;

            Vector3 hitPoint = hit.bounds.center;
            damageable.TakeDamage(new DamageInfo(_dashDamage, hitPoint, dashDirection, false, isParryable: isPlayer && IsParryPoint(_currentSegment)));

            if (!_markedTargets.Contains(damageable))
                _markedTargets.Add(damageable);

            if (_dualBladeVfx != null)
                _dualBladeVfx.PlayHit(hitPoint, dashDirection);
        }
    }

    // 지금 패링 포인트의 패링 창을 닫고, 그 돌진은 다시 느리게 하지 않는다. 창이 열려 있는 동안 플레이어가 패링했으면 true
    private bool CloseDashStrike()
    {
        if (!_isDashStrikeOpen) return false;

        _isDashStrikeOpen = false;
        _resolvedParrySegment = _strikeSegment;
        return EndParryableStrike();
    }

    // 복귀 순간 돌진에 베인 대상 모두에게 큰 피해를 한꺼번에 준다
    private void ApplyFinish()
    {
        _finishPoints.Clear();

        foreach (IDamageable target in _markedTargets)
        {
            if (target is not Component component || component == null) continue;

            Vector3 toTarget = component.transform.position - _nodes[0];
            toTarget.y = 0f;

            Vector3 direction = (toTarget.sqrMagnitude > Mathf.Epsilon) ? toTarget.normalized : BossMove.transform.forward;
            Vector3 hitPoint = component.transform.position + Vector3.up * FinishHitHeight;

            target.TakeDamage(new DamageInfo(_finishDamage, hitPoint, direction, false));
            _finishPoints.Add(hitPoint);
        }

        if (_dualBladeVfx != null && _finishPoints.Count > 0)
            _dualBladeVfx.PlayFinish(_finishPoints);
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
