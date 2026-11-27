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

    private int _inputLockCount;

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
    public bool IsInputReading => _inputLockCount == 0;
    public Vector2 MoveInput => IsInputReading ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
    public Vector2 LookInput => IsInputReading ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
    public bool IsRunHeld => IsInputReading && _runAction.IsPressed();
    public bool IsAttackHeld => IsInputReading && _attackAction.IsPressed();
    public bool IsGuardHeld => IsInputReading && _guardAction.IsPressed();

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

    public void DisableInputReading()
    {
        _inputLockCount++;
    }

    public void EnableInputReading()
    {
        _inputLockCount = Mathf.Max(0, _inputLockCount - 1);
    }

    private static InputAction GetFindAction(string actionPath)
    {
        return InputSystem.actions.FindAction(actionPath, throwIfNotFound: true);
    }

    private void OnAttackDown(InputAction.CallbackContext context)
    {
        if (!IsInputReading) return;

        AttackDownEvent?.Invoke();
    }

    private void OnAttackUp(InputAction.CallbackContext context)
    {
        if (!IsInputReading) return;

        AttackUpEvent?.Invoke();
    }

    private void OnGuardDown(InputAction.CallbackContext context)
    {
        if (!IsInputReading) return;

        GuardDownEvent?.Invoke();
    }

    private void OnGuardUp(InputAction.CallbackContext context)
    {
        if (!IsInputReading) return;

        GuardUpEvent?.Invoke();
    }

    private void OnDashDown(InputAction.CallbackContext context)
    {
        if (!IsInputReading) return;

        DashDownEvent?.Invoke();
    }

    private void OnSkillDown(InputAction.CallbackContext context)
    {
        if (!IsInputReading) return;

        SkillDownEvent?.Invoke();
    }

    private void OnWeaponSwitchDown(InputAction.CallbackContext context)
    {
        if (!IsInputReading) return;

        WeaponSwitchDownEvent?.Invoke();
    }

    private void OnCameraFocusDown(InputAction.CallbackContext context)
    {
        if (!IsInputReading) return;

        CameraFocusDownEvent?.Invoke();
    }
}
