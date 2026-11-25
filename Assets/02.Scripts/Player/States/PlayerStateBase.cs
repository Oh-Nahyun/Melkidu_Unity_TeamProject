// 플레이어 상태 하나의 진입·매 프레임·종료 동작을 담는 기본 틀
public abstract class PlayerStateBase
{
    protected readonly PlayerStateContext _context;

    protected PlayerStateBase(PlayerStateContext context)
    {
        _context = context;
    }

    public virtual void Enter()
    {
    }

    public virtual void Exit()
    {
    }

    public virtual void Tick()
    {
    }

    // 기본 전환 규칙과 별개로, 이 상태를 지금 끊고 넘어갈 수 있는 다음 상태인지 (예: 타격 뒤 공격 캔슬)
    public virtual bool CanCancelTo(PlayerState nextState)
    {
        return false;
    }
}
