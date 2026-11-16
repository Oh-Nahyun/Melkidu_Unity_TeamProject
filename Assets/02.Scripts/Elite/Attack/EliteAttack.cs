using System;
using System.Collections.Generic;
using PixPlays.ElementalVFX;
using UnityEngine;
using UnityEngine.Serialization;

// 엘리트의 공격 판정.
// 공격 클립에 심은 애니메이션 이벤트(AnimEvent_HitOn / AnimEvent_HitOff)가 판정 창을 열고 닫는다.
// 공격 목록은 11.ScriptableObjects/Elite/Attack 폴더의 EliteAttackData 에셋으로 자동으로 채워진다(EliteAttackDataCollector).
// Animator 와 같은 오브젝트(엘리트 루트)에 있어야 이벤트를 받을 수 있다.
[RequireComponent(typeof(EliteRig))]
public class EliteAttack : MonoBehaviour
{
    // 지금 처리 중인 HitOn 이벤트 자신을 다음 타격으로 잡지 않기 위한 여유 시간(초).
    private const float NextHitEpsilon = 0.02f;

    public enum AttackShape
    {
        Unset = 0,
        ForwardCircle = 1,
        AroundSelf = 2,
        Projectile = 3,

        // 정면으로 뻗는 직선(빔). Distance 에서 시작해 ProjectileRange 길이, Radius 반폭의 캡슐로 판정한다.
        Line = 4,

        // 낫 궤적. 판정 창 동안 낫이 실제로 지나간 자리에 있는 대상이 그 순간 맞는다(EliteWeaponTrace).
        // Distance / Radius / Height 는 쓰지 않고, 바닥 예고도 그리지 않는다.
        WeaponTrace = 5,

        // 정면 부채꼴. Distance 지점(효과가 시작되는 곳)을 꼭짓점으로, Radius 길이와 FanAngle 각도로 펼쳐진 범위를 판정한다.
        Fan = 6,
    }

    // 땅 속성 효과와 손에서 던지는 투사체가 시작되는 위치.
    public enum VfxAnchor
    {
        // 판정 중심 바로 아래 지면. 범위 공격(AroundSelf 는 엘리트 발밑).
        HitCenter = 0,

        // 엘리트 발밑.
        Self = 1,

        // 왼손 무기 소켓. 무기를 쥔 오른손 대신 왼손으로 시전하는 공격에 쓴다.
        LeftHand = 2,

        // 무기(낫) 자루 끝.
        WeaponTip = 3,
    }

    [Header("공격 데이터")]
    [Tooltip("공격 데이터(EliteAttackData) 목록. 11.ScriptableObjects/Elite/Attack 폴더의 에셋이 이름 순으로 자동으로 들어간다. 직접 고치지 않는다.")]
    [SerializeField] private EliteAttackData[] _attacks = Array.Empty<EliteAttackData>();

    [Header("판정")]
    [Tooltip("맞는 대상 레이어. 기본값은 Player.")]
    [SerializeField] private LayerMask _targetMask = 1 << Layers.Player;

    [Header("효과 기준점")]
    [Tooltip("왼손 시전 위치 (hand_l/weapon_l). VfxSource 가 LeftHand 인 공격이 쓴다.")]
    [SerializeField] private Transform _leftHandAnchor;

    [Tooltip("무기 끝 위치 (weapon_r/Scythe/WeaponTip). VfxSource 가 WeaponTip 인 공격이 쓴다.")]
    [FormerlySerializedAs("_swordTipAnchor")]
    [SerializeField] private Transform _weaponTipAnchor;

    [Header("낫 궤적 판정")]
    [Tooltip("낫 위의 궤적 기준점. 손잡이 → 자루 끝 → 날 끝 순서로 넣는다. 공격 형태가 WeaponTrace 인 공격이 쓴다.")]
    [SerializeField] private Transform[] _tracePoints = Array.Empty<Transform>();

