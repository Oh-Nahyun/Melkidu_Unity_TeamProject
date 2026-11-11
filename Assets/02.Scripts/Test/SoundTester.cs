using UnityEngine;
using UnityEngine.InputSystem;

// SoundTest 씬 전용. 키 입력으로 SoundManager 기능을 확인한다.
// 1: 3D SFX, 2: 같은 SFX 연속 호출(maxInstances 확인), 3/4: BGM A/B 크로스페이드, 5: UI, +/-: 카테고리 볼륨
public class SoundTester : MonoBehaviour
{
    private const string LogPrefix = "[SoundTester]";
    private const float GuiMargin = 10f;
    private const float GuiWidth = 420f;
    private const float GuiLineHeight = 22f;

    [SerializeField]
    private SoundCue _sfxCue;

    [SerializeField]
    private SoundCue _bgmCueA;

    [SerializeField]
    private SoundCue _bgmCueB;

    [SerializeField]
    private SoundCue _uiCue;

    [Tooltip("3D SFX를 재생할 위치. 비우면 이 오브젝트 위치")]
    [SerializeField]
    private Transform _sfxPoint;

    [Tooltip("2번 키로 한 프레임에 호출할 횟수")]
    [SerializeField]
    private int _burstCount = 10;

    [Tooltip("+/- 키로 조절할 카테고리")]
    [SerializeField]
    private SoundCategory _volumeCategory = SoundCategory.NormalMonster;

    [SerializeField]
    private float _volumeStep = 0.1f;

    [SerializeField]
    private float _bgmFadeTime = 1f;

    // OnGUI에서 재생 중인 수를 세기 위해 SoundManager의 AudioSource를 시작할 때 한 번만 가져온다.
    private AudioSource[] _managerSources;

    private void Start()
    {
        if (SoundManager.Instance == null)
        {
            Debug.LogError($"{LogPrefix} SoundManager가 없습니다.", this);
            enabled = false;
            return;
        }

        _managerSources = SoundManager.Instance.GetComponentsInChildren<AudioSource>(true);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || SoundManager.Instance == null)
            return;

        if (keyboard.digit1Key.wasPressedThisFrame)
        {
            PlaySfx();
        }

        if (keyboard.digit2Key.wasPressedThisFrame)
        {
            PlaySfxBurst();
        }

        if (keyboard.digit3Key.wasPressedThisFrame)
        {
            PlayBgm(_bgmCueA, "A");
        }

        if (keyboard.digit4Key.wasPressedThisFrame)
        {
            PlayBgm(_bgmCueB, "B");
        }

        if (keyboard.digit5Key.wasPressedThisFrame)
        {
            PlayUI();
        }

        if (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame)
        {
            ChangeVolume(_volumeStep);
        }

        if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame)
        {
            ChangeVolume(-_volumeStep);
        }
    }

    private void OnGUI()
    {
        if (SoundManager.Instance == null || _managerSources == null)
            return;

        float volume = SoundManager.Instance.GetVolume(_volumeCategory);
        DrawLine(0, $"Playing AudioSources: {CountPlayingSources()} / {_managerSources.Length}");
        DrawLine(1, $"{_volumeCategory} Volume: {volume:0.00}");
        DrawLine(2, "1 SFX | 2 SFX x10 | 3 BGM A | 4 BGM B | 5 UI | +/- Volume");
    }

    private void PlaySfx()
    {
        SoundHandle handle = SoundManager.Instance.Play(_sfxCue, GetSfxPosition());
        Debug.Log($"{LogPrefix} 1: 3D SFX 재생 = {handle.IsPlaying}", this);
    }

    private void PlaySfxBurst()
    {
        int playedCount = 0;
        for (int i = 0; i < _burstCount; i++)
        {
            if (SoundManager.Instance.Play(_sfxCue, GetSfxPosition()).IsPlaying)
            {
                playedCount++;
            }
        }

        int maxInstances = _sfxCue != null ? _sfxCue.MaxInstances : 0;
        Debug.Log($"{LogPrefix} 2: {_burstCount}번 호출 → {playedCount}개 재생 (maxInstances {maxInstances})", this);
    }

    private void PlayBgm(SoundCue cue, string label)
    {
        SoundManager.Instance.PlayBGM(cue, _bgmFadeTime);
        Debug.Log($"{LogPrefix} BGM {label} 요청 (fade {_bgmFadeTime}s)", this);
    }

    private void PlayUI()
    {
        SoundHandle handle = SoundManager.Instance.PlayUI(_uiCue);
        Debug.Log($"{LogPrefix} 5: UI 재생 = {handle.IsPlaying}", this);
    }

    private void ChangeVolume(float delta)
    {
        float next = SoundManager.Instance.GetVolume(_volumeCategory) + delta;
        SoundManager.Instance.SetVolume(_volumeCategory, next);
        Debug.Log($"{LogPrefix} {_volumeCategory} 볼륨 = {SoundManager.Instance.GetVolume(_volumeCategory):0.00}", this);
    }

    private Vector3 GetSfxPosition()
    {
        return _sfxPoint != null ? _sfxPoint.position : transform.position;
    }

    private int CountPlayingSources()
    {
        int count = 0;
        foreach (AudioSource source in _managerSources)
        {
            if (source != null && source.isPlaying)
            {
                count++;
            }
        }

        return count;
    }

    private static void DrawLine(int line, string text)
    {
        GUI.Label(new Rect(GuiMargin, GuiMargin + line * GuiLineHeight, GuiWidth, GuiLineHeight), text);
    }
}
