using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// 엘리트 공격의 진입점과 판정 창. 공격 클립의 AnimEvent_HitOn / HitOff 를 받아야 하므로 Animator 와 같은 오브젝트에 둔다.
// 상태 매핑은 EliteAttackStates, 타격 시각표는 EliteHitTimeline, 효과는 EliteAttackEffects, 직전 번쩍임은 EliteHitCue 가 맡는다.
[RequireComponent(typeof(EliteRig))]
public class EliteAttack : MonoBehaviour
{
    public enum AttackShape
    {
        Unset = 0,
        ForwardCircle = 1,
        AroundSelf = 2,
        Projectile = 3,

        // 정면으로 뻗는 직선(빔). Distance 에서 시작해 ProjectileRange 길이, Radius 반폭의 캡슐로 판정한다.
        Line = 4,

        // 낫 궤적. 낫보다 바깥으로 넓힌 궤적 띠(EliteSlashBand)가 지나간 자리로 판정하고 Distance / Radius / Height 와 바닥 예고를 쓰지 않는다.
        WeaponTrace = 5,

        // 정면 부채꼴. Distance 지점이 꼭짓점, Radius 가 길이, FanAngle 이 각도다.
        Fan = 6,
    }

    public enum VfxAnchor
    {
        // 판정 중심 아래 지면 (AroundSelf 는 발밑).
        HitCenter = 0,

        Self = 1,

        LeftHand = 2,

        WeaponTip = 3,
    }

    [Header("공격 데이터")]
    [Tooltip("공격 데이터(EliteAttackData) 목록. 11.ScriptableObjects/Elite/Attack 폴더의 에셋이 이름 순으로 자동으로 들어간다. 직접 고치지 않는다.")]
    [SerializeField] private EliteAttackData[] _attacks = Array.Empty<EliteAttackData>();

    [Header("판정")]
    [Tooltip("맞는 대상 레이어. 기본값은 Player 와 Destructible(맵의 부서지는 소품).")]
    [SerializeField] private LayerMask _targetMask = (1 << Layers.Player) | (1 << Layers.Destructible);

    [Header("효과 기준점")]
    [Tooltip("왼손 시전 위치 (hand_l/weapon_l). VfxSource 가 LeftHand 인 공격이 쓴다.")]
    [SerializeField] private Transform _leftHandAnchor;

    [Tooltip("무기 끝 위치 (weapon_r/Scythe/WeaponTip). VfxSource 가 WeaponTip 인 공격이 쓴다.")]
    [FormerlySerializedAs("_swordTipAnchor")]
    [SerializeField] private Transform _weaponTipAnchor;

    [Header("낫 궤적 판정")]
    [Tooltip("낫 위의 궤적 기준점. 손잡이 → 자루 끝 → 날 끝 순서로 넣는다. 공격 형태가 WeaponTrace 인 공격이 쓴다.")]
    [SerializeField] private Transform[] _tracePoints = Array.Empty<Transform>();

