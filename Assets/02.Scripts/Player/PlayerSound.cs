using UnityEngine;
using UnityEngine.Audio;

// 플레이어 효과음. 소리 설정은 SoundCue 에셋에 두고, 일반 효과음은 SoundManager에 맡긴다.
// 한손검 스킬은 전방 베기(Slash) → 도약~내려찍기 직전(Upper) → 내려찍기(Final)를 이어 붙인다.
// 이어지는 순간 이전 소리는 작게, 다음 소리는 크게(기본 3:7) 섞었다가 다음 소리로 넘어간다.
// SoundManager는 재생 중 볼륨 조절·재생 시작 위치를 지원하지 않아, 스킬은 전용 AudioSource로 직접 블렌딩한다
public class PlayerSound : MonoBehaviour
{
    [Header("공격")]
    [Tooltip("한손검 연격 단계별 베기 소리 (0: 1타 ~ 3: 4타). 칼 궤적이 시작될 때(OnSlash) 재생한다")]
    [SerializeField] private SoundCue[] _oneHandedComboSlashCues;

    [Tooltip("한손검 강공격의 베기 소리. 칼 궤적이 시작될 때(OnSlash) 재생한다")]
    [SerializeField] private SoundCue _oneHandedChargeSlashCue;

    [Tooltip("쌍검 연격 단계별 베기 소리 (0: 1타 ~ 3: 4타). 두 칼의 베기가 한 소리에 들어 있어 단계의 첫 OnSlash에서만 재생한다")]
    [SerializeField] private SoundCue[] _dualBladeComboSlashCues;

    [Tooltip("쌍검 강공격의 베기 소리. 칼 궤적이 시작될 때(OnSlash) 재생한다")]
    [SerializeField] private SoundCue _dualBladeChargeSlashCue;

    [Header("패링·가드")]
    [SerializeField] private SoundCue _parrySuccessCue;
    [SerializeField] private SoundCue _parryGroggyCue;

    [Tooltip("가드로 막았을 때. 패링 타이밍이었지만 적이 버틴 경우(Blocked)에도 재생한다")]
    [SerializeField] private SoundCue _guardCue;

    [Tooltip("마지막 가드로 스태미나가 0이 되었을 때. 이때는 가드음 대신 이 소리와 가드 브레이크 타격음을 함께 낸다")]
    [SerializeField] private SoundCue _guardBreakCue;

    [Tooltip("가드 브레이크 때 깨지는 소리와 함께 재생하는 타격음")]
    [SerializeField] private SoundCue _guardBreakHitCue;

    [Header("이동")]
    [Tooltip("걸을 때 발이 땅에 닿으면(OnFootstep) 재생한다. 클립이 여러 개면 직전 클립을 빼고 무작위로 고른다")]
    [SerializeField] private SoundCue _walkFootstepCue;

    [Tooltip("달릴 때 발이 땅에 닿으면(OnFootstep) 재생한다")]
    [SerializeField] private SoundCue _runFootstepCue;

    [Tooltip("발소리 사이 최소 간격(초). 블렌드 트리에서 함께 섞이는 클립들의 이벤트가 겹쳐 두 번 울리는 것을 막는다")]
    [SerializeField] private float _footstepMinInterval = 0.15f;

    [Tooltip("이 비율보다 적게 섞인 클립의 발 이벤트는 무시한다. 블렌드 트리에서 살짝만 섞인 클립이 엇박자로 발소리를 내는 것을 막는다")]
    [Range(0f, 1f)]
    [SerializeField] private float _footstepMinClipWeight = 0.5f;

    [SerializeField] private SoundCue _dashCue;

    [Tooltip("대시음을 클립의 몇 초 지점부터 재생할지. 앞부분 무음을 건너뛰어 대시 순간에 바로 들리게 한다")]
    [SerializeField] private float _dashStartTime = 0.1f;

    [Header("피격·사망")]
    [Tooltip("가드하지 못하고 피해를 받았을 때의 타격음")]
    [SerializeField] private SoundCue _hitCue;

    [SerializeField] private SoundCue _deathCue;

    [Header("사망 쓰러짐 (애니메이션 이벤트)")]
    [SerializeField] private SoundCue _deathKneeImpactCue; // 무릎이 바닥에 닿는 순간
    [SerializeField] private SoundCue _deathFullImpactCue; // 몸이 바닥에 엎드려지는 순간

