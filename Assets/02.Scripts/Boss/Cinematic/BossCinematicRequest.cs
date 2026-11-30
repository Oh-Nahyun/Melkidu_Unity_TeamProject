using System;

// 보스 연출 하나(첫 등장 · 페이즈 전환 · 사망)를 연출 매니저(CinematicManager)에 맡기는 연결.
// 보스는 연출을 직접 시작하지 않고 이것을 매니저에 요청한다. 매니저가 차례가 되면 Play 를 불러 연출을 시작하고,
// 연출이 끝나거나 끊기면 Complete 로 매니저에 알린다. 씬에 매니저가 없으면 바로 재생한다.
// 보스 연출은 조작 막기 · HUD 숨기기 · 레터박스를 스스로 하므로 매니저의 공통 처리는 쓰지 않는다.
// skip 을 넘기면 재생 중에 매니저의 건너뛰기(ESC 두 번)로 건너뛸 수 있다
public sealed class BossCinematicRequest : ICinematic
{
    private readonly Action _play;
    private readonly Action _skip;
    private Action _onFinished;
    private bool _isCompleted;

    public BossCinematicRequest(string name, Action play, Action skip = null)
    {
        Name = name;
        _play = play;
        _skip = skip;
    }

    public string Name { get; }

    public bool LocksPlayerInput => false;

    public bool HidesHud => false;

    public bool CanSkip => _skip != null && HasStarted && !_isCompleted;

    // 매니저가 차례를 주어 연출을 시작했는지 (false 면 아직 줄 서 있다)
    public bool HasStarted { get; private set; }

    // 매니저가 있으면 맡기고(앞 연출이 있으면 끝난 뒤 재생), 없으면 바로 재생한다
    public void Submit()
    {
        if (CinematicManager.Instance != null)
        {
            CinematicManager.Instance.Request(this);
            return;
        }

        Play(null);
    }

    public void Play(Action onFinished)
    {
        _onFinished = onFinished;

        // 차례가 오기 전에 취소됐으면 재생하지 않고 바로 끝낸다
        if (_isCompleted)
        {
            Action finished = _onFinished;
            _onFinished = null;
            finished?.Invoke();
            return;
        }

        HasStarted = true;
        _play?.Invoke();
    }

    public void Skip()
    {
        if (CanSkip)
            _skip();
    }

    // 연출이 끝났거나 끊겼을 때 (차례가 오기 전에 취소돼도) 부른다. 여러 번 불러도 한 번만 알린다
    public void Complete()
    {
        if (_isCompleted) return;

        _isCompleted = true;

        Action finished = _onFinished;
        _onFinished = null;
        finished?.Invoke();
    }
}
