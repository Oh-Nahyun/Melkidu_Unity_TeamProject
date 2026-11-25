using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum PlayerAttackType
{
    ComboAttack,
    ChargeCancel,
    ChargeAttack
}

// 연격 중에 미리 누른 공격 입력을 연격이 끝나는 순간 어떻게 처리할지
public enum BufferedAttackPress
{
    None,
    ComboAttack,
    Holding
}

// 타격 이벤트 1회에 적용하는 판정 범위와 피해
[Serializable]
public struct AttackHitData
{
    [SerializeField] private float _damage;
    [SerializeField] private float _radius;
    [SerializeField, Range(0f, 360f)] private float _angle;
    [SerializeField] private float _forwardOffset;
    [SerializeField] private KnockbackType _knockback;

    public float Damage => _damage;
    public float Radius => _radius;
    public float Angle => _angle;
    public float ForwardOffset => _forwardOffset;
    public KnockbackType Knockback => _knockback;

    public AttackHitData(
        float damage,
        float radius,
        float angle,
        float forwardOffset,
        KnockbackType knockback
    )
    {
        _damage = damage;
        _radius = radius;
        _angle = angle;
        _forwardOffset = forwardOffset;
        _knockback = knockback;
    }
}

// 무기 하나의 연격 타별 판정과 강공격 판정
[Serializable]
public struct WeaponAttackData
{
    [SerializeField] private AttackHitData[] _comboHits;
    [SerializeField] private AttackHitData _chargeHit;

    public AttackHitData ChargeHit => _chargeHit;

    public WeaponAttackData(AttackHitData[] comboHits, AttackHitData chargeHit)
    {
        _comboHits = comboHits;
        _chargeHit = chargeHit;
    }

