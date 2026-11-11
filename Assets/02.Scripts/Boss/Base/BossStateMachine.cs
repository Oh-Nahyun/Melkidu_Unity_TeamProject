using System;

public class BossStateMachine
{
    /// <summary>
    /// 보스 현재 상태
    /// </summary>
    public BossState CurrentState { get; private set; }

    /// <summary>
    /// 상태 변경 알림을 위한 액션 변수
    /// </summary>
    public event Action<BossState, BossState> StateChanged;

    public BossStateMachine(BossState initialState)
    {
        CurrentState = initialState;
    }

    public bool ChangeState(BossState next)
    {
        if (!CanChange(CurrentState, next)) return false;

        BossState previous = CurrentState;
        CurrentState = next;

        StateChanged?.Invoke(previous, next);
        return true;
    }

    private bool CanChange(BossState current, BossState next)
    {
        if (current == next) return false;
        if (current == BossState.Dead) return false;

        switch (next)
        {
            case BossState.Combat:
            case BossState.Dead:
                return true;
            case BossState.Groggy:
            {
                if (current == BossState.Combat) return true;
                else return false;
            }
            case BossState.PhaseTransition:
            {
                if (current == BossState.Combat || current == BossState.Groggy) return true;
                else return false;
            }
            default:
                return false;
        }
    }
}