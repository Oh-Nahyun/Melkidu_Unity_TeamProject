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
}