    [Tooltip("무릎 충돌음을 클립의 몇 초 지점부터 재생할지. 앞부분 무음을 건너뛰어 이벤트 순간에 바로 들리게 한다")]
    [SerializeField] private float _deathKneeImpactStartTime = 0.18f;

    [Tooltip("몸 충돌음을 클립의 몇 초 지점부터 재생할지. 앞부분 무음을 건너뛰어 이벤트 순간에 바로 들리게 한다")]
    [SerializeField] private float _deathFullImpactStartTime = 0.11f;

    [Header("무기 전환")]
    [Tooltip("한손검 → 쌍검 각성 때 바닥에 까는 기운 소리. 전환 시작에 재생한다")]
    [SerializeField] private SoundCue _weaponSwitchEnergyCue;

    [Tooltip("쌍검 각성 애니메이션의 칼 소리 (0: 칼자루를 잡을 때, 1·2: 칼을 하나씩 뽑을 때). OnWeaponDraw 이벤트로 재생한다")]
    [SerializeField] private SoundCue[] _weaponDrawCues;

    [Tooltip("쌍검 → 한손검 해제 애니메이션의 약한 칼 소리. OnWeaponDraw 이벤트로 재생한다")]
    [SerializeField] private SoundCue _weaponSheatheCue;

    [Header("쌍검 스킬")]
    [Tooltip("분신이 소환되는 순간 함께 겹쳐 재생하는 소리들")]
    [SerializeField] private SoundCue[] _dualSkillSummonCues;

    [Tooltip("분신 자리로 돌진하며 벨 때 (돌진 1~4번)")]
    [SerializeField] private SoundCue _dualSkillDashCue;

    [Tooltip("제자리로 돌아오는 마지막(5번째) 돌진")]
    [SerializeField] private SoundCue _dualSkillLastDashCue;

    [Tooltip("마지막 돌진과 겹쳐 재생하는 복귀 소리")]
    [SerializeField] private SoundCue _dualSkillReturnCue;

    [Tooltip("돌진을 모두 마치고 화면이 절단되는 순간(일괄 절단)")]
    [SerializeField] private SoundCue _dualSkillFinishCue;

    [Header("한손검 스킬")]
    [SerializeField] private SoundCue _skillSlashCue; // 스킬 시작: 전방 베기
    [SerializeField] private SoundCue _skillUpperCue; // 스킬 시작부터 재생해 도약 때 이어받는다: 뛰어올라 내려찍기 직전까지
    [SerializeField] private SoundCue _skillFinalCue; // 착지 순간: 내려찍기
    [SerializeField] private SoundCue _skillDownSlashCue; // 회전 베기 뒤 내려찍기 전, 아래로 베는 순간

    [Tooltip("SoundManager의 Player 그룹과 같은 Mixer 그룹. 비어 있으면 기본 출력으로 나간다")]
    [SerializeField] private AudioMixerGroup _skillOutputGroup;

    [Tooltip("Slash를 클립의 몇 초 지점부터 재생할지. 값을 올리면 소리가 그만큼 빨리 들린다")]
    [SerializeField] private float _skillSlashStartTime = 0.1f;

    [Tooltip("아래 베기를 클립의 몇 초 지점부터 재생할지. 값을 낮추면 소리가 그만큼 늦게 들린다")]
    [SerializeField] private float _skillDownSlashStartTime = 0.1f;

    [Tooltip("Upper를 클립의 몇 초 지점부터 재생할지. 정점이 내려 베기 순간에 오도록 맞춘다 (Upper 0.14, Upper2 0.37)")]
    [SerializeField] private float _skillUpperStartTime = 0.14f;

    [Tooltip("Final을 클립의 몇 초 지점부터 재생할지. 앞부분의 무음을 건너뛴다")]
    [SerializeField] private float _skillFinalStartTime = 0.27f;

    [Tooltip("이어지는 순간 이전 소리의 비율. 다음 소리는 (1 - 이 값)에서 시작한다. 0.3이면 3:7")]
    [Range(0f, 1f)]
    [SerializeField] private float _skillBlendPreviousRatio = 0.3f;

    [SerializeField] private float _skillBlendDuckTime = 0.08f; // 이전 소리를 비율까지 낮추는 시간
    [SerializeField] private float _skillBlendTime = 0.3f;      // 그 뒤 이전 소리는 0, 다음 소리는 100%가 되기까지의 시간
    [SerializeField] private float _skillStopFadeTime = 0.1f;   // 내려찍기 전에 스킬이 끊겼을 때 사라지는 시간

