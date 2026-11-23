// SoundManager가 돌려주는 재생 핸들. 따라다니는 소리나 루프 소리를 멈출 때 쓴다.
// 소리가 끝나 슬롯이 다른 소리에 재사용되면 이 핸들은 자동으로 무효가 되어 다른 소리를 끄지 않는다.
public readonly struct SoundHandle
{
    // 재생되지 않았을 때 돌려주는 빈 핸들.
    public static readonly SoundHandle None = default;

    private readonly int _slotIndex;
    private readonly int _generation;

    public SoundHandle(int slotIndex, int generation)
    {
        _slotIndex = slotIndex;
        _generation = generation;
    }

    internal int SlotIndex => _slotIndex;
    internal int Generation => _generation;

    // 아직 이 핸들의 소리가 재생 중인가.
    public bool IsPlaying => SoundManager.Instance != null && SoundManager.Instance.IsPlaying(this);

    // 이 핸들의 소리를 멈춘다. 이미 끝났으면 아무것도 하지 않는다.
    public void Stop()
    {
        if (SoundManager.Instance == null)
            return;

        SoundManager.Instance.Stop(this);
    }

    // 이 핸들의 소리를 fadeTime초 동안 줄이며 멈춘다. 이미 끝났으면 아무것도 하지 않는다.
    public void Stop(float fadeTime)
    {
        if (SoundManager.Instance == null)
            return;

        SoundManager.Instance.Stop(this, fadeTime);
    }
}
