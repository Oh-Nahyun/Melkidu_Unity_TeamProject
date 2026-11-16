using UnityEngine;

public enum PlayerAttackType
{
    ComboAttack,
    ChargeCancel,
    ChargeAttack
}

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerCombat : MonoBehaviour
{
    [Header("연격 설정값")]
    [SerializeField] private float _nextComboLimitTime = 0.4f;
    [SerializeField] private int _maxComboIndex = 4;

    [Header("강공격 설정값")]
    [SerializeField] private float _attackDecisionTime = 0.35f;
    [SerializeField] private float _chargeReadyTime = 0.5f;

    // 컴포넌트
    private PlayerAnimation _playerAnimation;

    // 값
    private const int FirstComboIndex = 0;
    private float _lastAttackTime;
    private int _currentComboIndex;
    private bool _isPressing;
    private float _pressStartTime;
    private float _chargeStartTime;

    public bool IsPressing => _isPressing;
    public bool IsComboTime => _lastAttackTime + _nextComboLimitTime > Time.time;
    public bool IsDecisionTimeOver => _isPressing && Time.time - _pressStartTime >= _attackDecisionTime;

    private void Awake()
    {
        _playerAnimation = GetComponent<PlayerAnimation>();
    }

    public void BeginAttackPress()
    {
        _isPressing = true;
        _pressStartTime = Time.time;
    }

    public PlayerAttackType EndAttackPress()
    {
        _isPressing = false;

        float heldTime = Time.time - _pressStartTime;

        if (heldTime < _attackDecisionTime) return PlayerAttackType.ComboAttack;
        if (heldTime < _attackDecisionTime + _chargeReadyTime) return PlayerAttackType.ChargeCancel;

        return PlayerAttackType.ChargeAttack;
    }

    public void StartCharge()
    {
        _chargeStartTime = Time.time;
        _playerAnimation.SetChargeProgress(0f);
        _playerAnimation.PlayChargePoseAnimation(true);
    }

    public void UpdateCharge()
    {
        float ratio = (Time.time - _chargeStartTime) / _chargeReadyTime;
        _playerAnimation.SetChargeProgress(ratio);
    }

    public void EndCharge()
    {
        _playerAnimation.PlayChargePoseAnimation(false);
    }

    public void StartComboAttack()
    {
        // 1. 콤보 공격 제한 시간 체크 및 갱신
        float elapsed = _pressStartTime - _lastAttackTime;
        bool isComboEnded = elapsed > _nextComboLimitTime;

        _currentComboIndex = isComboEnded ? FirstComboIndex : (_currentComboIndex + 1) % _maxComboIndex;

        // 2. 공격
        _playerAnimation.PlayAttackAnimation(_currentComboIndex);
    }

    public void StartChargeAttack()
    {
        _playerAnimation.PlayHeavyAttackAnimation();
    }

    public void EndAttack()
    {
        _lastAttackTime = Time.time;
    }
}