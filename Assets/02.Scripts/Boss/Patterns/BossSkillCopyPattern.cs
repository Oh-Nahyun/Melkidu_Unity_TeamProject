using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 보스 패턴 9 : 플레이어 스킬 모방 및 잠금 (2페이즈 전용)
// 플레이어가 지금 든 무기의 스킬을 같은 애니메이션·같은 수치·같은 연출로 따라 쓰고, 그 스킬을 플레이어가 일정 시간 못 쓰게 잠근다.
// - 한손검 스킬 : 360도 회전 베기 → 도약 내려찍기 (PlayerSkill 과 같은 클립·판정, 클립의 애니메이션 이벤트로 타격)
// - 쌍검 스킬 : 플레이어 둘레 분신 자리로 4번 돌진하며 베고 제자리로 돌아온 뒤, 벤 대상을 한꺼번에 절단 (PlayerDualBladeSkill 과 같은 경로·타이밍).
//   분신은 보스 모습 그대로 세운다 (BossCloneVfx)
// 보스는 2페이즈에 쌍검을 들고 있으므로 한손검 스킬도 쌍검을 든 채로 쓴다.
// 잠금은 플레이어 쪽 ISkillLockable 에 알리고, UI 를 위해 SkillLocked / SkillUnlocked 이벤트도 낸다.
public class BossSkillCopyPattern : BossPatternBase
{
    [Header("모방한 스킬을 플레이어가 못 쓰게 잠가 두는 시간 (초)")]
    [SerializeField, Min(0f)] private float _lockDuration = 15f;

    [Header("한손검 스킬 : 시작 전에 플레이어 쪽으로 몸을 돌리는 시간 (초)")]
    [SerializeField, Min(0f)] private float _turnDuration = 0.25f;

    [Header("한손검 스킬 : 회전 베기 피해와 반지름 (m). PlayerSkill 과 같은 값, 패링 불가(보라 예고)")]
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

    [Header("쌍검 스킬 : 플레이어 둘레 분신 자리 각도 (보스 → 플레이어 방향 기준, 도)")]
    [SerializeField] private float[] _cloneAngles = { 0f, 165f, -15f, 150f };

    [Header("쌍검 스킬 : 플레이어 몸 반지름과, 그 바깥으로 분신을 두는 거리 (m)")]
    [SerializeField, Min(0f)] private float _targetBodyRadius = 0.4f;

    [SerializeField, Min(0f)] private float _clonePadding = 2.5f;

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

    [Header("쌍검 스킬 : 돌진 피해와 판정 반지름 (m), 복귀 순간 일괄 절단 피해. 패링 불가(보라 예고)")]
    [SerializeField, Min(0f)] private float _dashDamage = 8f;

    [SerializeField, Min(0f)] private float _dashHitRadius = 1.3f;
    [SerializeField, Min(0f)] private float _finishDamage = 30f;

    [Header("한 단계를 기다리는 최대 시간 (초)")]
    [SerializeField] private float _maxStepWaitTime = 5f;

    /// <summary>
    /// 스킬이 잠겼을 때 / 풀렸을 때 알리는 액션 (UI 잠금 표시 등)
    /// </summary>
    public event Action<PlayerSkillSlot> SkillLocked;

    public event Action<PlayerSkillSlot> SkillUnlocked;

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
    /// 잠금을 관리하는 스킬 종류 수
    /// </summary>
    private static readonly int SkillSlotCount = Enum.GetValues(typeof(PlayerSkillSlot)).Length;

    // 플레이어 : 지금 든 무기를 알려 주는 쌍검 상태, 스킬 잠금을 받는 쪽(없으면 이벤트만 낸다)
    private PlayerDualBlade _playerDualBlade;
    private ISkillLockable _lockTarget;
    private BossHealth _bossHealth;

    // 플레이어와 같은 연출 (보스에 붙여 둔 플레이어 스킬 연출 컴포넌트, 없으면 연출 없이 판정만).
    // 쌍검 스킬의 분신만은 보스 모습 그대로 세우는 보스 분신 연출을 쓴다
    private PlayerSkillVfx _oneHandVfx;
    private PlayerDualBladeSkillVfx _dualBladeVfx;
    private BossCloneVfx _cloneVfx;

    // 스킬별 잠금 여부와 풀리는 시각
    private readonly bool[] _isLocked = new bool[SkillSlotCount];
    private readonly float[] _unlockTimes = new float[SkillSlotCount];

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
    private bool _hasFinished;

    /// <summary>
    /// 보스가 마지막으로 모방한 스킬
    /// </summary>
    public PlayerSkillSlot LastCopiedSlot { get; private set; }

    protected override void Awake()
    {
        base.Awake();

        _bossHealth = GetComponentInParent<BossHealth>();
        _oneHandVfx = GetComponentInParent<PlayerSkillVfx>();
        _dualBladeVfx = GetComponentInParent<PlayerDualBladeSkillVfx>();
        _cloneVfx = GetComponentInParent<BossCloneVfx>();

        var player = GameObject.FindWithTag("Player");

        if (player == null) return;

        _playerDualBlade = player.GetComponentInChildren<PlayerDualBlade>();
        _lockTarget = player.GetComponentInChildren<ISkillLockable>();
    }

    private void OnEnable()
    {
        if (_bossHealth != null)
            _bossHealth.Defeated += UnlockAll;
    }

    private void OnDisable()
    {
        if (_bossHealth != null)
            _bossHealth.Defeated -= UnlockAll;

        UnlockAll();
    }

    // 잠근 시간이 지난 스킬을 푼다
    private void Update()
    {
        for (int i = 0; i < SkillSlotCount; i++)
        {
            if (_isLocked[i] && Time.time >= _unlockTimes[i])
                Unlock((PlayerSkillSlot)i);
        }
    }

