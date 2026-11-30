// UI 효과음과 배경 음악을 SoundManager로 낸다. 큐가 비어 있거나 SoundManager가 없으면 아무것도 하지 않는다
public static class UiSound
{
    public static void Play(SoundCue cue)
    {
        if (cue != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayUI(cue);
    }

    public static void PlayMusic(SoundCue cue, float fadeTime)
    {
        if (cue != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayBGM(cue, fadeTime);
    }

    public static void StopMusic(float fadeTime)
    {
        if (SoundManager.Instance != null)
            SoundManager.Instance.StopBGM(fadeTime);
    }
}