    public bool TryGetComboHit(int comboIndex, out AttackHitData hit)
    {
        bool isValid = _comboHits != null && comboIndex >= 0 && comboIndex < _comboHits.Length;
        hit = isValid ? _comboHits[comboIndex] : default;
        return isValid;
    }
}

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerCombat : MonoBehaviour
{
    [Header("연격 설정값")]
    [SerializeField] private float _nextComboLimitTime = 0.4f;
    [SerializeField] private int _maxComboIndex = 4;

    [Tooltip("연격이 시작되고 이 시간(초)이 지난 뒤 누른 공격만 기억했다가, 연격이 끝나는 순간 다음 연격으로 잇는다. 그 전 입력은 지금 나가는 공격을 보고 손을 멈추는 동안의 연타로 보고 버린다")]
    [SerializeField] private float _comboInputDelay = 0.2f;

    [Tooltip("한손검 마지막 연격(피니시)이 끝난 뒤 이 시간(초) 동안은 새 연격을 시작하지 않는다. 이동·대시·패링은 바로 할 수 있다")]
    [SerializeField] private float _oneHandFinisherRecoveryTime = 0.25f;

    [Tooltip("쌍검 마지막 연격(피니시)이 끝난 뒤 이 시간(초) 동안은 새 연격을 시작하지 않는다. 이동·대시·패링은 바로 할 수 있다")]
    [SerializeField] private float _dualBladeFinisherRecoveryTime = 0.15f;

    [Header("강공격 설정값")]
    [SerializeField] private float _attackDecisionTime = 0.2f;
    [SerializeField] private float _chargeReadyTime = 0.5f;

    [Header("공격 판정")]
    [SerializeField] private float _hitCenterHeight = 1f;

    [SerializeField]
    private WeaponAttackData _oneHandAttack = new WeaponAttackData(
        new[]
        {
            new AttackHitData(10f, 1.5f, 120f, 1f, KnockbackType.None),
            new AttackHitData(10f, 1.5f, 120f, 1f, KnockbackType.None),
            new AttackHitData(10f, 1.5f, 120f, 1f, KnockbackType.None),
            new AttackHitData(16f, 1.5f, 120f, 1f, KnockbackType.None)
        },
        new AttackHitData(25f, 1.8f, 150f, 1f, KnockbackType.Charge)
    );

    [SerializeField]
    private WeaponAttackData _dualBladeAttack = new WeaponAttackData(
        new[]
        {
            new AttackHitData(6f, 1.5f, 120f, 1f, KnockbackType.None),
            new AttackHitData(6f, 1.5f, 120f, 1f, KnockbackType.None),
            new AttackHitData(6f, 1.5f, 120f, 1f, KnockbackType.None),
            new AttackHitData(6f, 1.5f, 120f, 1f, KnockbackType.None)
        },
        new AttackHitData(18f, 3f, 360f, 0f, KnockbackType.Spin)
    );

    // 컴포넌트
    private PlayerAnimation _playerAnimation;

    // 연격
    private const int FirstComboIndex = 0;
    private float _lastAttackTime;
    private float _comboAttackStartTime;
    private bool _isDualBladeCombo;
    private int _currentComboIndex;
    private bool _isPressing;
    private float _pressStartTime;
    private Coroutine _attackHeldRoutine;

    // 연격 중에 미리 누른 공격 입력
    private bool _hasBufferedPress;
    private bool _isBufferedPressReleased;
    private float _bufferedPressTime;
    private float _bufferedReleaseTime;

    // 공격 판정
    private const int MaxHitTargets = 16;
    private const int HitMask = (1 << Layers.Enemy) | (1 << Layers.Destructible);
    private readonly Collider[] _hitColliders = new Collider[MaxHitTargets];
    private readonly List<IDamageable> _hitTargets = new List<IDamageable>(MaxHitTargets);
    private bool _isChargeAttack;
    private bool _isHitTimingPassed;

    public event Action AttackHeldEvent;

    // 공격 판정을 한 범위 (공격자 위치, 판정 중심 바닥, 공격 방향, 반경, 각도). 풀 베기처럼 적이 아닌 것도 같은 범위에 반응하게 한다
    public event Action<Vector3, Vector3, Vector3, float, float> HitAreaEvent;

    // 돌진 판정을 한 바닥 선분 (시작, 끝, 반경)
    public event Action<Vector3, Vector3, float> HitPathEvent;

    public bool IsPressing => _isPressing;

    // 지금 하는 연격·강공격의 타격 시점이 지났는지. 지났으면 대시·패링·가드로 공격을 끊을 수 있다
    public bool IsHitTimingPassed => _isHitTimingPassed;
    public bool IsComboTime => _lastAttackTime + _nextComboLimitTime > Time.time;

    // 마지막으로 한 공격이 연격의 마지막 타(피니시)인지
    private bool IsFinisherAttack => !_isChargeAttack && _currentComboIndex == _maxComboIndex - 1;

    // 피니시가 끝난 뒤 새 연격을 시작할 수 없는 후딜 시간 중인지
    private bool IsFinisherRecovering => IsFinisherAttack && Time.time < _lastAttackTime + FinisherRecoveryTime;

    private float FinisherRecoveryTime => _isDualBladeCombo ? _dualBladeFinisherRecoveryTime : _oneHandFinisherRecoveryTime;

    // 강공격 준비가 끝나, 지금 손을 떼면 강공격이 나가는 상태인지
    public bool IsChargeReady => _isPressing && Time.time - _pressStartTime >= _attackDecisionTime + _chargeReadyTime;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    private void OnDisable()
    {
        StopAttackHeldRoutine();
    }

    public void BeginAttackPress()
    {
        if (IsFinisherRecovering) return;

        _hasBufferedPress = false;
        StartPress(Time.time);
    }

    // 누름을 시작한다. 강공격 준비 판정은 누른 시각 기준이라, 이미 지난 만큼 기다리는 시간을 줄인다
    private void StartPress(float pressStartTime)
    {
        _isPressing = true;
        _pressStartTime = pressStartTime;

        StopAttackHeldRoutine();
        float waitTime = Mathf.Max(0f, _attackDecisionTime - (Time.time - pressStartTime));
        _attackHeldRoutine = StartCoroutine(AttackHeldRoutine(waitTime));
    }

    // 연격 중에 누른 공격을 기억한다. 연격이 시작된 직후 반응 유예 시간 안의 입력은 버린다.
    // 피니시 중에는 기억하지 않아, 피니시가 끝나자마자 1타가 이어지지 않게 한다
    public void BufferAttackPress()
    {
        if (IsFinisherAttack) return;
        if (Time.time - _comboAttackStartTime < _comboInputDelay) return;

        _hasBufferedPress = true;
        _isBufferedPressReleased = false;
        _bufferedPressTime = Time.time;
    }

    public void BufferAttackRelease()
    {
        if (!_hasBufferedPress) return;

        _isBufferedPressReleased = true;
        _bufferedReleaseTime = Time.time;
    }

    // 연격이 끝난 순간 기억한 공격을 꺼낸다.
    // 아직 누르는 중이면 원래 누른 시각부터 누름을 이어서 시작해, 떼거나 오래 누를 때 기존 연격·강공격 흐름을 탄다
    public BufferedAttackPress ConsumeBufferedPress()
    {
        if (!_hasBufferedPress) return BufferedAttackPress.None;

        _hasBufferedPress = false;

        if (!_isBufferedPressReleased)
        {
            StartPress(_bufferedPressTime);
            return BufferedAttackPress.Holding;
        }

        if (_bufferedReleaseTime - _bufferedPressTime >= _attackDecisionTime) return BufferedAttackPress.None;

        // 지금 누른 것으로 보고 연격을 시작해, 방금 끝난 공격의 다음 타로 이어지게 한다
        _pressStartTime = Time.time;
        return BufferedAttackPress.ComboAttack;
    }

    public PlayerAttackType EndAttackPress()
    {
        _isPressing = false;
        StopAttackHeldRoutine();

        float heldTime = Time.time - _pressStartTime;

        if (heldTime < _attackDecisionTime) return PlayerAttackType.ComboAttack;
        if (heldTime < _attackDecisionTime + _chargeReadyTime) return PlayerAttackType.ChargeCancel;

        return PlayerAttackType.ChargeAttack;
    }

    // ==========================
    // 1. 플레이어 연격
    // ==========================
    public void StartComboAttack(bool isDualBlade)
    {
        _isChargeAttack = false;
        _hasBufferedPress = false;
        _comboAttackStartTime = Time.time;
        _isDualBladeCombo = isDualBlade;
        _isHitTimingPassed = false;

        // 1. 콤보 공격 제한 시간 체크 및 갱신
        float elapsed = _pressStartTime - _lastAttackTime;
        bool isComboEnded = elapsed > _nextComboLimitTime;

        _currentComboIndex = isComboEnded ? FirstComboIndex : (_currentComboIndex + 1) % _maxComboIndex;

        // 2. 공격
        _playerAnimation.PlayAttackAnimation(_currentComboIndex);
    }

    // ==========================
    // 2. 플레이어 차징 준비
    // ==========================
    private IEnumerator AttackHeldRoutine(float waitTime)
    {
        yield return new WaitForSeconds(waitTime);

        _attackHeldRoutine = null;
        AttackHeldEvent?.Invoke();
    }

    private void StopAttackHeldRoutine()
    {
        if (_attackHeldRoutine == null) return;

        StopCoroutine(_attackHeldRoutine);
        _attackHeldRoutine = null;
    }

    // ==========================
    // 3. 플레이어 강공격
    // ==========================
    public void StartCharge()
    {
        _playerAnimation.SetChargeProgress(0f);
        _playerAnimation.PlayChargePoseAnimation(true);
    }

    public void UpdateCharge()
    {
        float ratio = (Time.time - (_pressStartTime + _attackDecisionTime)) / _chargeReadyTime;
        _playerAnimation.SetChargeProgress(ratio);
    }

    public void EndCharge()
    {
        _playerAnimation.PlayChargePoseAnimation(false);
    }

    public void StartChargeAttack()
    {
        _isChargeAttack = true;
        _isHitTimingPassed = false;
        _playerAnimation.PlayHeavyAttackAnimation();
    }

    public void EndAttack()
    {
        _lastAttackTime = Time.time;
    }

    // ==========================
    // 4. 공격 판정
    // ==========================
    // 현재 공격의 판정 범위 안 대상에게 피해를 주고, 맞은 적(Enemy 레이어) 수를 돌려준다
    public int PerformHit(bool isDualBlade)
    {
        _isHitTimingPassed = true;

        if (!TryGetCurrentHit(isDualBlade, out AttackHitData hit))
        {
            Debug.LogWarning($"[PlayerCombat] - {_currentComboIndex}타 판정 데이터가 없습니다.");
            return 0;
        }

        return PerformHitAt(transform.position + transform.forward * hit.ForwardOffset, hit, isDualBlade);
    }

    // 지정한 바닥 지점을 중심으로 판정한다. 스킬 내려찍기처럼 판정 중심이 캐릭터 앞이 아닌 공격도 같은 규칙으로 피해를 준다
    public int PerformHitAt(Vector3 groundPoint, AttackHitData hit, bool isDualBlade)
    {
        HitAreaEvent?.Invoke(transform.position, groundPoint, transform.forward, hit.Radius, hit.Angle);

        Vector3 origin = transform.position + Vector3.up * _hitCenterHeight;
        Vector3 center = groundPoint + Vector3.up * _hitCenterHeight;
        int count = Physics.OverlapSphereNonAlloc(
            center,
            hit.Radius,
            _hitColliders,
            HitMask,
            QueryTriggerInteraction.Ignore
        );

        _hitTargets.Clear();
        int hitEnemyCount = 0;

        for (int i = 0; i < count; i++)
        {
            Collider hitCollider = _hitColliders[i];
            IDamageable target = hitCollider.GetComponentInParent<IDamageable>();
            if (target == null || _hitTargets.Contains(target)) continue;

            Vector3 toTarget = hitCollider.bounds.center - transform.position;
            toTarget.y = 0f;
            if (!IsInAttackAngle(toTarget, hit.Angle)) continue;

            _hitTargets.Add(target);

            Vector3 hitPoint = hitCollider.bounds.ClosestPoint(origin);
            Vector3 hitDirection = toTarget.sqrMagnitude > Mathf.Epsilon ? toTarget.normalized : transform.forward;
            target.TakeDamage(new DamageInfo(hit.Damage, hitPoint, hitDirection, isDualBlade, false, hit.Knockback));
            Debug.Log($"[PlayerCombat] - {hitCollider.name} 적중, 피해 {hit.Damage}");

            if (hitCollider.gameObject.layer == Layers.Enemy) hitEnemyCount++;
        }

        return hitEnemyCount;
    }

    // 돌진처럼 지나간 바닥 선분을 따라 캡슐 범위로 판정한다.
    // excluded에 이미 든 대상은 건너뛰고, 새로 맞은 대상은 excluded에 더한다 (한 번의 돌진에서 같은 적을 한 번만 벤다).
    // hitPoints를 넘기면 새로 맞은 지점을 담아 준다 (타격 연출 위치)
    public int PerformHitAlong(
        Vector3 groundFrom,
        Vector3 groundTo,
        AttackHitData hit,
        bool isDualBlade,
        HashSet<IDamageable> excluded,
        List<Vector3> hitPoints
    )
    {
        HitPathEvent?.Invoke(groundFrom, groundTo, hit.Radius);

        Vector3 up = Vector3.up * _hitCenterHeight;
        int count = Physics.OverlapCapsuleNonAlloc(
            groundFrom + up,
            groundTo + up,
            hit.Radius,
            _hitColliders,
            HitMask,
            QueryTriggerInteraction.Ignore
        );

        Vector3 direction = groundTo - groundFrom;
        direction.y = 0f;
        direction = direction.sqrMagnitude > Mathf.Epsilon ? direction.normalized : transform.forward;
        int hitEnemyCount = 0;

        for (int i = 0; i < count; i++)
        {
            Collider hitCollider = _hitColliders[i];
            IDamageable target = hitCollider.GetComponentInParent<IDamageable>();
            if (target == null || !excluded.Add(target)) continue;

            Vector3 hitPoint = hitCollider.bounds.ClosestPoint(groundTo + up);
            target.TakeDamage(new DamageInfo(hit.Damage, hitPoint, direction, isDualBlade, false, hit.Knockback));
            hitPoints?.Add(hitCollider.bounds.center);
            Debug.Log($"[PlayerCombat] - {hitCollider.name} 돌진 적중, 피해 {hit.Damage}");

            if (hitCollider.gameObject.layer == Layers.Enemy) hitEnemyCount++;
        }

        return hitEnemyCount;
    }

    private bool TryGetCurrentHit(bool isDualBlade, out AttackHitData hit)
    {
        WeaponAttackData weaponAttack = isDualBlade ? _dualBladeAttack : _oneHandAttack;

        if (!_isChargeAttack) return weaponAttack.TryGetComboHit(_currentComboIndex, out hit);

        hit = weaponAttack.ChargeHit;
        return true;
    }

    private bool IsInAttackAngle(Vector3 toTarget, float angle)
    {
        if (toTarget.sqrMagnitude <= Mathf.Epsilon) return true;

        return Vector3.Angle(transform.forward, toTarget) <= angle * 0.5f;
    }

    public void ResetCombat()
    {
        EndAttackPress();
        _lastAttackTime = float.NegativeInfinity;
        _currentComboIndex = FirstComboIndex;
        _isChargeAttack = false;
        _hasBufferedPress = false;
    }
}