    private const int DualBladeSlashesPerCombo = 2; // 쌍검 연격 한 단계의 OnSlash 수 (단계 n은 slashIndex 2n, 2n+1)
    private const int SkillSlashLayer = 0;
    private const int SkillUpperLayer = 1;
    private const int SkillFinalLayer = 2;
    private const int SkillLayerCount = 3;
    private const float FullGain = 1f;
    private const float ClipEndMargin = 0.01f; // 재생 시작 위치가 클립 끝에 닿지 않게 남기는 여유
    private const float NoNextRamp = -1f;

    // 스킬 소리 한 겹: AudioSource와 볼륨 변화(큐 볼륨 × Gain). Gain은 두 단계까지 이어서 바꿀 수 있다
    private sealed class SkillLayer
    {
        public AudioSource Source;
        public float BaseVolume;
        public float Gain;
        public float RampFrom;
        public float RampTo;
        public float RampStartTime;
        public float RampDuration;
        public float NextRampTo = NoNextRamp;
        public float NextRampDuration;
    }

    private readonly SkillLayer[] _skillLayers = new SkillLayer[SkillLayerCount];
    private AudioSource _timedSource; // 재생 시작 위치를 지정해야 하는 한 번짜리 소리 (사망 쓰러짐)
    private bool _hasSkillFinalStarted;
    private float _lastFootstepTime = float.NegativeInfinity;
    private SoundHandle _weaponSwitchEnergyHandle; // 무기 전환이 초기화될 때 기운 소리를 바로 멈추기 위한 핸들

    private void Awake()
    {
        var skillAudio = new GameObject("SkillAudio");
        skillAudio.transform.SetParent(transform, false);

        for (int i = 0; i < SkillLayerCount; i++)
        {
            AudioSource source = skillAudio.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = _skillOutputGroup;
            _skillLayers[i] = new SkillLayer { Source = source };
        }

        var timedAudio = new GameObject("TimedAudio");
        timedAudio.transform.SetParent(transform, false);
        _timedSource = timedAudio.AddComponent<AudioSource>();
        _timedSource.playOnAwake = false;
        _timedSource.outputAudioMixerGroup = _skillOutputGroup;
    }

    private void OnDisable()
    {
        foreach (SkillLayer layer in _skillLayers)
        {
            if (layer != null) layer.Source.Stop();
        }

        if (_timedSource != null) _timedSource.Stop();
        _weaponSwitchEnergyHandle.Stop();
    }

    // 히트스톱 중에도 블렌딩이 멈추지 않도록 실제 시간으로 볼륨을 바꾼다
    private void Update()
    {
        float now = Time.unscaledTime;

        foreach (SkillLayer layer in _skillLayers)
        {
            if (!layer.Source.isPlaying) continue;

            bool isRampDone = UpdateRamp(layer, now);
            layer.Source.volume = layer.BaseVolume * layer.Gain;

            if (isRampDone && layer.Gain <= 0f) layer.Source.Stop();
        }
    }

    // comboIndex: 한손검 연격 OnSlash 이벤트가 넘기는 단계 번호 (0~3). 범위를 벗어나면 재생하지 않는다
    public void PlayOneHandedComboSlash(int comboIndex)
    {
        if (_oneHandedComboSlashCues == null || comboIndex < 0 || comboIndex >= _oneHandedComboSlashCues.Length) return;

        Play(_oneHandedComboSlashCues[comboIndex]);
    }

    public void PlayOneHandedChargeSlash()
    {
        Play(_oneHandedChargeSlashCue);
    }

    // slashIndex: 쌍검 연격 OnSlash 이벤트가 넘기는 번호 (0~7). 단계의 두 번째 베기와 범위를 벗어난 번호는 재생하지 않는다
    public void PlayDualBladeComboSlash(int slashIndex)
    {
        if (slashIndex % DualBladeSlashesPerCombo != 0) return;

        int comboIndex = slashIndex / DualBladeSlashesPerCombo;
        if (_dualBladeComboSlashCues == null || comboIndex < 0 || comboIndex >= _dualBladeComboSlashCues.Length) return;

        Play(_dualBladeComboSlashCues[comboIndex]);
    }

    public void PlayDualBladeChargeSlash()
    {
        Play(_dualBladeChargeSlashCue);
    }