    // slot 스킬이 지금 잠겨 있는지
    public bool IsSkillLocked(PlayerSkillSlot slot)
    {
        return _isLocked[(int)slot];
    }

    // slot 스킬이 풀리기까지 남은 시간 (초). 잠겨 있지 않으면 0
    public float GetLockRemainingTime(PlayerSkillSlot slot)
    {
        int index = (int)slot;

        return _isLocked[index] ? Mathf.Max(0f, _unlockTimes[index] - Time.time) : 0f;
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
        Lock(slot);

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

        if (_oneHandVfx != null)
            _oneHandVfx.EndSkill();

        if (_cloneVfx != null)
            _cloneVfx.VanishAll();

        // 쌍검 스킬 동안 꺼 둔 루트 모션도 Stop 이 원래대로 돌린다
        BossMove.Stop();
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
    // 잠금
    // ==========================
    // 모방한 스킬을 잠근다. 이미 잠겨 있으면 풀리는 시각만 다시 미룬다
    private void Lock(PlayerSkillSlot slot)
    {
        int index = (int)slot;
        _unlockTimes[index] = Time.time + _lockDuration;

        if (_isLocked[index]) return;

        _isLocked[index] = true;

        if (_lockTarget != null)
            _lockTarget.LockSkill(slot);

        SkillLocked?.Invoke(slot);
        Debug.Log($"[{nameof(BossSkillCopyPattern)}] {slot} 스킬 모방 - 플레이어 스킬 {_lockDuration}초 잠금");
    }

    private void Unlock(PlayerSkillSlot slot)
    {
        int index = (int)slot;

        if (!_isLocked[index]) return;

        _isLocked[index] = false;

        if (_lockTarget != null)
            _lockTarget.UnlockSkill(slot);

        SkillUnlocked?.Invoke(slot);
        Debug.Log($"[{nameof(BossSkillCopyPattern)}] {slot} 스킬 잠금 해제");
    }

    // 보스가 죽거나 사라지면 잠근 스킬을 모두 돌려준다
    private void UnlockAll()
    {
        for (int i = 0; i < SkillSlotCount; i++)
        {
            Unlock((PlayerSkillSlot)i);
        }
    }

    // ==========================
    // 한손검 스킬 : 회전 베기 → 도약 내려찍기
    // ==========================
    private IEnumerator RunOneHandSkill()
    {
        yield return TurnToPlayer();

        // 회전 베기는 패링할 수 없는 보라 예고, 이어지는 내려찍기는 빨강 예고(패링 가능)로 알린다
        FlashWeapon(BossTelegraphType.Unparryable);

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

        FlashWeapon(BossTelegraphType.Unparryable);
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
        _plannedPosition = _nodes[0];
        _hasFinished = false;
        _markedTargets.Clear();
        _dashHitTargets.Clear();

        // 이동은 클립의 루트 모션 대신 경로를 따라간다
        Animator.applyRootMotion = false;
        Animator.SetFloat(SkillCopyDualSpeedHash, 0f);
        Animator.SetTrigger(UseSkillCopyDualHash);

        yield return WaitUntilState(SkillCopyDualDashStateHash);

        // 첫 자세로 멈춘 채 분신을 보여 준다. 돌진은 패링할 수 없는 보라 예고로 알린다
        if (_cloneVfx != null)
            _cloneVfx.SummonClones(_clonePoses);

        FlashWeapon(BossTelegraphType.Unparryable);
        FlashWeapon(BossTelegraphType.Unparryable, true);

        yield return new WaitForSeconds(_summonHoldTime);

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
                ApplyFinish();
            }

            yield return null;
        }
    }

    // 분신 자리는 플레이어를 둘러싼 원 위에 둔다. 연속한 두 자리가 거의 마주 보고 있어 돌진마다 플레이어를 가로지른다
    private void BuildPath(Vector3 start, Vector3 forward)
    {
        _nodes.Clear();
        _nodes.Add(start);

        Vector3 center = start + forward;

        if (BossMove.TryGetPlayerPosition(out Vector3 playerPosition))
            center = new Vector3(playerPosition.x, start.y, playerPosition.z);

        float distance = _targetBodyRadius + _clonePadding;

        foreach (float angle in _cloneAngles)
        {
            Vector3 node = center + Quaternion.Euler(0f, angle, 0f) * forward * distance;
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
            // 돌진 하나가 끝나면 그 도착점의 분신이 연기로 사라진다
            if (_currentSegment >= 0 && _cloneVfx != null)
                _cloneVfx.VanishClone(_currentSegment);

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
            direction = _nodes[i + 1] - _nodes[i];
            clipYaw = (i < _clipDashYaws.Length) ? _clipDashYaws[i] : 0f;

            float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(window.x, window.y, normalizedTime));
            return Vector3.Lerp(_nodes[i], _nodes[i + 1], progress);
        }

        Vector3 lastNode = _nodes[dashCount];

        if (normalizedTime < _returnWindow.x) return lastNode;
        if (normalizedTime > _returnWindow.y) return _nodes[0];

        segment = dashCount;
        direction = _nodes[0] - lastNode;
        clipYaw = _clipReturnYaw;

        float returnProgress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_returnWindow.x, _returnWindow.y, normalizedTime));
        return Vector3.Lerp(lastNode, _nodes[0], returnProgress);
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

            Vector3 hitPoint = hit.bounds.center;
            damageable.TakeDamage(new DamageInfo(_dashDamage, hitPoint, dashDirection, false));

            if (!_markedTargets.Contains(damageable))
                _markedTargets.Add(damageable);

            if (_dualBladeVfx != null)
                _dualBladeVfx.PlayHit(hitPoint, dashDirection);
        }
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
