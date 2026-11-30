using UnityEngine;

// UI 효과음과 배경 음악을 SoundManager로 낸다. 큐가 비어 있거나 SoundManager가 없으면 아무것도 하지 않는다
public static class UiSound
{
    // 곡 끝에 너무 붙여 옮기면 바로 끝나 버리므로 남겨 두는 시간 (초)
    private const float SeekEndMargin = 0.05f;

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

    // 음악을 startTime초 지점부터 튼다 (클립이 하나인 큐 기준).
    // SoundManager에는 재생 위치를 정하는 기능이 없어서, 방금 튼 BGM 소스를 찾아 재생 위치만 옮긴다
    public static void PlayMusicFrom(SoundCue cue, float fadeTime, float startTime)
    {
        if (cue == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.PlayBGM(cue, fadeTime);
        if (startTime <= 0f)
            return;

        AudioClip clip = cue.PickClip();
        if (clip == null)
            return;

        foreach (AudioSource source in SoundManager.Instance.GetComponentsInChildren<AudioSource>(true))
        {
            if (source.clip != clip || !source.isPlaying)
                continue;

            source.time = Mathf.Min(startTime, Mathf.Max(0f, clip.length - SeekEndMargin));
            return;
        }
    }

    // 큐의 곡 길이 (초, 클립이 하나인 큐 기준). 없으면 0
    public static float GetLength(SoundCue cue)
    {
        AudioClip clip = cue != null ? cue.PickClip() : null;
        return clip != null ? clip.length : 0f;
    }

    public static void StopMusic(float fadeTime)
    {
        if (SoundManager.Instance != null)
            SoundManager.Instance.StopBGM(fadeTime);
    }
}