    public void PlayDualBladeSkillSummon()
    {
        if (_dualSkillSummonCues == null) return;

        foreach (SoundCue cue in _dualSkillSummonCues)
        {
            Play(cue);
        }
    }

    public void PlayDualBladeSkillDash(bool isLastDash)
    {
        if (!isLastDash)
        {
            Play(_dualSkillDashCue);
            return;
        }

        Play(_dualSkillLastDashCue);
        Play(_dualSkillReturnCue);
    }

    public void PlayDualBladeSkillFinish()
    {
        Play(_dualSkillFinishCue);
    }

    public void PlayParry(ParryResult result)
    {
        switch (result)
        {
            case ParryResult.Groggy:
                Play(_parryGroggyCue);
                break;
            case ParryResult.Staggered:
                Play(_parrySuccessCue);
                break;
            default:
                Play(_guardCue);
                break;
        }
    }

    public void PlayGuard()
    {
        Play(_guardCue);
    }

    public void PlayGuardBreak()
    {
        Play(_guardBreakCue);
        Play(_guardBreakHitCue);
    }

    public void PlayFootstep(bool isRunning, float clipWeight)
    {
        if (clipWeight < _footstepMinClipWeight) return;
        if (Time.time - _lastFootstepTime < _footstepMinInterval) return;

        _lastFootstepTime = Time.time;
        Play(isRunning ? _runFootstepCue : _walkFootstepCue);
    }

    public void PlayDash()
    {
        PlayFromTime(_dashCue, _dashStartTime);
    }

    public void PlayHit()
    {
        Play(_hitCue);
    }

    public void PlayDeath()
    {
        Play(_deathCue);
    }

    public void PlayDeathKneeImpact()
    {
        PlayFromTime(_deathKneeImpactCue, _deathKneeImpactStartTime);
    }

    public void PlayDeathFullImpact()
    {
        PlayFromTime(_deathFullImpactCue, _deathFullImpactStartTime);
    }

    // 쌍검 각성 시작: 기운 소리를 바닥에 깐다
    public void PlayWeaponSwitchEnergy()
    {
        _weaponSwitchEnergyHandle.Stop();
        _weaponSwitchEnergyHandle = Play(_weaponSwitchEnergyCue);
    }

    public void StopWeaponSwitchSound()
    {
        _weaponSwitchEnergyHandle.Stop();
    }

    // drawIndex: OnWeaponDraw 이벤트가 넘기는 칼 소리 순서 (0~2). 범위를 벗어나면 재생하지 않는다
    public void PlayWeaponDraw(int drawIndex)
    {
        if (_weaponDrawCues == null || drawIndex < 0 || drawIndex >= _weaponDrawCues.Length) return;

        Play(_weaponDrawCues[drawIndex]);
    }

    public void PlayWeaponSheathe()
    {
        Play(_weaponSheatheCue);
    }

    // 스킬 시작: Slash를 크게, Upper를 (1 - 비율)로 함께 시작한다. Upper는 앞부분이 조용히 차오르므로 Slash를 가리지 않는다
    public void StartSkillSound()
    {
        _hasSkillFinalStarted = false;
        _skillLayers[SkillFinalLayer].Source.Stop();

        PlaySkillLayer(SkillSlashLayer, _skillSlashCue, _skillSlashStartTime, FullGain);
        PlaySkillLayer(SkillUpperLayer, _skillUpperCue, _skillUpperStartTime, FullGain - _skillBlendPreviousRatio);
    }

    // 도약: Slash → Upper로 넘긴다
    public void BlendSkillToUpper()
    {
        BlendSkillLayers(SkillSlashLayer, SkillUpperLayer);
    }

    // 아래 베기: 전방 베기 겹(이미 거의 사라짐)에서 다시 재생한다. Upper 위에 얹히고, 착지 때 Final로 넘어가며 함께 사라진다
    public void PlaySkillDownSlash()
    {
        if (_hasSkillFinalStarted) return;

        PlaySkillLayer(SkillSlashLayer, _skillDownSlashCue, _skillDownSlashStartTime, FullGain);
    }

    // 착지: Final을 무음 구간을 건너뛰어 바로 터뜨리고, Upper → Final로 넘긴다
    public void PlaySkillFinal()
    {
        if (_hasSkillFinalStarted) return;

        _hasSkillFinalStarted = true;
        PlaySkillLayer(SkillFinalLayer, _skillFinalCue, _skillFinalStartTime, FullGain - _skillBlendPreviousRatio);
        BlendSkillLayers(SkillUpperLayer, SkillFinalLayer);
        SetRamp(_skillLayers[SkillSlashLayer], 0f, _skillBlendTime, Time.unscaledTime);
    }

