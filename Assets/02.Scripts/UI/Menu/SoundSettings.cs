using UnityEngine;

// 설정 화면에서 고르는 소리 크기 종류
public enum SoundSettingKind
{
    Master,
    Bgm,
    Sfx
}

// 소리 크기 설정 (0 ~ 10단계)
public static class SoundSettings
{
    public const int MaxLevel = 10;

    private const int DefaultLevel = MaxLevel;
    private const string MasterKey = "Settings.Sound.Master";
    private const string BgmKey = "Settings.Sound.Bgm";
    private const string SfxKey = "Settings.Sound.Sfx";

    public static int GetLevel(SoundSettingKind kind)
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(GetKey(kind), DefaultLevel), 0, MaxLevel);
    }

    // 저장하고 바로 소리에 넣는다
    public static void SetLevel(SoundSettingKind kind, int level)
    {
        int clamped = Mathf.Clamp(level, 0, MaxLevel);
        PlayerPrefs.SetInt(GetKey(kind), clamped);
        PlayerPrefs.Save();
        Apply(kind, clamped);
    }

    // 저장된 값을 모두 소리에 넣는다
    public static void ApplyAll()
    {
        Apply(SoundSettingKind.Master, GetLevel(SoundSettingKind.Master));
        Apply(SoundSettingKind.Bgm, GetLevel(SoundSettingKind.Bgm));
        Apply(SoundSettingKind.Sfx, GetLevel(SoundSettingKind.Sfx));
    }

    // 첫 씬이 뜬 뒤 값을 넣을 오브젝트를 만든다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyOnStart()
    {
        var applier = new GameObject(nameof(SoundSettingsApplier));
        applier.AddComponent<SoundSettingsApplier>();
    }

    private static void Apply(SoundSettingKind kind, int level)
    {
        SoundManager manager = SoundManager.Instance;
        if (manager == null)
            return;

        float volume = (float)level / MaxLevel;
        switch (kind)
        {
            case SoundSettingKind.Master:
                manager.SetMasterVolume(volume);
                break;
            case SoundSettingKind.Bgm:
                manager.SetVolume(SoundCategory.BGM, volume);
                break;
            case SoundSettingKind.Sfx:
                manager.SetSfxVolume(volume);
                manager.SetVolume(SoundCategory.UI, volume);
                break;
        }
    }

    private static string GetKey(SoundSettingKind kind)
    {
        switch (kind)
        {
            case SoundSettingKind.Bgm:
                return BgmKey;
            case SoundSettingKind.Sfx:
                return SfxKey;
            default:
                return MasterKey;
        }
    }
}