    [Tooltip("궤적 판정 두께의 절반 (m). 궤적 띠가 지나간 자리에서 좌우로 이만큼 넓게 맞는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _traceRadius = 0.5f;

    [Tooltip("궤적 띠의 중심점 높이 (m). 이 점에서 낫 머리 쪽으로 띠를 뻗는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _slashPivotHeight = 1.3f;

    [Tooltip("궤적 띠가 낫 날 끝보다 안쪽에서 시작하는 거리 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _slashInnerInset = 0.35f;

    [Tooltip("궤적 띠가 낫 날 끝보다 바깥으로 뻗는 거리 (m). 공격 범위와 궤적 효과가 함께 커진다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _slashReach = 1.3f;

    [Tooltip("엘리트 발밑 기준으로 이 높이(m)보다 위로 지나가는 구간은 판정하지 않는다. 낫을 머리 위로 들어 올리는 준비 동작을 빼기 위한 값이다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _traceMaxHeight = 5f;

    [Tooltip("발밑보다 아래로 판정을 늘리는 여유 (m). 대상이 조금 낮은 곳에 서 있어도 맞는다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _traceGroundMargin = 0.5f;

    [Header("공격 중 추적")]
    [Tooltip("격노 중 추적(회전 속도·타격당 회전 각도·내딛기 거리)에 곱하는 배율")]
    [SerializeField, Min(0f)] private float _rageTrackingMultiplier = 1.3f;

    [Tooltip("패링당한 뒤 남은 타격의 추적에 곱하는 배율. 패링 성공의 보상이 줄지 않게 약하게 한다.")]
    [SerializeField, Range(0f, 1f)] private float _parriedTrackingMultiplier = 0.5f;

    private EliteRig _rig;
    private EliteAttackStates _states;
    private EliteHitTimeline _timeline;
    private EliteAttackEffects _effects;
    private EliteHitCue _hitCue;
    private EliteVfxLeadCue _vfxLeadCue;
    private EliteComboTracker _tracker;
    private EliteWeaponTrace _trace;
    private EliteSlashBand _slashBand;

    // 맞는 순간의 피해를 한 프레임 보류해 그 사이에 패링을 받는다. 패링 가능 여부는 보류 중인 피해가 있는지로 정한다.
    private readonly EliteHitQueue _hitQueue = new EliteHitQueue();

    private EliteAttackData _current;
    private int _attackStateHash;
    private bool _hitWindowOpen;
    private bool _parriedThisWindow;

    private EliteAttackData _activeFinisher;

    // 지금 판정 창이 이 공격의 마지막 타격인지. 강 공격의 붉은 기운을 마지막 타격이 끝날 때 걷는다.
    private bool _isLastHitWindow;

    // 크로스페이드 중에는 끊긴 클립의 이벤트가 더 올 수 있어, 다음 공격 전까지 남은 이벤트를 무시한다.
    private bool _attackCancelled;

    // 마무리 효과 지연(FinisherDelay)이 있을 때 효과·충격음을 늦게 재생하는 코루틴.
    private Coroutine _finisherFeedbackRoutine;

    // 투사체를 늦게 날리는 코루틴(ProjectileDelay).
    private Coroutine _swordWaveRoutine;

    // 공격이 플레이어에게 닿아 피해를 보류했을 때 부른다(맞은 대상 몸 중심). 엘리트가 멀어도 패링되도록 대리 판정을 그 자리에 둔다.
    public event Action<Vector3> ContactQueued;

    public EliteAttackData Current => _current;

    // 낫 궤적 공격의 판정 창이 열려 있는지. 궤적 효과가 이 동안 띠를 그린다.
    public bool IsSlashing => _hitWindowOpen && _current != null && _current.Shape == AttackShape.WeaponTrace;
    public int AttackCount => _attacks != null ? _attacks.Length : 0;
    public bool IsHitWindowOpen => _hitWindowOpen;
    // 기획: 공격이 맞는 순간에만 패링할 수 있다. 맞는 순간의 피해를 보류한 한 프레임 동안 true 다.
    public bool IsParryableAttack => _hitQueue.IsParryable;

    public bool IsHeavyAttack => IsParryableAttack && _hitQueue.PendingAttack.IsHeavy;

    // 지금 패링하면 막히는 공격 (보류 중인 피해의 공격). 마무리 범위 공격처럼 현재 공격과 다를 수 있다.
    public EliteAttackData ParryingAttack => _hitQueue.PendingAttack;

    public EliteAttackData GetAttack(int index)
    {
        if (_attacks == null || index < 0 || index >= _attacks.Length)
        {
            return null;
        }

        return _attacks[index];
    }

    public int GetStateHash(int index)
    {
        return _states != null ? _states.GetStateHash(index) : 0;
    }

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        Animator animator = _rig.Animator;

        if (AttackCount == 0)
        {
            Debug.LogError("[EliteAttack] 공격 데이터(EliteAttackData)가 없습니다. 메뉴 Tools > Elite > 공격 데이터 목록 새로고침을 실행하세요.", this);
        }

        if (animator == null)
        {
            Debug.LogError("[EliteAttack] 같은 오브젝트에 Animator 가 없습니다.", this);
        }

        WarnUnmeasuredHeavyAttacks();

        _states = new EliteAttackStates(_attacks, animator);
        _timeline = new EliteHitTimeline(animator);
        _tracker = new EliteComboTracker(_rig, _states, _timeline, _rageTrackingMultiplier, _parriedTrackingMultiplier);
        _effects = new EliteAttackEffects(_rig, _leftHandAnchor, _weaponTipAnchor, _targetMask, _tracker);
        _hitCue = new EliteHitCue(_rig, _states, _timeline, _effects);
        _vfxLeadCue = new EliteVfxLeadCue(_rig, _states, _timeline, _effects);

        _slashBand = CreateSlashBand();
        _trace = new EliteWeaponTrace(
            transform,
            _slashBand,
            _traceRadius,
            _traceMaxHeight,
            _traceGroundMargin,
            _rig.SizeScale,
            (target, info) => QueueHit(_current, target, info)
        );
        if (!_trace.IsUsable && HasWeaponTraceAttack())
        {
            Debug.LogError("[EliteAttack] 낫 궤적 공격이 있는데 궤적 기준점(Trace Points)이 비어 있습니다. 궤적 공격은 데미지를 주지 못합니다.", this);
        }
    }

    private void OnDisable()
    {
        _trace?.End();
        _hitQueue.Clear();
        StopFinisherFeedback();
        StopSwordWaveRelease();
    }

    private void Update()
    {
        _hitCue.Tick();
        _vfxLeadCue.Tick();
        _tracker.Tick();

        if (_hitWindowOpen && _states.HasLeftState(_attackStateHash))
        {
            _hitWindowOpen = false;
            _trace.End();
        }
    }

    // 지난 프레임에 보류한 피해를 넣는다. 플레이어의 패링 판정(Update)이 끝난 뒤라 그 사이 패링됐으면 이미 비워져 있다.
    // 낫 궤적은 애니메이터가 뼈대를 움직인 뒤에 검사해야 이번 프레임의 낫 위치를 읽는다.
    private void LateUpdate()
    {
        if (_rig.IsDead)
        {
            _hitQueue.Clear();
            _trace.End();
            return;
        }

        _hitQueue.Flush();

        if (!_trace.IsActive)
        {
            return;
        }

        _trace.Tick(_rig.SizeScale);

        // AnimEvent_HitOff 로 창이 닫힌 프레임까지 검사한 뒤 끝낸다.
        if (!_hitWindowOpen)
        {
            _trace.End();
        }
    }

    // target 을 넘기면 공격 데이터의 추적 설정대로 타격 사이에 다시 조준하고 내딛는다. null 이면 추적하지 않는다.
    public void BeginAttack(Transform target = null, bool isRaging = false)
    {
        _attackCancelled = false;
        _hitCue.Arm();
        _vfxLeadCue.Arm();
        _tracker.Begin(target, isRaging);
    }

    public void AnimEvent_HitOn()
    {
        if (_attackCancelled)
        {
            return;
        }

        EliteAttackData attack = _states.Resolve(out int stateHash);
        if (attack == null)
        {
            Debug.LogWarning("[EliteAttack] 현재 애니메이터 상태에 해당하는 공격 데이터가 없습니다.", this);
            return;
        }

        OpenHitWindow(attack, stateHash);

        float nextHitDelay = _timeline.GetNextHitDelay(stateHash, out bool isNextHitFinal);
        _isLastHitWindow = nextHitDelay <= 0f;
        _activeFinisher = _isLastHitWindow ? attack.Finisher : null;

        if (attack.Shape == AttackShape.Projectile)
        {
            StartSwordWaveRelease(attack, null);
        }
        else if (attack.Shape == AttackShape.WeaponTrace)
        {
            _trace.Begin(attack, _targetMask);

            if (attack.ReleasesSwordWave)
            {
                // 낫에 맞은 대상은 검기에 다시 맞지 않도록 낫 궤적의 맞힌 대상 목록을 넘긴다.
                StartSwordWaveRelease(attack, _trace.DamagedThisWindow);
            }
        }

        // 미리 재생한 시전 효과(돌이 모이는 효과 등)는 다시 띄우지 않는다.
        if (!_vfxLeadCue.ConsumePlayedEarly())
        {
            _effects.PlayElementVfx(attack);
        }

        PlayHitFeedback(attack, nextHitDelay, isNextHitFinal);

        if (_activeFinisher != null)
        {
            StartFinisherFeedback(_activeFinisher, attack.FinisherDelay);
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

        if (_isLastHitWindow && attack != null && attack.IsHeavy && _rig.HeavyAura != null)
        {
            _rig.HeavyAura.Stop();
        }

        if (attack == null || _parriedThisWindow)
        {
            return;
        }

        // 투사체·낫 궤적은 DealDamage 가 거른다. 낫 궤적과 마무리 범위는 맞힌 대상을 공유해 한 번만 맞힌다.
        // 범위 공격은 이 순간이 맞는 순간이라 피해를 보류해 패링을 받는다.
        List<IDamageable> damaged = _trace.DamagedThisWindow;
        EliteAttackHitbox.DealDamage(
            transform, attack, _targetMask, _rig.SizeScale, damaged, (target, info) => QueueHit(attack, target, info));

        if (finisher != null)
        {
            // 강 공격의 마무리 범위(충격파 등)도 대시 무적으로 피할 수 없다. 마무리 데이터는 다른 공격과 같이 쓰므로 여기서 정한다.
            bool ignoresDash = attack.IsHeavy;
            EliteAttackHitbox.DealDamage(
                transform, finisher, _targetMask, _rig.SizeScale, damaged, (target, info) =>
                {
                    info.IgnoresDashInvincibility |= ignoresDash;
                    QueueHit(finisher, target, info);
                });
        }
    }

    // 패링할 수 있는 공격은 맞는 순간의 피해를 한 프레임 보류하고, 아니면 바로 넣는다.
    private void QueueHit(EliteAttackData attack, IDamageable target, DamageInfo info)
    {
        // 소품처럼 패링할 수 없는 대상은 보류하지 않고 바로 부순다. 보류하면 소품 자리에 패링 판정이 생긴다.
        if (attack == null || !attack.Parryable || !EliteAttackHitbox.IsParryTarget(target))
        {
            target.TakeDamage(info);
            return;
        }

        _hitQueue.Enqueue(target, info, attack);
        ContactQueued?.Invoke(info.HitPoint);
    }


    // 패링된 타격은 피해만 막는다. 휘두르기 궤적·마무리 효과·검기는 끊지 않고 재생한다(끊는 것은 그로기 진입과 투사체 패링뿐).
    // 콤보의 다음 타격은 새 판정 창에서 다시 패링할 수 있다.
    public void NotifyParried()
    {
        _parriedThisWindow = true;
        _hitQueue.Clear();
        _trace.End();
        _tracker.NotifyParried();
    }

    public void CancelAttack()
    {
        _attackCancelled = true;
        _hitQueue.Clear();
        _hitCue.Disarm();
        _vfxLeadCue.Disarm();
        _tracker.Stop();
        StopFinisherFeedback();
        StopSwordWaveRelease();
        CloseHitWindow();
    }

    private void OpenHitWindow(EliteAttackData attack, int stateHash)
    {
        _current = attack;
        _attackStateHash = stateHash;
        _hitWindowOpen = true;
        _parriedThisWindow = false;

        // 맞힌 대상 목록은 판정 창마다 새로 시작한다. 낫 궤적이 시작될 때만 비우면, 낫에 맞은 대상이
        // 다음 낫 공격 전까지 범위 공격(내려찍기 등)에 걸러져 피해를 받지 않는다.
        _trace.DamagedThisWindow.Clear();
    }

    private void CloseHitWindow()
    {
        _hitWindowOpen = false;
        _activeFinisher = null;
        _trace.End();
    }

    private void PlayHitFeedback(EliteAttackData attack, float nextHitDelay, bool isNextHitFinal)
    {
        if (_rig.Sound != null)
        {
            _rig.Sound.PlayAttackHit(attack);
        }

        PlayCameraShake(attack);
    }

    // 마무리 타격의 땅 속성 효과와 충격음. 지연이 있으면 무기가 땅에 닿는 순간에 맞춰 늦게 재생한다.
    private void StartFinisherFeedback(EliteAttackData finisher, float delay)
    {
        StopFinisherFeedback();

        if (delay <= 0f)
        {
            PlayFinisherFeedback(finisher);
            return;
        }

        _finisherFeedbackRoutine = StartCoroutine(FinisherFeedbackRoutine(finisher, delay));
    }

    private IEnumerator FinisherFeedbackRoutine(EliteAttackData finisher, float delay)
    {
        yield return new WaitForSeconds(delay);

        _finisherFeedbackRoutine = null;
        if (!_rig.IsDead)
        {
            PlayFinisherFeedback(finisher);
        }
    }

    private void PlayFinisherFeedback(EliteAttackData finisher)
    {
        _effects.PlayElementVfx(finisher);

        if (_rig.Sound != null)
        {
            _rig.Sound.PlayAttackImpact(finisher);
        }

        PlayCameraShake(finisher);
    }

    // 판정 중심 아래 지면에서 흔든다. 카메라에서 멀수록 약하게 느껴진다.
    private void PlayCameraShake(EliteAttackData attack)
    {
        if (attack.CameraShake == null)
            return;

        Vector3 center = EliteAttackHitbox.GetHitCenter(transform, attack, _rig.SizeScale);
        center.y = transform.position.y;
        attack.CameraShake.Play(center, attack.CameraShakeStrength);
    }

    private void StopFinisherFeedback()
    {
        if (_finisherFeedbackRoutine == null)
        {
            return;
        }

        StopCoroutine(_finisherFeedbackRoutine);
        _finisherFeedbackRoutine = null;
    }

    // 투사체(검기·돌)를 날린다. 발사 지연(ProjectileDelay)이 있으면 무기가 정면을 지나는 순간까지 기다린다.
    private void StartSwordWaveRelease(EliteAttackData attack, List<IDamageable> sharedDamaged)
    {
        StopSwordWaveRelease();

        if (attack.ProjectileDelay <= 0f)
        {
            _effects.SpawnProjectile(attack, sharedDamaged);
            return;
        }

        _swordWaveRoutine = StartCoroutine(SwordWaveReleaseRoutine(attack, sharedDamaged));
    }

    private IEnumerator SwordWaveReleaseRoutine(EliteAttackData attack, List<IDamageable> sharedDamaged)
    {
        yield return new WaitForSeconds(attack.ProjectileDelay);

        _swordWaveRoutine = null;
        if (!_rig.IsDead && !_attackCancelled)
        {
            _effects.SpawnProjectile(attack, sharedDamaged);
        }
    }

    private void StopSwordWaveRelease()
    {
        if (_swordWaveRoutine == null)
        {
            return;
        }

        StopCoroutine(_swordWaveRoutine);
        _swordWaveRoutine = null;
    }

    // 첫 판정 시간을 측정하지 못한 강 공격은 붉은 기운 시간을 맞추지 못하고 기본 예고 시간을 쓴다.
    private void WarnUnmeasuredHeavyAttacks()
    {
        for (int i = 0; i < AttackCount; i++)
        {
            EliteAttackData attack = GetAttack(i);
            if (attack != null && attack.IsHeavy && attack.FirstHitTime < 0f)
            {
                Debug.LogWarning($"[EliteAttack] 강 공격 {attack.name} 의 첫 판정 시간이 없어 기본 예고 시간을 씁니다. 메뉴 Tools > Elite > 첫 판정 시간 다시 측정을 실행하세요.", this);
            }
        }
    }

    // 판정과 같은 궤적 띠의 이번 프레임 양 끝. 애니메이터가 뼈대를 움직인 뒤(LateUpdate)에 부른다.
    public bool TryGetSlashBand(out Vector3 inner, out Vector3 outer)
    {
        inner = outer = Vector3.zero;
        if (_slashBand == null || !_slashBand.IsUsable)
            return false;

        _slashBand.Evaluate(_rig.SizeScale, out inner, out outer);
        return true;
    }

    private EliteSlashBand CreateSlashBand()
    {
        var points = new List<Transform>();
        foreach (Transform point in _tracePoints)
        {
            if (point != null)
            {
                points.Add(point);
            }
        }

        return new EliteSlashBand(transform, points.ToArray(), _slashPivotHeight, _slashInnerInset, _slashReach);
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

    private void OnDrawGizmosSelected()
    {
        // UnityEngine.Object 에는 ?? 대신 Unity 의 null 비교를 쓴다.
        EliteAttackData attack = _current != null ? _current : GetAttack(0);

        // 에디트 모드에서는 Awake 가 돌지 않아 _rig 가 비어 있다.
        EliteRig rig = _rig != null ? _rig : GetComponent<EliteRig>();
        float sizeScale = rig.SizeScale;

        EliteAttackGizmos.DrawRange(transform, attack, sizeScale);
        EliteAttackGizmos.DrawTrace(_tracePoints, _traceRadius * sizeScale);

        // 지금 자세에서 궤적 띠(공격 범위)를 그린다.
        EliteSlashBand band = _slashBand ?? CreateSlashBand();
        if (band.IsUsable)
        {
            band.Evaluate(sizeScale, out Vector3 inner, out Vector3 outer);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(band.GetPivot(sizeScale), inner);
            Gizmos.DrawWireSphere(inner, _traceRadius * sizeScale);
            Gizmos.DrawWireSphere(outer, _traceRadius * sizeScale);
            Gizmos.DrawLine(inner, outer);
        }

        // 플레이 중 마지막 투사체 조준 지점 (예측한 플레이어 자리)
        if (_tracker != null && _tracker.HasAimPoint)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, _tracker.LastAimPoint);
            Gizmos.DrawWireSphere(_tracker.LastAimPoint, _traceRadius * sizeScale);
        }
    }
}
