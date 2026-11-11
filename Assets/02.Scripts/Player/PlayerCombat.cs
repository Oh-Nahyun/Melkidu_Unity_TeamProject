using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerCombat : MonoBehaviour
{
    [SerializeField] private float _nextComboLimitTime = 0.4f;
    [SerializeField] private int _maxComboIndex = 4;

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

    public bool IsAttacking => _isAttacking;
    public bool IsComboTime => _lastAttackTime + _nextComboLimitTime > Time.time;

    private void Awake()
    {
        _attackAction = InputSystem.actions.FindAction("Player/Attack");
        _playerDash = GetComponent<PlayerDash>();
        _playerAnimation = GetComponent<PlayerAnimation>();
        _playerAnimationEventReceiver = GetComponentInChildren<PlayerAnimationEventReceiver>();
    }

    private void OnEnable()
    {
        _attackAction.performed += OnAttackPerformed;
        _playerAnimationEventReceiver.AttackEndEvent += OnAttackEnded;
    }

    private void OnDisable()
    {
        _attackAction.performed -= OnAttackPerformed;
        _playerAnimationEventReceiver.AttackEndEvent -= OnAttackEnded;
    }

    private void OnAttackPerformed(InputAction.CallbackContext context)
    {
        Attack();
    }

    private void Attack()
    {
        if (_isAttacking || _playerDash.IsDashing) return;

        // 1. 콤보 공격 제한 시간 체크 및 갱신
        float elapsed = Time.time - _lastAttackTime;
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
}