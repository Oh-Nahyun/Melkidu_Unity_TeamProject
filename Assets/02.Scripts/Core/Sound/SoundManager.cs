using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// 게임 전체의 효과음·BGM 재생을 맡는 싱글톤.
// 씬에 배치하지 않는다. 플레이가 시작되면 Resources/SoundManager 프리팹(없으면 빈 오브젝트)으로 자동 생성된다.
// 미리 만든 AudioSource 풀만 돌려 쓰므로 재생 중에는 GameObject를 만들지 않는다.
public class SoundManager : MonoBehaviour
{
    // Resources 폴더 기준 프리팹 경로. Mixer를 연결한 프리팹을 여기에 두면 그걸 생성한다.
    private const string PrefabResourcePath = "SoundManager";

    // BGM 크로스페이드에 쓰는 전용 AudioSource 수.
    private const int BgmSourceCount = 2;

    // 앞 곡을 예약 재생할 때 지금부터 이만큼 뒤에 시작한다 (초). 시작 시각을 정확히 알아야 뒤 곡을 틈 없이 이을 수 있다.
    private const double BgmScheduleDelay = 0.1;

    // 앞 곡의 실제 재생 위치가 예약한 시각보다 이만큼 넘게 늦으면 (클립을 불러오느라) 실제 위치로 끝나는 시각을 다시 잡는다 (초).
    private const double BgmLateStartTolerance = 0.05;

    // 볼륨 0을 dB로 바꿀 때 쓰는 값. AudioMixer의 최저값이다.
    private const float MutedDecibel = -80f;

    // 20 * log10(0.0001) = -80dB. 이보다 작은 값은 무음으로 본다.
    private const float MinAudibleLinear = 0.0001f;

    // 선형 볼륨 ↔ dB 변환 계수 (dB = 20 * log10(linear)).
    private const float DecibelPerLog = 20f;

    private const float MaxLinearVolume = 1f;

    // 카테고리 피치 배율의 기본값과 허용 범위. AudioSource 피치는 3까지라 배율도 그 안에서만 받는다.
    private const float DefaultPitchMultiplier = 1f;
    private const float MinPitchMultiplier = 0.1f;
    private const float MaxPitchMultiplier = 3f;

    // AudioMixer의 Exposed Parameter 이름. 카테고리별 이름은 GetVolumeParameter에 있다.
    private const string MasterVolumeParameter = "Vol_Master";
    private const string SfxVolumeParameter = "Vol_SFX";

    private static readonly int CategoryCount = Enum.GetValues(typeof(SoundCategory)).Length;

    [Tooltip("MainMixer. 비어 있으면 볼륨 설정은 무시되고 소리는 기본 출력으로 나간다")]
    [SerializeField]
    private AudioMixer _mixer;

    [Tooltip("카테고리별 출력 그룹. 빠진 카테고리는 기본 출력으로 나간다")]
    [SerializeField]
    private CategoryOutput[] _categoryOutputs;

    [Tooltip("효과음용 AudioSource 수. 시작할 때 한 번만 만든다")]
    [SerializeField]
    private int _poolSize = 32;

    private Slot[] _slots;
    private AudioMixerGroup[] _groupByCategory;
    private float[] _categoryVolumes;

    // 카테고리별 피치 배율. 큐가 고른 피치에 곱한다 (예: 보스 2페이즈에 Boss만 높인다).
    private float[] _categoryPitchMultipliers;
    private float _masterVolume = MaxLinearVolume;
    private float _sfxVolume = MaxLinearVolume;

    // 큐별 동시 재생 수와 마지막 재생 시각. 큐마다 처음 한 번만 항목을 만든다.
    private readonly Dictionary<SoundCue, CueState> _cueStates = new Dictionary<SoundCue, CueState>();

    // 같은 경고가 매 프레임 쌓이지 않도록 한 번만 남긴다.
    private readonly HashSet<SoundCue> _warnedEmptyCues = new HashSet<SoundCue>();
    private readonly HashSet<string> _warnedParameters = new HashSet<string>();
    private bool _hasWarnedMissingMixer;

