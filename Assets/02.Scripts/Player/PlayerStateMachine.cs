using System;
using UnityEngine;

public enum PlayerState
{
    Locomotion,   // 대기, 이동, 달리기
    Dash,         // 대시
    ComboAttack,  // 연격
    Charge,       // 강공격 차지
    ChargeAttack, // 강공격
    Parry,        // 패링
    Guard,        // 가드
    Skill,        // 스킬
    WeaponSwitch, // 무기 전환
    Hit,          // 피격
    GuardBreak,   // 가드 브레이크
    Dead,         // 사망
    Revive,       // 부활 후 일어나기
    DualBladeSkill // 쌍검 스킬 (분신 연속 돌진)
}

public class PlayerStateMachine
{
    private static readonly int StateCount = Enum.GetValues(typeof(PlayerState)).Length;

    // 플레이어 현재 상태
    private PlayerState _currentState;
    public PlayerState CurrentState => _currentState;

    // 상태 값마다 등록한 상태 객체
    private readonly PlayerStateBase[] _states = new PlayerStateBase[StateCount];

    public PlayerStateMachine(PlayerState initialState = PlayerState.Locomotion)
    {
        _currentState = initialState;
    }

    public void AddState(PlayerState playerState, PlayerStateBase state)
    {
        _states[(int)playerState] = state;
    }

    // 현재 상태의 매 프레임 동작을 실행한다
    public void Tick()
    {
        _states[(int)_currentState]?.Tick();
    }

    public bool TryChangeState(PlayerState nextState)
    {
        if (!CanChange(_currentState, nextState) && !CanCurrentStateCancelTo(nextState)) return false;

        ChangeState(nextState);
        return true;
    }

    // 기본 규칙으로는 막혀 있어도, 현재 상태가 지금 끊고 넘어갈 수 있다고 답하면 허용한다 (예: 타격 뒤 공격 캔슬)
    private bool CanCurrentStateCancelTo(PlayerState nextState)
    {
        PlayerStateBase state = _states[(int)_currentState];
        return state != null && state.CanCancelTo(nextState);
    }

    // 이전 상태를 정리한 뒤 다음 상태를 시작한다
    private void ChangeState(PlayerState nextState)
    {
        PlayerState previousState = _currentState;
        _currentState = nextState;
        Debug.Log($"[PlayerStateMachine.cs] - 상태 변경: {previousState} -> {nextState}");

        _states[(int)previousState]?.Exit();
        _states[(int)nextState]?.Enter();
    }

    private static bool CanChange(PlayerState currentState, PlayerState nextState)
    {
        if (currentState == PlayerState.Dead || currentState == nextState) return false;

        switch (nextState)
        {
            case PlayerState.Locomotion:
                return true;

            case PlayerState.Dash:
                return CanCancel(currentState);

            case PlayerState.Parry:
                return currentState is PlayerState.Locomotion or PlayerState.Charge;

            case PlayerState.Guard:
                return currentState is PlayerState.Parry or PlayerState.Locomotion or PlayerState.Charge;

            case PlayerState.ComboAttack:
            case PlayerState.Charge:
            case PlayerState.Skill:
            case PlayerState.DualBladeSkill:
            case PlayerState.WeaponSwitch:
                return currentState == PlayerState.Locomotion;

            case PlayerState.ChargeAttack:
                return currentState == PlayerState.Charge;

            case PlayerState.GuardBreak:
                return currentState is PlayerState.Parry or PlayerState.Guard;

            case PlayerState.Hit:
            case PlayerState.Dead:
                return true;

            default:
                return false;
        }
    }

    private static bool CanCancel(PlayerState playerState)
    {
        return playerState is PlayerState.Locomotion
            or PlayerState.Parry
            or PlayerState.Guard;
    }

    public bool TryRevive()
    {
        if (_currentState != PlayerState.Dead) return false;

        ChangeState(PlayerState.Revive);
        return true;
    }

    public void EnterRevive()
    {
        ChangeState(PlayerState.Revive);
    }
}