    [Tooltip("궤적 판정 두께의 절반 (m). 낫이 지나간 자리에서 좌우로 이만큼 넓게 맞는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _traceRadius = 0.5f;

    [Tooltip("엘리트 발밑 기준으로 이 높이(m)보다 위로 지나가는 구간은 판정하지 않는다. 낫을 머리 위로 들어 올리는 준비 동작을 빼기 위한 값이다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _traceMaxHeight = 5f;

    [Tooltip("발밑보다 아래로 판정을 늘리는 여유 (m). 대상이 조금 낮은 곳에 서 있어도 맞는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _traceGroundMargin = 0.5f;

    // 공격 클립 하나의 타격 시각표. 클립의 AnimEvent_HitOn 이벤트에서 읽는다.
    private readonly struct HitTimeline
    {
        // 타격 판정이 열리는 시각 (클립 시간, 초). 빠른 순서로 들어 있다.
        public readonly float[] HitTimes;
        public readonly float ClipLength;

        public HitTimeline(float[] hitTimes, float clipLength)
        {
            HitTimes = hitTimes;
            ClipLength = clipLength;
        }
    }

    private readonly Dictionary<int, EliteAttackData> _attackByState = new Dictionary<int, EliteAttackData>();

    // 공격 상태별 타격 시각표. 클립의 이벤트 배열은 읽을 때마다 복사되므로 상태에 처음 들어갈 때 한 번만 읽어 둔다.
    private readonly Dictionary<int, HitTimeline> _timelineByState = new Dictionary<int, HitTimeline>();

    // 공격 인덱스별 애니메이터 상태(트리거) 해시. StateName 에서 한 번만 만든다.
    private int[] _stateHashes = Array.Empty<int>();

    private EliteRig _rig;
    private Animator _animator;
    private EliteAttackData _current;
    private int _attackStateHash;
    private bool _hitWindowOpen;
    private bool _parriedThisWindow;

    // 낫 궤적 판정. 판정 창이 열려 있는 동안 LateUpdate 에서 낫이 지나간 자리를 검사한다.
    private EliteWeaponTrace _trace;

    // 이번 판정 창에서 낫이 이미 대상에 닿았는지. 맞은 뒤에는 같은 타격을 패링할 수 없다.
    private bool _traceHitLanded;

    // 이번 판정 창에서 함께 발동한 마무리 타격(EliteAttackData.Finisher). 판정 창이 닫힐 때 범위 데미지를 준다.
    private EliteAttackData _activeFinisher;

    // 지금 재생 중인 땅 속성 효과(빔 등). 공격이 끊기거나 사망하면 같이 끈다.
    private BaseVfx _activeVfx;

    // 그로기 진입 등으로 공격이 끊긴 뒤에는 다음 공격이 시작될 때까지 남은 애니메이션 이벤트를 무시한다.
    // 크로스페이드 중에는 끊긴 클립의 이벤트가 아직 발생할 수 있다.
    private bool _attackCancelled;

    // 타격 직전 번쩍임(EliteWeaponGlow) 예약. 공격을 시작하면 켜지고, 마지막 타격까지 번쩍였거나 공격이 끊기면 꺼진다.
    private bool _hitCueArmed;

    // 이번 공격의 애니메이터 상태에 들어간 적이 있는지. 들어가기 전(트리거만 넣은 프레임)과 끝난 뒤를 구분한다.
    private bool _hitCueEntered;

    // 다음에 번쩍일 타격의 번호 (타격 시각표의 인덱스).
    private int _nextCueIndex;

    public EliteAttackData Current => _current;
    public int AttackCount => _attacks != null ? _attacks.Length : 0;
    public bool IsHitWindowOpen => _hitWindowOpen;
    public bool IsParryableAttack => _hitWindowOpen
        && _current != null
        && _current.Parryable
        && !_parriedThisWindow
        && !_traceHitLanded;

    // 지금 패링 판정 창이 열린 공격이 강 공격(빨간 예고)인지. 플레이어가 패링 버퍼 적용 여부를 정할 때 읽는다.
    public bool IsHeavyAttack => IsParryableAttack && _current.IsHeavy;

    public EliteAttackData GetAttack(int index)
    {
        if (_attacks == null || index < 0 || index >= _attacks.Length)
        {
            return null;
        }

        return _attacks[index];
    }

    // 공격을 시작할 때 넣는 애니메이터 트리거 해시. 트리거 이름은 상태 이름(StateName)과 같다.
    public int GetStateHash(int index)
    {
        return index >= 0 && index < _stateHashes.Length ? _stateHashes[index] : 0;
    }

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _animator = _rig.Animator;

        if (AttackCount == 0)
        {
            Debug.LogError("[EliteAttack] 공격 데이터(EliteAttackData)가 없습니다. 메뉴 Tools > Elite > 공격 데이터 목록 새로고침을 실행하세요.", this);
        }

        _stateHashes = new int[AttackCount];
        for (int i = 0; i < _stateHashes.Length; i++)
        {
            EliteAttackData attack = GetAttack(i);
            if (attack == null || string.IsNullOrEmpty(attack.StateName))
            {
                continue;
            }

            _stateHashes[i] = Animator.StringToHash(attack.StateName);
            _attackByState[_stateHashes[i]] = attack;
        }

        if (_animator == null)
        {
            Debug.LogError("[EliteAttack] 같은 오브젝트에 Animator 가 없습니다.", this);
        }

        _trace = new EliteWeaponTrace(
            transform, _tracePoints, _traceRadius, _traceMaxHeight, _traceGroundMargin, _rig.SizeScale);
        if (!_trace.IsUsable && HasWeaponTraceAttack())
        {
            Debug.LogError("[EliteAttack] 낫 궤적 공격이 있는데 궤적 기준점(Trace Points)이 비어 있습니다. 궤적 공격은 데미지를 주지 못합니다.", this);
        }
    }

    private void OnDisable()
    {
        _trace?.End();
    }

    private void Update()
    {
        TickHitCue();

        if (!_hitWindowOpen || _animator == null)
        {
            return;
        }

        if (_animator.IsInTransition(0))
        {
            return;
        }

        if (_animator.GetCurrentAnimatorStateInfo(0).shortNameHash != _attackStateHash)
        {
            _hitWindowOpen = false;
            _trace.End();
        }
    }

    // 낫 궤적은 애니메이터가 뼈대를 움직인 뒤에 검사해야 이번 프레임의 낫 위치를 읽는다.
    private void LateUpdate()
    {
        if (!_trace.IsActive)
        {
            return;
        }

        if (_rig.IsDead)
        {
            _trace.End();
            return;
        }

        if (_trace.Tick(_rig.SizeScale))
        {
            _traceHitLanded = true;
        }

        // AnimEvent_HitOff 로 창이 닫힌 프레임까지 검사한 뒤 끝낸다.
        if (!_hitWindowOpen)
        {
            _trace.End();
        }
    }

    // 새 공격 애니메이션을 시작할 때 호출한다. 이전 공격이 패링으로 끊겼던 기록을 지우고 타격 직전 번쩍임을 예약한다.
    public void BeginAttack()
    {
        _attackCancelled = false;
        _hitCueArmed = true;
        _hitCueEntered = false;
        _nextCueIndex = 0;
    }

    public void AnimEvent_HitOn()
    {
        if (_attackCancelled)
        {
            return;
        }

        EliteAttackData attack = ResolveAttack(out int stateHash);
        if (attack == null)
        {
            Debug.LogWarning("[EliteAttack] 현재 애니메이터 상태에 해당하는 공격 데이터가 없습니다.", this);
            return;
        }

        _current = attack;
        _attackStateHash = stateHash;
        _hitWindowOpen = true;
        _parriedThisWindow = false;
        _traceHitLanded = false;

        float nextHitDelay = GetNextHitDelay(stateHash, out bool isNextHitFinal);

        // 콤보의 마지막 타격이면 마무리 타격을 함께 발동한다.
        _activeFinisher = nextHitDelay <= 0f ? attack.Finisher : null;

        if (attack.Shape == AttackShape.Projectile)
        {
            SpawnProjectile(attack);
        }
        else if (attack.Shape == AttackShape.WeaponTrace)
        {
            _trace.Begin(attack, _targetMask);
        }

        PlayElementVfx(attack);
        if (_activeFinisher != null)
        {
            PlayElementVfx(_activeFinisher);
        }

        if (_rig.Telegraph != null)
        {
            _rig.Telegraph.Impact(nextHitDelay);

            // 다음 타격이 마무리 타격이면 그 범위의 바닥 예고를 다음 타격 시점에 맞춰 차오르게 한다.
            if (isNextHitFinal && attack.Finisher != null)
            {
                _rig.Telegraph.Begin(attack.Finisher, nextHitDelay);
            }
        }

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayAttackHit(attack);
            if (_activeFinisher != null)
            {
                _rig.Sound.PlayAttackImpact(_activeFinisher);
            }
        }
    }

    public void AnimEvent_HitOff()
    {
        if (!_hitWindowOpen)
        {
            return;
        }

        EliteAttackData attack = _current;
        EliteAttackData finisher = _activeFinisher;
        _hitWindowOpen = false;
        _activeFinisher = null;

        if (attack == null || _parriedThisWindow)
        {
            return;
        }

        // 투사체와 낫 궤적은 닿는 순간 각자 데미지를 주므로 여기서는 건너뛴다(DealDamage 가 거른다).
        // 낫 궤적은 이번 프레임의 마지막 구간까지 LateUpdate 에서 검사한 뒤 끝난다.
        // 낫 궤적과 마무리 범위가 맞힌 대상을 공유하므로, 둘 중 먼저 닿은 쪽만 데미지를 준다.
        List<IDamageable> damaged = _trace.DamagedThisWindow;
        EliteAttackHitbox.DealDamage(transform, attack, _targetMask, _rig.SizeScale, damaged);
        EliteAttackHitbox.DealDamage(transform, finisher, _targetMask, _rig.SizeScale, damaged);
    }

    // 공격이 끊기거나 사망했을 때 재생 중인 땅 속성 효과(빔 등)를 끈다. EliteRig 가 호출한다.
    public void StopActiveVfx()
    {
        if (_activeVfx != null)
        {
            _activeVfx.Stop();
        }

        _activeVfx = null;
    }

    // 투사체를 띄운다. 손·무기 끝에서 던지는 공격은 그 위치에서 예고 레인 끝을 향해 날린다.
    private void SpawnProjectile(EliteAttackData attack)
    {
        Transform anchor = GetAnchor(attack.VfxSource);
        if (anchor == null)
        {
            Vector3 origin = EliteAttackHitbox.GetProjectileOrigin(transform, attack, _rig.SizeScale);
            _rig.SpawnSwordWave(attack, origin, transform.rotation, _targetMask);
            return;
        }

        Vector3 direction = EliteAttackHitbox.GetAttackEnd(transform, attack, _rig.SizeScale) - anchor.position;
        Quaternion rotation = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : transform.rotation;
        _rig.SpawnSwordWave(attack, anchor.position, rotation, _targetMask);
    }

    // 공격 데이터에 지정한 땅 속성 효과를 시작 위치에서 판정 방향(빔은 레인 끝)으로 재생한다.
    // 손·무기 끝에서 시작하는 효과는 기준점을 따라가도록 Transform 을 넘긴다(빔이 무기를 따라 움직인다).
    private void PlayElementVfx(EliteAttackData attack)
    {
        if (attack.ElementVfx == null)
        {
            return;
        }

        // 효과 프리팹은 엘리트의 자식이 아니라서 엘리트 스케일을 따르지 않는다. 크기 배율을 직접 곱해 준다.
        float sizeScale = _rig.SizeScale;
        float vfxScale = attack.VfxScale * sizeScale;

        Transform anchor = GetAnchor(attack.VfxSource);
        Vector3 source = anchor != null ? anchor.position : GetGroundSource(attack);
        Vector3 target = EliteAttackHitbox.GetAttackEnd(transform, attack, sizeScale);

        // 장판형 효과는 이 반지름으로 크기가 정해지므로 전체 크기 배율(VfxScale)도 여기에 곱한다.
        // 빔·시전 효과처럼 반지름을 따르지 않는 효과는 EliteVfx 가 인스턴스를 직접 키운다.
        float radius = attack.Radius * attack.VfxRadiusMultiplier * vfxScale;

        VfxData data = anchor != null
            ? new VfxData(anchor, target, attack.VfxDuration, radius)
            : new VfxData(source, target, attack.VfxDuration, radius);

        BaseVfx vfx = EliteVfx.Spawn(
            attack.ElementVfx, source, transform.rotation, data, attack.VfxDuration, vfxScale);
        if (vfx != null)
        {
            _activeVfx = vfx;
        }
    }

    // 손·무기 끝 기준점. 지면에서 시작하는 효과이거나 기준점이 비어 있으면 null.
    private Transform GetAnchor(VfxAnchor anchor)
    {
        switch (anchor)
        {
            case VfxAnchor.LeftHand:
                return _leftHandAnchor;
            case VfxAnchor.WeaponTip:
                return _weaponTipAnchor;
            default:
                return null;
        }
    }

    // 지면에서 시작하는 효과 위치. Self 는 발밑, 그 밖에는 판정 중심 바로 아래 지면.
    private Vector3 GetGroundSource(EliteAttackData attack)
    {
        if (attack.VfxSource == VfxAnchor.Self)
        {
            return transform.position;
        }

        Vector3 center = EliteAttackHitbox.GetHitCenter(transform, attack, _rig.SizeScale);
        center.y = transform.position.y;
        return center;
    }

    // 패링당했다. 이번 타격은 데미지 없이 끝나고, 판정 창을 닫아 같은 타격이 다시 패링되지 않게 한다.
    // 콤보의 다음 타격은 그대로 이어진다(다음 AnimEvent_HitOn 에서 새 판정 창이 열리고 다시 패링할 수 있다).
    public void NotifyParried()
    {
        _parriedThisWindow = true;
        _hitWindowOpen = false;
        _activeFinisher = null;
        _trace.End();
    }

    // 공격이 끊겼다(그로기 진입 등). 다음 공격이 시작될 때까지 남은 타격 이벤트를 모두 무시한다. EliteRig 가 호출한다.
    public void CancelAttack()
    {
        _hitWindowOpen = false;
        _activeFinisher = null;
        _attackCancelled = true;
        _hitCueArmed = false;
        _trace.End();
    }

    private bool HasWeaponTraceAttack()
    {
        for (int i = 0; i < AttackCount; i++)
        {
            EliteAttackData attack = GetAttack(i);
            if (attack != null && attack.Shape == AttackShape.WeaponTrace)
            {
                return true;
            }
        }

        return false;
    }

    // 타격 판정이 열리기 직전에 무기를 번쩍인다. 콤보는 타격마다 한 번씩 번쩍인다.
    // 번쩍임 길이만큼 앞서 시작하므로, 번쩍임이 끝나는 순간에 판정이 열린다.
    private void TickHitCue()
    {
        if (!_hitCueArmed || _animator == null)
        {
            return;
        }

        EliteWeaponGlow glow = _rig.WeaponGlow;
        if (glow == null || _rig.IsDead)
        {
            _hitCueArmed = false;
            return;
        }

        EliteAttackData attack = ResolveAttack(out int stateHash);
        if (attack == null)
        {
            // 공격 상태에 들어갔다가 나왔으면 끝난 공격이다. 아직 들어가기 전이면 기다린다.
            if (_hitCueEntered)
            {
                _hitCueArmed = false;
            }

            return;
        }

        _hitCueEntered = true;

        if (!TryGetPlayback(stateHash, out HitTimeline timeline, out float now, out float playbackSpeed))
        {
            return;
        }

        if (_nextCueIndex >= timeline.HitTimes.Length)
        {
            _hitCueArmed = false;
            return;
        }

        float remaining = (timeline.HitTimes[_nextCueIndex] - now) / playbackSpeed;
        if (remaining > glow.FlashDuration)
        {
            return;
        }

        _nextCueIndex++;

        // 이미 지나간 타격은 번쩍이지 않고 다음 타격으로 넘어간다.
        if (remaining > 0f)
        {
            glow.Flash(attack.UsesDangerWarning, GetAnchor(attack.VfxSource));
        }
    }

    // 같은 공격 클립에서 다음 AnimEvent_HitOn 까지 남은 시간(초). 콤보의 마지막 타격이면 0을 돌려준다.
    // isNextHitFinal 은 다음 타격이 콤보의 마지막 타격인지다.
    // 콤보 타수와 간격은 클립의 애니메이션 이벤트에서 읽으므로 따로 설정할 필요가 없다.
    private float GetNextHitDelay(int stateHash, out bool isNextHitFinal)
    {
        isNextHitFinal = false;

        if (!TryGetPlayback(stateHash, out HitTimeline timeline, out float now, out float playbackSpeed))
            return 0f;

        float[] hitTimes = timeline.HitTimes;
        for (int i = 0; i < hitTimes.Length; i++)
        {
            // 지금 처리 중인 HitOn 자신은 건너뛴다.
            if (hitTimes[i] > now + NextHitEpsilon)
            {
                isNextHitFinal = i == hitTimes.Length - 1;
                return (hitTimes[i] - now) / playbackSpeed;
            }
        }

        return 0f;
    }

    // 지금 재생 중인 공격 상태의 타격 시각표, 현재 클립 시간(초), 재생 속도를 구한다.
    // 그 상태가 재생 중이 아니거나 멈춰 있으면 false 를 돌려준다.
    private bool TryGetPlayback(int stateHash, out HitTimeline timeline, out float now, out float playbackSpeed)
    {
        timeline = default;
        now = 0f;
        playbackSpeed = 0f;

        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
        bool isNextState = false;

        if (state.shortNameHash != stateHash)
        {
            if (!_animator.IsInTransition(0))
                return false;

            state = _animator.GetNextAnimatorStateInfo(0);
            if (state.shortNameHash != stateHash)
                return false;

            isNextState = true;
        }

        playbackSpeed = state.speed * state.speedMultiplier * _animator.speed;
        if (playbackSpeed <= 0f)
            return false;

        if (!TryGetTimeline(stateHash, isNextState, out timeline))
            return false;

        now = Mathf.Repeat(state.normalizedTime, 1f) * timeline.ClipLength;
        return true;
    }

    // 공격 상태의 타격 시각표를 돌려준다. 처음 한 번만 클립 이벤트에서 읽고 그 뒤로는 보관한 것을 쓴다.
    private bool TryGetTimeline(int stateHash, bool isNextState, out HitTimeline timeline)
    {
        if (_timelineByState.TryGetValue(stateHash, out timeline))
            return true;

        AnimatorClipInfo[] clips = isNextState
            ? _animator.GetNextAnimatorClipInfo(0)
            : _animator.GetCurrentAnimatorClipInfo(0);

        if (clips.Length == 0 || clips[0].clip == null)
            return false;

        AnimationClip clip = clips[0].clip;
        var hitTimes = new List<float>();

        foreach (AnimationEvent animationEvent in clip.events)
        {
            if (animationEvent.functionName == nameof(AnimEvent_HitOn))
            {
                hitTimes.Add(animationEvent.time);
            }
        }

        hitTimes.Sort();
        timeline = new HitTimeline(hitTimes.ToArray(), clip.length);
        _timelineByState[stateHash] = timeline;
        return true;
    }

    private EliteAttackData ResolveAttack(out int stateHash)
    {
        stateHash = 0;
        if (_animator == null)
        {
            return null;
        }

        AnimatorStateInfo current = _animator.GetCurrentAnimatorStateInfo(0);
        if (_attackByState.TryGetValue(current.shortNameHash, out EliteAttackData attack))
        {
            stateHash = current.shortNameHash;
            return attack;
        }

        if (_animator.IsInTransition(0))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(0);
            if (_attackByState.TryGetValue(next.shortNameHash, out attack))
            {
                stateHash = next.shortNameHash;
                return attack;
            }
        }

        return null;
    }

    private void OnDrawGizmosSelected()
    {
        // UnityEngine.Object 에는 ?? 대신 Unity 의 null 비교를 쓴다.
        EliteAttackData attack = _current != null ? _current : GetAttack(0);

        // 에디트 모드에서는 Awake 가 돌지 않아 _rig 가 비어 있다.
        EliteRig rig = _rig != null ? _rig : GetComponent<EliteRig>();
        float sizeScale = rig.SizeScale;

        EliteAttackHitbox.DrawGizmos(transform, attack, sizeScale);
        EliteAttackHitbox.DrawTraceGizmos(_tracePoints, _traceRadius * sizeScale);
    }
}