    private AudioSource[] _bgmSources;
    private int _activeBgmIndex;
    private Coroutine _bgmFadeRoutine;

    // 앞 곡이 끝나면 이어 틀 뒤 곡. 예약해 둔 소스는 아직 시작 전에 다른 BGM이 오면 지운다.
    private Coroutine _bgmQueueRoutine;
    private AudioSource _queuedBgmSource;

    public static SoundManager Instance { get; private set; }

    // Domain Reload를 꺼도 이전 플레이의 인스턴스 참조가 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    // 어느 씬에서 시작해도 첫 씬이 로드되기 전에 만들어 둔다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateInstance()
    {
        if (Instance != null)
            return;

        SoundManager prefab = Resources.Load<SoundManager>(PrefabResourcePath);
        if (prefab != null)
        {
            SoundManager instance = Instantiate(prefab);
            instance.name = nameof(SoundManager);
            return;
        }

        var managerObject = new GameObject(nameof(SoundManager));
        managerObject.AddComponent<SoundManager>();
    }

    private void Awake()
    {
        // 씬에 따로 배치된 것이 있으면 먼저 만들어진 쪽만 남긴다.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        BuildGroupLookup();
        CreateSlots();
        CreateBgmSources();

        _categoryVolumes = new float[CategoryCount];
        _categoryPitchMultipliers = new float[CategoryCount];
        for (int i = 0; i < CategoryCount; i++)
        {
            _categoryVolumes[i] = MaxLinearVolume;
            _categoryPitchMultipliers[i] = DefaultPitchMultiplier;
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        StopBgmQueue();

        if (_bgmFadeRoutine == null)
            return;

        StopCoroutine(_bgmFadeRoutine);
        _bgmFadeRoutine = null;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void LateUpdate()
    {
        // 다 끝난 슬롯을 돌려받고, 따라다니는 소리는 대상 위치로 옮긴다.
        // 애니메이션으로 움직인 뒤의 위치를 쓰도록 LateUpdate에서 처리한다.
        // 중복으로 생겨 파괴 예약된 인스턴스는 풀이 없으므로 건너뛴다.
        if (_slots == null)
            return;

        for (int i = 0; i < _slots.Length; i++)
        {
            Slot slot = _slots[i];
            if (!slot.IsActive)
                continue;

            if (IsFinished(slot))
            {
                ReleaseSlot(slot);
                continue;
            }

            if (slot.IsFadingOut && UpdateFadeOut(slot))
                continue;

            if (slot.IsFollowing)
            {
                UpdateFollow(slot);
            }
        }
    }

    // 지정한 위치에서 재생한다. 루프 큐라면 반환된 핸들로 멈춘다.
    public SoundHandle Play(SoundCue cue, Vector3 position)
    {
        return PlayInternal(cue, position, null, false);
    }

    // 대상을 따라다니며 재생한다. 대상이 파괴되거나 비활성화되면 루프 소리는 멈추고, 1회 소리는 마지막 위치에서 끝까지 재생한다.
    public SoundHandle Play(SoundCue cue, Transform follow)
    {
        if (follow == null)
        {
            Debug.LogWarning($"{nameof(SoundManager)}: 따라갈 Transform이 null입니다. ({GetCueName(cue)})", this);
            return SoundHandle.None;
        }

        return PlayInternal(cue, follow.position, follow, false);
    }

    // UI 소리를 2D로 재생한다. 일시정지(AudioListener.pause) 중에도 들린다.
    public SoundHandle PlayUI(SoundCue cue)
    {
        return PlayInternal(cue, Vector3.zero, null, true);
    }

    // 핸들의 소리를 멈춘다. 이미 끝났거나 다른 소리로 바뀐 슬롯이면 무시한다.
    public void Stop(SoundHandle handle)
    {
        if (!TryGetSlot(handle, out Slot slot))
            return;

        ReleaseSlot(slot);
    }

    // 핸들의 소리를 fadeTime초 동안 줄이며 멈춘다. 0 이하면 바로 멈춘다. 줄이는 중에 다시 부르면 지금 볼륨에서 다시 줄인다.
    public void Stop(SoundHandle handle, float fadeTime)
    {
        if (!TryGetSlot(handle, out Slot slot))
            return;

        if (fadeTime <= 0f)
        {
            ReleaseSlot(slot);
            return;
        }

        slot.IsFadingOut = true;
        slot.FadeStartVolume = slot.Source.volume;
        slot.FadeDuration = fadeTime;
        slot.FadeElapsed = 0f;
    }

    // 핸들의 소리가 아직 재생 중인가.
    public bool IsPlaying(SoundHandle handle)
    {
        return TryGetSlot(handle, out _);
    }

    // BGM을 바꾼다. 이전 BGM과 fadeTime초 동안 크로스페이드한다. 같은 클립이 재생 중이면 다시 시작하지 않는다.
    // 출력은 항상 BGM 그룹이고, 피치는 바꾸지 않는다.
    public void PlayBGM(SoundCue cue, float fadeTime = 1f)
    {
        AudioClip clip = cue != null ? cue.PickClip() : null;
        if (clip == null)
        {
            WarnEmptyCue(cue);
            return;
        }

        AudioSource current = _bgmSources[_activeBgmIndex];
        if (current.isPlaying && current.clip == clip)
            return;

        StopBgmQueue();

        _activeBgmIndex = (_activeBgmIndex + 1) % BgmSourceCount;
        AudioSource next = _bgmSources[_activeBgmIndex];
        next.clip = clip;
        next.loop = cue.Loop;
        next.outputAudioMixerGroup = GetGroup(SoundCategory.BGM);
        next.volume = 0f;
        next.Play();

        StartBgmFade(next, cue.Volume, current, fadeTime);
    }

    // 앞 곡(intro)으로 BGM을 바꾸고, 앞 곡이 끝나는 순간 뒤 곡(loop)을 틈 없이 이어 튼다.
    // 등장곡 → 반복곡처럼 이어지는 곡이 두 파일로 나뉘어 있을 때 쓴다. 앞 곡은 큐의 Loop 설정과 관계없이 한 번만 튼다.
    public void PlayBGM(SoundCue intro, SoundCue loop, float fadeTime)
    {
        AudioClip clip = intro != null ? intro.PickClip() : null;
        if (clip == null)
        {
            WarnEmptyCue(intro);
            if (loop != null)
                PlayBGM(loop, fadeTime);
            return;
        }

        AudioSource current = _bgmSources[_activeBgmIndex];
        if (current.isPlaying && current.clip == clip)
            return;

        StopBgmQueue();

        AudioClip loopClip = loop != null ? loop.PickClip() : null;
        if (loopClip != null)
            loopClip.LoadAudioData();

        clip.LoadAudioData();

        _activeBgmIndex = (_activeBgmIndex + 1) % BgmSourceCount;
        AudioSource next = _bgmSources[_activeBgmIndex];
        next.clip = clip;
        next.loop = false;
        next.outputAudioMixerGroup = GetGroup(SoundCategory.BGM);
        next.volume = 0f;

        double startTime = AudioSettings.dspTime + BgmScheduleDelay;
        next.PlayScheduled(startTime);

        StartBgmFade(next, intro.Volume, current, fadeTime);

        if (loopClip != null)
            _bgmQueueRoutine = StartCoroutine(QueueBgm(next, startTime, loop, loopClip));
        else if (loop != null)
            WarnEmptyCue(loop);
    }

    // 재생 중인 BGM을 fadeTime초 동안 줄인 뒤 멈춘다.
    public void StopBGM(float fadeTime = 1f)
    {
        StopBgmQueue();

        AudioSource current = _bgmSources[_activeBgmIndex];
        StartBgmFade(null, 0f, current, fadeTime);

        // 크로스페이드 도중이었다면 나머지 하나는 바로 멈춘다.
        for (int i = 0; i < BgmSourceCount; i++)
        {
            if (i == _activeBgmIndex)
                continue;

            StopBgmSource(_bgmSources[i]);
        }
    }

    // 카테고리 볼륨(0~1)을 Mixer의 Exposed Parameter에 dB로 설정한다. Mixer가 없으면 값만 저장하고 무시한다.
    public void SetVolume(SoundCategory category, float linear01)
    {
        int index = (int)category;
        if (index < 0 || index >= CategoryCount)
            return;

        _categoryVolumes[index] = Mathf.Clamp01(linear01);
        ApplyVolume(GetVolumeParameter(category), _categoryVolumes[index]);
    }

    // 카테고리 볼륨(0~1)을 돌려준다. Mixer에 값이 있으면 그 값을, 없으면 마지막으로 설정한 값을 돌려준다.
    public float GetVolume(SoundCategory category)
    {
        int index = (int)category;
        if (index < 0 || index >= CategoryCount)
            return MaxLinearVolume;

        return ReadVolume(GetVolumeParameter(category), _categoryVolumes[index]);
    }

    // 전체 볼륨(0~1)을 Vol_Master에 dB로 설정한다.
    public void SetMasterVolume(float linear01)
    {
        _masterVolume = Mathf.Clamp01(linear01);
        ApplyVolume(MasterVolumeParameter, _masterVolume);
    }

    // 전체 볼륨(0~1)을 돌려준다.
    public float GetMasterVolume()
    {
        return ReadVolume(MasterVolumeParameter, _masterVolume);
    }

    // 효과음 전체(Player·몬스터·Environment, BGM·UI 제외) 볼륨(0~1)을 Vol_SFX에 dB로 설정한다.
    public void SetSfxVolume(float linear01)
    {
        _sfxVolume = Mathf.Clamp01(linear01);
        ApplyVolume(SfxVolumeParameter, _sfxVolume);
    }

    // 효과음 전체 볼륨(0~1)을 돌려준다.
    public float GetSfxVolume()
    {
        return ReadVolume(SfxVolumeParameter, _sfxVolume);
    }

    // 카테고리 효과음의 피치 배율을 정한다 (1 = 원래 피치). 큐가 고른 피치에 곱하고, 지금 재생 중인 그 카테고리 소리에도 바로 적용한다.
    // 반음 단위로 올리려면 Mathf.Pow(2f, 반음 / 12f)를 넘긴다 (1반음 ≈ 1.06, 2반음 ≈ 1.12).
    // AudioSource 피치라서 높일수록 소리가 빨라지고 짧아진다. BGM은 PlayBGM 전용 소스라 영향받지 않는다.
    // 큐에서 '카테고리 피치 배율 무시'(IgnoreCategoryPitch)를 켠 소리는 배율을 받지 않는다.
    // 씬이 바뀌면 모든 카테고리가 1로 돌아간다.
    public void SetPitchMultiplier(SoundCategory category, float multiplier)
    {
        int index = (int)category;
        if (index < 0 || index >= CategoryCount)
            return;

        _categoryPitchMultipliers[index] = Mathf.Clamp(multiplier, MinPitchMultiplier, MaxPitchMultiplier);
        ApplyPitchToPlaying(category);
    }

    // 카테고리 피치 배율을 돌려준다.
    public float GetPitchMultiplier(SoundCategory category)
    {
        int index = (int)category;
        if (index < 0 || index >= CategoryCount)
            return DefaultPitchMultiplier;

        return _categoryPitchMultipliers[index];
    }

    // 모든 카테고리 피치 배율을 1로 되돌린다.
    public void ResetPitchMultipliers()
    {
        for (int i = 0; i < CategoryCount; i++)
        {
            _categoryPitchMultipliers[i] = DefaultPitchMultiplier;
        }

        if (_slots == null)
            return;

        foreach (Slot slot in _slots)
        {
            if (slot.IsActive)
            {
                slot.Source.pitch = slot.BasePitch;
            }
        }
    }

    // 재생 중인 소리는 큐가 처음 고른 피치(BasePitch)에 새 배율을 곱해 다시 맞춘다.
    private void ApplyPitchToPlaying(SoundCategory category)
    {
        if (_slots == null)
            return;

        float multiplier = GetPitchMultiplier(category);

        foreach (Slot slot in _slots)
        {
            if (slot.IsActive && slot.Cue != null && slot.Cue.Category == category && !slot.Cue.IgnoreCategoryPitch)
            {
                slot.Source.pitch = slot.BasePitch * multiplier;
            }
        }
    }

    // 큐에 곱할 피치 배율. 배율을 받지 않기로 한 큐(발소리 등)는 1이다.
    private float GetPitchMultiplierFor(SoundCue cue)
    {
        return cue.IgnoreCategoryPitch ? DefaultPitchMultiplier : GetPitchMultiplier(cue.Category);
    }

    // 다른 씬으로 넘어가면 이전 씬에서 바꾼 피치(예: 보스 2페이즈)가 남지 않게 되돌린다.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || _slots == null)
            return;

        ResetPitchMultipliers();
    }

    private SoundHandle PlayInternal(SoundCue cue, Vector3 position, Transform follow, bool isUI)
    {
        if (cue == null)
        {
            WarnEmptyCue(cue);
            return SoundHandle.None;
        }

        // 잡몹 여러 마리가 같은 소리를 동시에 낼 때 겹침을 제한한다.
        CueState state = GetCueState(cue);
        float now = Time.unscaledTime;
        if (state.ActiveCount >= cue.MaxInstances)
            return SoundHandle.None;

        if (now - state.LastPlayTime < cue.Cooldown)
            return SoundHandle.None;

        // 제한을 통과한 뒤에 고른다. 먼저 고르면 재생되지 않은 클립이 '직전 클립'으로 기록된다.
        AudioClip clip = cue.PickClip();
        if (clip == null)
        {
            WarnEmptyCue(cue);
            return SoundHandle.None;
        }

        int slotIndex = AcquireSlot(cue.Priority);
        if (slotIndex < 0)
            return SoundHandle.None;

        Slot slot = _slots[slotIndex];
        AudioSource source = slot.Source;
        source.clip = clip;
        source.outputAudioMixerGroup = GetGroup(cue.Category);
        source.volume = cue.Volume;
        slot.BasePitch = cue.PickPitch();
        source.pitch = slot.BasePitch * GetPitchMultiplierFor(cue);
        source.loop = cue.Loop;
        source.priority = cue.Priority;
        source.spatialBlend = isUI ? 0f : cue.SpatialBlend;
        source.minDistance = cue.MinDistance;
        source.maxDistance = cue.MaxDistance;
        source.ignoreListenerPause = isUI;
        slot.Transform.position = position;

        slot.IsActive = true;
        slot.Cue = cue;
        slot.Follow = follow;
        slot.IsFollowing = follow != null;
        slot.StartTime = now;
        source.Play();

        state.ActiveCount++;
        state.LastPlayTime = now;

        return new SoundHandle(slotIndex, slot.Generation);
    }

    // 빈 슬롯을 찾는다. 없으면 같거나 덜 중요한 1회 소리 중 가장 오래된 것을 끊고 그 자리를 쓴다.
    private int AcquireSlot(int priority)
    {
        int stealIndex = -1;
        float oldestStartTime = float.MaxValue;

        for (int i = 0; i < _slots.Length; i++)
        {
            Slot slot = _slots[i];
            if (!slot.IsActive)
                return i;

            // priority는 숫자가 클수록 덜 중요하다. 루프 소리는 끊지 않는다.
            bool canSteal = !slot.Source.loop && slot.Source.priority >= priority;
            if (canSteal && slot.StartTime < oldestStartTime)
            {
                oldestStartTime = slot.StartTime;
                stealIndex = i;
            }
        }

        if (stealIndex >= 0)
        {
            ReleaseSlot(_slots[stealIndex]);
        }

        return stealIndex;
    }

    private void ReleaseSlot(Slot slot)
    {
        slot.Source.Stop();
        slot.Source.clip = null;

        if (slot.Cue != null && _cueStates.TryGetValue(slot.Cue, out CueState state) && state.ActiveCount > 0)
        {
            state.ActiveCount--;
        }

        slot.IsActive = false;
        slot.Cue = null;
        slot.Follow = null;
        slot.IsFollowing = false;
        slot.IsFadingOut = false;

        // 이전 핸들이 재사용된 슬롯을 멈추지 못하게 세대를 올린다.
        slot.Generation++;
    }

    // 줄이며 멈추는 중인 소리의 볼륨을 낮춘다. 다 줄었으면 슬롯을 돌려받고 true를 돌려준다.
    // 재생 시각과 같은 기준(unscaled)으로 세어 일시정지·슬로 모션에도 같은 시간에 끝난다.
    private bool UpdateFadeOut(Slot slot)
    {
        slot.FadeElapsed += Time.unscaledDeltaTime;
        float t = slot.FadeElapsed / slot.FadeDuration;
        if (t >= 1f)
        {
            ReleaseSlot(slot);
            return true;
        }

        slot.Source.volume = Mathf.Lerp(slot.FadeStartVolume, 0f, t);
        return false;
    }

    private bool IsFinished(Slot slot)
    {
        // AudioListener.pause로 멈춘 소리는 끝난 것이 아니다.
        if (AudioListener.pause && !slot.Source.ignoreListenerPause)
            return false;

        return !slot.Source.isPlaying;
    }

    private void UpdateFollow(Slot slot)
    {
        bool hasTarget = slot.Follow != null && slot.Follow.gameObject.activeInHierarchy;
        if (hasTarget)
        {
            slot.Transform.position = slot.Follow.position;
            return;
        }

        // 대상이 사라졌다. 루프는 멈추고, 1회 소리는 마지막 위치에서 끝까지 재생한다.
        if (slot.Source.loop)
        {
            ReleaseSlot(slot);
            return;
        }

        slot.Follow = null;
        slot.IsFollowing = false;
    }

    private bool TryGetSlot(SoundHandle handle, out Slot slot)
    {
        slot = null;
        if (_slots == null || handle.SlotIndex < 0 || handle.SlotIndex >= _slots.Length)
            return false;

        Slot candidate = _slots[handle.SlotIndex];
        if (!candidate.IsActive || candidate.Generation != handle.Generation)
            return false;

        slot = candidate;
        return true;
    }

    private CueState GetCueState(SoundCue cue)
    {
        if (!_cueStates.TryGetValue(cue, out CueState state))
        {
            state = new CueState();
            _cueStates.Add(cue, state);
        }

        return state;
    }

    private void StartBgmFade(AudioSource fadeIn, float fadeInVolume, AudioSource fadeOut, float fadeTime)
    {
        if (_bgmFadeRoutine != null)
        {
            StopCoroutine(_bgmFadeRoutine);
        }

        _bgmFadeRoutine = StartCoroutine(FadeBgm(fadeIn, fadeInVolume, fadeOut, fadeTime));
    }

    // 히트 스톱(timeScale 변경) 중에도 진행되도록 unscaledDeltaTime을 쓴다.
    private IEnumerator FadeBgm(AudioSource fadeIn, float fadeInVolume, AudioSource fadeOut, float fadeTime)
    {
        float fadeInStart = fadeIn != null ? fadeIn.volume : 0f;
        float fadeOutStart = fadeOut.volume;
        float elapsed = 0f;

        while (elapsed < fadeTime)
        {
            float t = elapsed / fadeTime;
            if (fadeIn != null)
            {
                fadeIn.volume = Mathf.Lerp(fadeInStart, fadeInVolume, t);
            }

            fadeOut.volume = Mathf.Lerp(fadeOutStart, 0f, t);
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        if (fadeIn != null)
        {
            fadeIn.volume = fadeInVolume;
        }

        StopBgmSource(fadeOut);
        _bgmFadeRoutine = null;
    }

    private static void StopBgmSource(AudioSource source)
    {
        source.Stop();
        source.clip = null;
        source.volume = 0f;
    }

    // 크로스페이드가 끝나 비어 있는 소스에 뒤 곡을 앞 곡이 끝나는 DSP 시각으로 예약하고, 시작되면 그 소스를 현재 BGM으로 삼는다.
    private IEnumerator QueueBgm(AudioSource intro, double introStartTime, SoundCue cue, AudioClip clip)
    {
        while (_bgmFadeRoutine != null || intro.clip.loadState == AudioDataLoadState.Loading)
            yield return null;

        double duration = GetClipDuration(intro.clip);
        double startTime = introStartTime + duration;

        double playedByClock = AudioSettings.dspTime - introStartTime;
        double played = (double)intro.timeSamples / intro.clip.frequency;
        if (!intro.isPlaying)
            startTime = AudioSettings.dspTime;
        else if (playedByClock - played > BgmLateStartTolerance)
            startTime = AudioSettings.dspTime + duration - played;

        int queuedIndex = (_activeBgmIndex + 1) % BgmSourceCount;
        AudioSource queued = _bgmSources[queuedIndex];
        queued.clip = clip;
        queued.loop = cue.Loop;
        queued.outputAudioMixerGroup = GetGroup(SoundCategory.BGM);
        queued.volume = cue.Volume;
        queued.PlayScheduled(Math.Max(startTime, AudioSettings.dspTime));
        _queuedBgmSource = queued;

        while (AudioSettings.dspTime < startTime)
            yield return null;

        _activeBgmIndex = queuedIndex;
        _queuedBgmSource = null;
        _bgmQueueRoutine = null;
    }

    private void StopBgmQueue()
    {
        if (_bgmQueueRoutine != null)
        {
            StopCoroutine(_bgmQueueRoutine);
            _bgmQueueRoutine = null;
        }

        if (_queuedBgmSource == null)
            return;

        StopBgmSource(_queuedBgmSource);
        _queuedBgmSource = null;
    }

    private static double GetClipDuration(AudioClip clip)
    {
        return (double)clip.samples / clip.frequency;
    }

    private void ApplyVolume(string parameter, float linear01)
    {
        if (_mixer == null)
        {
            if (!_hasWarnedMissingMixer)
            {
                _hasWarnedMissingMixer = true;
                Debug.LogWarning($"{nameof(SoundManager)}: AudioMixer가 연결되지 않아 볼륨 설정을 무시합니다.", this);
            }

            return;
        }

        if (!_mixer.SetFloat(parameter, LinearToDecibel(linear01)) && _warnedParameters.Add(parameter))
        {
            Debug.LogWarning($"{nameof(SoundManager)}: AudioMixer에 Exposed Parameter '{parameter}'가 없습니다.", this);
        }
    }

    private float ReadVolume(string parameter, float fallback)
    {
        if (_mixer != null && _mixer.GetFloat(parameter, out float decibel))
            return DecibelToLinear(decibel);

        return fallback;
    }

    private static float LinearToDecibel(float linear01)
    {
        if (linear01 <= MinAudibleLinear)
            return MutedDecibel;

        return DecibelPerLog * Mathf.Log10(linear01);
    }

    private static float DecibelToLinear(float decibel)
    {
        if (decibel <= MutedDecibel)
            return 0f;

        return Mathf.Min(MaxLinearVolume, Mathf.Pow(10f, decibel / DecibelPerLog));
    }

    private static string GetVolumeParameter(SoundCategory category)
    {
        switch (category)
        {
            case SoundCategory.BGM:
                return "Vol_BGM";
            case SoundCategory.Player:
                return "Vol_Player";
            case SoundCategory.NormalMonster:
                return "Vol_NormalMonster";
            case SoundCategory.Elite:
                return "Vol_Elite";
            case SoundCategory.Boss:
                return "Vol_Boss";
            case SoundCategory.Environment:
                return "Vol_Env";
            case SoundCategory.UI:
                return "Vol_UI";
            default:
                return MasterVolumeParameter;
        }
    }

    private AudioMixerGroup GetGroup(SoundCategory category)
    {
        int index = (int)category;
        if (index < 0 || index >= _groupByCategory.Length)
            return null;

        // null이면 기본 출력으로 나간다.
        return _groupByCategory[index];
    }

    private void WarnEmptyCue(SoundCue cue)
    {
        if (cue == null)
        {
            Debug.LogWarning($"{nameof(SoundManager)}: 재생할 SoundCue가 null입니다.", this);
            return;
        }

        // 발소리처럼 자주 불리는 큐가 로그를 가득 채우지 않도록 큐마다 한 번만 남긴다.
        if (_warnedEmptyCues.Add(cue))
        {
            Debug.LogWarning($"{nameof(SoundManager)}: '{cue.name}'에 재생할 AudioClip이 없습니다.", cue);
        }
    }

    private static string GetCueName(SoundCue cue)
    {
        return cue != null ? cue.name : "null";
    }

    private void BuildGroupLookup()
    {
        _groupByCategory = new AudioMixerGroup[CategoryCount];
        if (_categoryOutputs == null)
            return;

        foreach (CategoryOutput output in _categoryOutputs)
        {
            int index = (int)output.Category;
            if (index >= 0 && index < CategoryCount)
            {
                _groupByCategory[index] = output.Group;
            }
        }
    }

    private void CreateSlots()
    {
        int poolSize = Mathf.Max(1, _poolSize);
        _slots = new Slot[poolSize];
        for (int i = 0; i < poolSize; i++)
        {
            AudioSource source = CreateChildSource($"SfxSource_{i:00}");
            _slots[i] = new Slot(source);
        }
    }

    private void CreateBgmSources()
    {
        _bgmSources = new AudioSource[BgmSourceCount];
        for (int i = 0; i < BgmSourceCount; i++)
        {
            AudioSource source = CreateChildSource($"BgmSource_{i}");
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            source.volume = 0f;
            _bgmSources[i] = source;
        }
    }

    private AudioSource CreateChildSource(string objectName)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(transform, false);

        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        return source;
    }

    // 인스펙터에서 카테고리와 Mixer 그룹을 짝지을 때 쓴다.
    [Serializable]
    private struct CategoryOutput
    {
        public SoundCategory Category;
        public AudioMixerGroup Group;
    }

    // 풀의 AudioSource 하나와 그 재생 상태.
    private sealed class Slot
    {
        public readonly AudioSource Source;
        public readonly Transform Transform;
        public SoundCue Cue;
        public Transform Follow;
        public bool IsActive;
        public bool IsFollowing;
        public float StartTime;

        // 큐가 고른 피치 (카테고리 배율을 곱하기 전). 배율이 바뀌면 이 값에 다시 곱한다.
        public float BasePitch = 1f;

        // Stop(handle, fadeTime)으로 줄이며 멈추는 중이면 true. 슬롯을 돌려받을 때 false가 된다.
        public bool IsFadingOut;
        public float FadeStartVolume;
        public float FadeDuration;
        public float FadeElapsed;

        // 기본 핸들(0)과 겹치지 않도록 1부터 시작한다.
        public int Generation = 1;

        public Slot(AudioSource source)
        {
            Source = source;
            Transform = source.transform;
        }
    }

    // 큐 하나의 동시 재생 수와 마지막 재생 시각.
    private sealed class CueState
    {
        public int ActiveCount;
        public float LastPlayTime = float.NegativeInfinity;
    }
}
