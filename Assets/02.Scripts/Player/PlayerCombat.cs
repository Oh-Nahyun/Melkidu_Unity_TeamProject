using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerAnimation))]
public class PlayerCombat : MonoBehaviour
{
    [SerializeField] private float _nextComboLimitTime = 0.5f;
    [SerializeField] private int _maxComboIndex = 4;

    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerAnimationEventReceiver _playerAnimationEventReceiver;

    // Input System
    private InputAction _attackAction;

    // 값
    private const int FirstComboIndex = 0;
    private float _lastAttackTime;
    private int _currentComboIndex;
    private bool _isAttacking;
    public bool IsAttacking => _isAttacking;

    private void Awake()
    {
        _attackAction = InputSystem.actions.FindAction("Player/Attack");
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
        // Todo: 애니메이션 끝나는 지점에 맞춰서 isAttacking 관리
        if (_isAttacking) return;

        // 1. 콤보 공격 제한 시간 체크 및 갱신
        float elapsed = Time.time - _lastAttackTime;
        bool isComboEnded = elapsed > _nextComboLimitTime;

        _currentComboIndex = isComboEnded ? FirstComboIndex : (_currentComboIndex + 1) % _maxComboIndex;

        // 2. 공격
        _playerAnimation.PlayAttackAnimation(_currentComboIndex);
        _isAttacking = true;
    }

    private void OnAttackEnded()
    {
        _isAttacking = false;
        _lastAttackTime = Time.time;
    }
}