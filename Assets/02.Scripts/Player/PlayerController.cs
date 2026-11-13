using UnityEngine;

[RequireComponent(typeof(PlayerInputReader))]
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(PlayerCombat))]
[RequireComponent(typeof(PlayerDash))]
[RequireComponent(typeof(PlayerTurn))]
public class PlayerController : MonoBehaviour
{
    // 컴포넌트
    private PlayerInputReader _playerInputReader;
    private PlayerMovement _playerMovement;
    private PlayerCombat _playerCombat;
    private PlayerDash _playerDash;
    private PlayerTurn _playerTurn;
    private PlayerAnimationEventReceiver _playerAnimationEventReceiver;

    // 상태머신
    private PlayerStateMachine _playerStateMachine;

    private void Awake()
    {
        _playerInputReader = GetComponent<PlayerInputReader>();
        _playerMovement = GetComponent<PlayerMovement>();
        _playerCombat = GetComponent<PlayerCombat>();
        _playerDash = GetComponent<PlayerDash>();
        _playerTurn = GetComponent<PlayerTurn>();
        _playerAnimationEventReceiver = GetComponentInChildren<PlayerAnimationEventReceiver>();

        _playerStateMachine = new PlayerStateMachine();
    }

    // ==========================
    // 1. 플레이어 입력 처리 로직
    // ==========================
    private void OnEnable()
    {
        _playerInputReader.AttackDownEvent += OnAttackDown;
        _playerInputReader.AttackUpEvent += OnAttackUp;
        _playerInputReader.DashDownEvent += OnDashDown;
        _playerInputReader.GuardDownEvent += OnGuardDown;
        _playerInputReader.GuardUpEvent += OnGuardUp;
        _playerInputReader.SkillDownEvent += OnSkillDown;
        _playerInputReader.WeaponSwitchDownEvent += OnWeaponSwitchDown;

        _playerAnimationEventReceiver.AttackEndEvent += OnAttackEnded;
        _playerStateMachine.StateChangeEvent += OnStateChanged;
    }

    private void OnDisable()
    {
        _playerInputReader.AttackDownEvent -= OnAttackDown;
        _playerInputReader.AttackUpEvent -= OnAttackUp;
        _playerInputReader.DashDownEvent -= OnDashDown;
        _playerInputReader.GuardDownEvent -= OnGuardDown;
        _playerInputReader.GuardUpEvent -= OnGuardUp;
        _playerInputReader.SkillDownEvent -= OnSkillDown;
        _playerInputReader.WeaponSwitchDownEvent -= OnWeaponSwitchDown;

        _playerAnimationEventReceiver.AttackEndEvent -= OnAttackEnded;
        _playerStateMachine.StateChangeEvent -= OnStateChanged;
    }

    private void OnAttackDown()
    {
        if (_playerStateMachine.CurrentState != PlayerState.Locomotion) return;

        _playerCombat.BeginAttackPress();
    }

    private void OnAttackUp()
    {
        if (!_playerCombat.IsPressing) return;

        _playerCombat.EndAttackPress();

        if (_playerStateMachine.CurrentState == PlayerState.Charge)
        {
            _playerStateMachine.TryChangeState(_playerCombat.IsChargeReady ? PlayerState.ChargeAttack : PlayerState.Locomotion);
            return;
        }

        _playerStateMachine.TryChangeState(PlayerState.ComboAttack);
    }

    private void OnGuardDown()
    {
        Debug.Log("Guard Down");
        // _playerStateMachine.TryChangeState(PlayerState.Guard);
    }

    private void OnGuardUp()
    {
        Debug.Log("Guard Up");
        // _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void OnDashDown()
    {
        _playerStateMachine.TryChangeState(PlayerState.Dash);
    }

    private void OnSkillDown()
    {
        Debug.Log("Skill Down");
        // _playerStateMachine.TryChangeState(PlayerState.Skill);
    }

    private void OnWeaponSwitchDown()
    {
        Debug.Log("Weapon Switch Down");
        // _playerStateMachine.TryChangeState(PlayerState.WeaponSwitch);
    }

    private void OnAttackEnded()
    {
        _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void OnStateChanged(PlayerState currentState, PlayerState nextState)
    {
        ExitState(currentState);
        EnterState(nextState);
    }

    private void ExitState(PlayerState playerState)
    {
        switch (playerState)
        {
            case PlayerState.Locomotion:
                _playerTurn.StopTurn();
                break;
            case PlayerState.Charge:
                _playerCombat.EndCharge();
                break;
            case PlayerState.ComboAttack:
            case PlayerState.ChargeAttack:
                _playerCombat.EndAttack();
                break;
            case PlayerState.Dash:
                _playerDash.EndDash();
                break;
        }
    }

    private void EnterState(PlayerState playerState)
    {
        switch (playerState)
        {
            case PlayerState.Charge:
                _playerCombat.StartCharge();
                break;
            case PlayerState.ComboAttack:
                _playerCombat.StartComboAttack();
                _playerMovement.BeginAttackRotation();
                break;
            case PlayerState.ChargeAttack:
                _playerCombat.StartChargeAttack();
                _playerMovement.BeginAttackRotation();
                break;
            case PlayerState.Dash:
                _playerCombat.EndAttackPress();
                _playerMovement.BeginAttackRotation();
                _playerDash.StartDash(_playerInputReader.MoveInput);
                break;
        }
    }

    // ==========================
    // 2. 플레이어 상태 처리 로직
    // ==========================
    private void Update()
    {
        switch (_playerStateMachine.CurrentState)
        {
            case PlayerState.Locomotion:
                PerformLocomotion();
                break;
            case PlayerState.Dash:
                PerformDash();
                break;
            case PlayerState.ComboAttack:
                PerformComboAttack();
                break;
            case PlayerState.Charge:
                PerformCharge();
                break;
            case PlayerState.ChargeAttack:
                PerformChargeAttack();
                break;
            case PlayerState.Guard:
                PerformGuard();
                break;
            case PlayerState.Skill:
                PerformSkill();
                break;
            case PlayerState.WeaponSwitch:
                PerformWeaponSwitch();
                break;
        }
    }

    private void PerformLocomotion()
    {
        if (_playerCombat.IsComboTime)
        {
            _playerMovement.HoldPosition();
        }
        else
        {
            _playerMovement.Move(_playerInputReader.MoveInput, _playerInputReader.IsRunHeld);
        }

        _playerTurn.UpdateTurn(_playerMovement.IsMoving);

        if (_playerCombat.IsDecisionTimeOver) _playerStateMachine.TryChangeState(PlayerState.Charge);
    }

    private void PerformDash()
    {
        _playerMovement.HoldPosition();

        if (_playerDash.CheckDashFinished()) _playerStateMachine.TryChangeState(PlayerState.Locomotion);
    }

    private void PerformComboAttack()
    {
        _playerMovement.HoldPosition();
    }

    private void PerformCharge()
    {
        _playerMovement.Move(_playerInputReader.MoveInput, false);
        _playerCombat.UpdateCharge();
    }

    private void PerformChargeAttack()
    {
        _playerMovement.HoldPosition();
    }

    private void PerformGuard()
    {
        _playerMovement.Move(_playerInputReader.MoveInput, false);
    }

    private void PerformSkill()
    {
    }

    private void PerformWeaponSwitch()
    {
    }
}
