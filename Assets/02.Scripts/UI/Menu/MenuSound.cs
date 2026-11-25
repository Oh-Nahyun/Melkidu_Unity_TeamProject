using UnityEngine;

// 메뉴 효과음을 낸다 (타이틀 · 일시정지 · 설정 · 이어서 하기 창 공통).
// 소리는 Resources/MenuSoundSet 에서 처음 한 번 불러 온다. 씬마다 연결하지 않아도 된다.
// SoundManager.PlayUI로 내므로 일시정지(AudioListener.pause) 중에도 들린다. 소리나 SoundManager가 없으면 조용히 넘어간다.
public static class MenuSound
{
    private const string SetResourcePath = "MenuSoundSet";

    private static MenuSoundSet _set;
    private static bool _hasLoaded;

    // Domain Reload를 꺼도 이전 플레이의 참조가 남지 않게 한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _set = null;
        _hasLoaded = false;
    }

    public static void PlayMove()
    {
        MenuSoundSet set = GetSet();
        if (set != null)
            Play(set.Move);
    }

    public static void PlayConfirm()
    {
        MenuSoundSet set = GetSet();
        if (set != null)
            Play(set.Confirm);
    }

    public static void PlayCancel()
    {
        MenuSoundSet set = GetSet();
        if (set != null)
            Play(set.Cancel);
    }

    private static MenuSoundSet GetSet()
    {
        if (!_hasLoaded)
        {
            _set = Resources.Load<MenuSoundSet>(SetResourcePath);
            _hasLoaded = true;
        }

        return _set;
    }

    private static void Play(SoundCue cue)
    {
        if (cue != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayUI(cue);
    }
}
