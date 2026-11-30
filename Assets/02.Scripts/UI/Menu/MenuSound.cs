using UnityEngine;

// 메뉴 효과음을 낸다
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
