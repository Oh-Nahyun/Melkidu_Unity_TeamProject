using System;

public enum PlayerState
{
    Locomotion,         // 대기, 이동, 달리기
    Dash,               // 대시
    ComboAttack,        // 연격
    Charge,             // 강공격 차지
    ChargeAttack,       // 강공격
    Guard,              // 패링 및 가드
    Skill,              // 스킬
    WeaponSwitch        // 무기 전환
}

public class PlayerStateMachine
{
    // 플레이어 현재 상태
    private PlayerState _currentPlayerState;
    public PlayerState CurrentPlayerState => _currentPlayerState;

    // 이벤트: 플레이어 상태 전환 시
    public event Action<PlayerState, PlayerState> StateChangeEvent;

    public PlayerStateMachine()
    {
        _currentPlayerState = PlayerState.Locomotion;
    }

    public bool TryChangeState(PlayerState nextState)
    {
        if (!CanChange(_currentPlayerState, nextState)) return false;

        PlayerState previousState = _currentPlayerState;
        _currentPlayerState = nextState;

        StateChangeEvent?.Invoke(previousState, _currentPlayerState);
        return true;
    }

    private static bool CanChange(PlayerState currentState, PlayerState nextState)
    {
        if (currentState == nextState) return false;

        switch (nextState)
        {
            case PlayerState.Locomotion:
                return true;

            case PlayerState.Dash:
            case PlayerState.Guard:
                return CanCancel(currentState);

            case PlayerState.ComboAttack:
            case PlayerState.Charge:
            case PlayerState.Skill:
            case PlayerState.WeaponSwitch:
                return currentState == PlayerState.Locomotion;

            case PlayerState.ChargeAttack:
                return currentState == PlayerState.Charge;

            default:
                return false;
        }
    }

    private static bool CanCancel(PlayerState playerState)
    {
        return playerState is PlayerState.Locomotion
            or PlayerState.Charge
            or PlayerState.Guard;
    }
}
