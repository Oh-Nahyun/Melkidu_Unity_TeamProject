using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerCombat : MonoBehaviour
{
    [Header("연격 설정값")]
    [SerializeField] private float _nextComboLimitTime = 0.4f;
    [SerializeField] private int _maxComboIndex = 4;

    [Header("강공격 설정값")]
    [SerializeField] private float _attackDecisionTime = 0.35f;
    [SerializeField] private float _chargeReadyTime = 0.5f;

    private enum ChargeState
    {
        None,
        Deciding,
        Charging,
        Ready
    }

    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerDash _playerDash;
    private PlayerAnimationEventReceiver _playerAnimationEventReceiver;

    // Input System
    private InputAction _attackAction;

    // 이벤트
    public event Action AttackStartEvent;

    // 값
    private const int FirstComboIndex = 0;
    private float _lastAttackTime;
    private int _currentComboIndex;
    private bool _isAttacking;
    private ChargeState _chargeState;
    private float _pressStartTime;
    private float _chargeStartTime;

    public bool IsAttacking => _isAttacking;
    public bool IsComboTime => _lastAttackTime + _nextComboLimitTime > Time.time;
    public bool IsCharging => _chargeState == ChargeState.Charging || _chargeState == ChargeState.Ready;

    private void Awake()
    {
        _attackAction = InputSystem.actions.FindAction("Player/Attack");
        _playerDash = GetComponent<PlayerDash>();
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerAnimationEventReceiver = GetComponentInChildren<PlayerAnimationEventReceiver>();
    }

    private void OnEnable()
    {
        _attackAction.started += OnAttackStarted;
        _attackAction.canceled += OnAttackReleased;
        _playerAnimationEventReceiver.AttackEndEvent += OnAttackEnded;
    }

    private void OnDisable()
    {
        _attackAction.started -= OnAttackStarted;
        _attackAction.canceled -= OnAttackReleased;
        _playerAnimationEventReceiver.AttackEndEvent -= OnAttackEnded;

        CancelCharge();
    }

    private void Update()
    {
        if (_chargeState != ChargeState.None && _playerDash.IsDashing)
        {
            CancelCharge();
            return;
        }

        switch (_chargeState)
        {
            case ChargeState.Deciding:
                UpdateDeciding();
                break;
            case ChargeState.Charging:
                UpdateCharging();
                break;
        }
    }

    private void UpdateDeciding()
    {
        if (Time.time - _pressStartTime < _attackDecisionTime) return;

        StartCharge();
    }

    private void StartCharge()
    {
        _chargeState = ChargeState.Charging;
        _chargeStartTime = Time.time;
        _playerAnimation.SetChargeProgress(0f);
        _playerAnimation.PlayChargePoseAnimation(true);
    }

    private void UpdateCharging()
    {
        float ratio = (Time.time - _chargeStartTime) / _chargeReadyTime;
        _playerAnimation.SetChargeProgress(ratio);

        if (ratio < 1f) return;

        _chargeState = ChargeState.Ready;
    }

    private void CancelCharge()
    {
        if (IsCharging)
        {
            _playerAnimation.PlayChargePoseAnimation(false);
        }

        _chargeState = ChargeState.None;
    }


    private void OnAttackStarted(InputAction.CallbackContext context)
    {
        if (_isAttacking || _playerDash.IsDashing) return;

        _chargeState = ChargeState.Deciding;
        _pressStartTime = Time.time;
    }

    private void OnAttackReleased(InputAction.CallbackContext context)
    {
        switch (_chargeState)
        {
            case ChargeState.Deciding:
                _chargeState = ChargeState.None;
                Attack();
                break;
            case ChargeState.Charging:
                CancelCharge();
                break;
            case ChargeState.Ready:
                HeavyAttack();
                break;
        }
    }

    private void Attack()
    {
        if (_isAttacking || _playerDash.IsDashing) return;

        // 1. 콤보 공격 제한 시간 체크 및 갱신
        float elapsed = _pressStartTime - _lastAttackTime;
        bool isComboEnded = elapsed > _nextComboLimitTime;

        _currentComboIndex = isComboEnded ? FirstComboIndex : (_currentComboIndex + 1) % _maxComboIndex;

        // 2. 공격
        _playerAnimation.PlayAttackAnimation(_currentComboIndex);
        _isAttacking = true;
        AttackStartEvent?.Invoke();
    }

    private void OnAttackEnded()
    {
        _isAttacking = false;
        _lastAttackTime = Time.time;
    }

    private void HeavyAttack()
    {
        _chargeState = ChargeState.None;
        _playerAnimation.PlayChargePoseAnimation(false);
        _playerAnimation.PlayHeavyAttackAnimation();
        _isAttacking = true;
        AttackStartEvent?.Invoke();
    }
}