    // 스킬 상태 종료: 내려찍기 전에 끊겼으면 모두 짧게 사라지게 하고, 내려찍었다면 Final 꼬리를 끝까지 남긴다
    public void EndSkillSound()
    {
        if (_hasSkillFinalStarted) return;

        float now = Time.unscaledTime;
        foreach (SkillLayer layer in _skillLayers)
        {
            SetRamp(layer, 0f, _skillStopFadeTime, now);
        }
    }

    // 이전 소리는 비율까지 빠르게 낮춘 뒤 0으로, 다음 소리는 100%까지 올린다
    private void BlendSkillLayers(int previousIndex, int nextIndex)
    {
        float now = Time.unscaledTime;
        SetRamp(_skillLayers[previousIndex], _skillBlendPreviousRatio, _skillBlendDuckTime, now);
        _skillLayers[previousIndex].NextRampTo = 0f;
        _skillLayers[previousIndex].NextRampDuration = _skillBlendTime;
        SetRamp(_skillLayers[nextIndex], FullGain, _skillBlendTime, now);
    }

    private void PlaySkillLayer(int index, SoundCue cue, float startTime, float gain)
    {
        SkillLayer layer = _skillLayers[index];
        if (!PrepareSource(layer.Source, cue, startTime)) return;

        layer.BaseVolume = cue.Volume;
        layer.Gain = gain;
        SetRamp(layer, gain, 0f, Time.unscaledTime);
        layer.Source.volume = layer.BaseVolume * gain;
        layer.Source.Play();
    }

    // 큐 설정 그대로, 클립의 startTime 지점부터 한 번 재생한다
    private void PlayFromTime(SoundCue cue, float startTime)
    {
        if (!PrepareSource(_timedSource, cue, startTime)) return;

        _timedSource.volume = cue.Volume;
        _timedSource.Play();
    }

    // 큐 설정을 AudioSource에 옮기고 startTime부터 재생할 준비를 한다. 재생할 클립이 없으면 false.
    // 재생 중인 소스에 Play()를 다시 부르면 지정한 시작 위치가 무시되고 처음부터 재생되므로 먼저 멈춘다
    private static bool PrepareSource(AudioSource source, SoundCue cue, float startTime)
    {
        source.Stop();

        AudioClip clip = cue != null ? cue.PickClip() : null;
        if (clip == null) return false;

        source.clip = clip;
        source.pitch = cue.PickPitch();
        source.spatialBlend = cue.SpatialBlend;
        source.minDistance = cue.MinDistance;
        source.maxDistance = cue.MaxDistance;
        source.priority = cue.Priority;
        source.loop = false;
        source.time = Mathf.Clamp(startTime, 0f, clip.length - ClipEndMargin);
        return true;
    }

    // 지금 Gain에서 target까지 duration 동안 바꾼다. 이어지는 두 번째 단계는 지운다
    private static void SetRamp(SkillLayer layer, float target, float duration, float now)
    {
        layer.RampFrom = layer.Gain;
        layer.RampTo = target;
        layer.RampStartTime = now;
        layer.RampDuration = duration;
        layer.NextRampTo = NoNextRamp;
    }

    // Gain을 갱신하고, 첫 단계가 끝나면 두 번째 단계를 시작한다. 모든 단계가 끝났으면 true
    private static bool UpdateRamp(SkillLayer layer, float now)
    {
        float progress = layer.RampDuration > 0f ? Mathf.Clamp01((now - layer.RampStartTime) / layer.RampDuration) : 1f;
        layer.Gain = Mathf.Lerp(layer.RampFrom, layer.RampTo, progress);

        if (progress < 1f) return false;
        if (layer.NextRampTo < 0f) return true;

        float nextTarget = layer.NextRampTo;
        float nextDuration = layer.NextRampDuration;
        SetRamp(layer, nextTarget, nextDuration, now);
        return false;
    }

    // 비어 있는 큐는 조용히 건너뛴다. 플레이어를 따라다니며 재생해 돌진·회전 중에도 소리가 몸에서 난다
    private SoundHandle Play(SoundCue cue)
    {
        if (cue == null || SoundManager.Instance == null) return SoundHandle.None;

        return SoundManager.Instance.Play(cue, transform);
    }
}
