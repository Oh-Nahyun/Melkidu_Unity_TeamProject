using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputReader : MonoBehaviour
{
    // Action Path: Project Settings -> Input System 액션 맵에 등록됨
    private const string LookActionPath = "Player/Look";
    private const string MoveActionPath = "Player/Move";
    private const string RunActionPath = "Player/Run";
    private const string DashActionPath = "Player/Dash";
    private const string AttackActionPath = "Player/Attack";
    private const string GuardActionPath = "Player/Guard";
    private const string SkillActionPath = "Player/Skill";
    private const string WeaponSwitchActionPath = "Player/WeaponSwitch";
    private const string CameraFocusActionPath = "Player/CameraFocus";

    // Input System Action
    private InputAction _lookAction;
    private InputAction _moveAction;
    private InputAction _runAction;
    private InputAction _dashAction;
    private InputAction _attackAction;
    private InputAction _guardAction;
    private InputAction _skillAction;
    private InputAction _weaponSwitchAction;
    private InputAction _cameraFocusAction;

    // 이벤트
    public event Action AttackDownEvent;
    public event Action AttackUpEvent;
    public event Action GuardDownEvent;
    public event Action GuardUpEvent;
    public event Action DashDownEvent;
    public event Action SkillDownEvent;
    public event Action WeaponSwitchDownEvent;
    public event Action CameraFocusDownEvent;

    // 입력 유무 프로퍼티
    public Vector2 MoveInput => _moveAction.ReadValue<Vector2>();
    public Vector2 LookInput => _lookAction.ReadValue<Vector2>();
    public bool IsRunHeld => _runAction.IsPressed();
    public bool IsAttackHeld => _attackAction.IsPressed();
    public bool IsGuardHeld => _guardAction.IsPressed();

    private void Awake()
    {
        _lookAction = GetFindAction(LookActionPath);
        _moveAction = GetFindAction(MoveActionPath);
        _runAction = GetFindAction(RunActionPath);
        _dashAction = GetFindAction(DashActionPath);
        _attackAction = GetFindAction(AttackActionPath);
        _guardAction = GetFindAction(GuardActionPath);
        _skillAction = GetFindAction(SkillActionPath);
        _weaponSwitchAction = GetFindAction(WeaponSwitchActionPath);
        _cameraFocusAction = GetFindAction(CameraFocusActionPath);
    }

    private void OnEnable()
    {
        _attackAction.started += OnAttackDown;
        _attackAction.canceled += OnAttackUp;
        _guardAction.started += OnGuardDown;
        _guardAction.canceled += OnGuardUp;
        _dashAction.started += OnDashDown;
        _skillAction.started += OnSkillDown;
        _weaponSwitchAction.started += OnWeaponSwitchDown;
        _cameraFocusAction.started += OnCameraFocusDown;
    }

    private void OnDisable()
    {
        _attackAction.started -= OnAttackDown;
        _attackAction.canceled -= OnAttackUp;
        _guardAction.started -= OnGuardDown;
        _guardAction.canceled -= OnGuardUp;
        _dashAction.started -= OnDashDown;
        _skillAction.started -= OnSkillDown;
        _weaponSwitchAction.started -= OnWeaponSwitchDown;
        _cameraFocusAction.started -= OnCameraFocusDown;
    }

    private static InputAction GetFindAction(string actionPath)
    {
        return InputSystem.actions.FindAction(actionPath, throwIfNotFound: true);
    }

    private void OnAttackDown(InputAction.CallbackContext context)
    {
        AttackDownEvent?.Invoke();
    }

    private void OnAttackUp(InputAction.CallbackContext context)
    {
        AttackUpEvent?.Invoke();
    }

    private void OnGuardDown(InputAction.CallbackContext context)
    {
        GuardDownEvent?.Invoke();
    }

    private void OnGuardUp(InputAction.CallbackContext context)
    {
        GuardUpEvent?.Invoke();
    }

    private void OnDashDown(InputAction.CallbackContext context)
    {
        DashDownEvent?.Invoke();
    }

    private void OnSkillDown(InputAction.CallbackContext context)
    {
        SkillDownEvent?.Invoke();
    }

    private void OnWeaponSwitchDown(InputAction.CallbackContext context)
    {
        WeaponSwitchDownEvent?.Invoke();
    }

    private void OnCameraFocusDown(InputAction.CallbackContext context)
    {
        CameraFocusDownEvent?.Invoke();
    }
}
