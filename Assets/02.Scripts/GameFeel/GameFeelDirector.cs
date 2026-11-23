using UnityEngine;

// 반응(FeedbackPreset)을 실제로 내보내는 곳. 화면 단위 연출(멈춤 · 주변 어둡게 · 화면 붉게 · 카메라 흔들림)은 모두 여기를 거친다.
// 「게임 필 · 사운드 세부 기획서」 1장 원칙:
// - 한 순간에 주인공은 하나: 우선순위가 더 높은 반응이 진행 중이면, 낮은 반응의 화면 단위 연출은 건너뛰고 이펙트·소리만 낸다
// - 멈춤은 화면 전체를 멈춘다 (GameTimeController)
// 언제 어떤 반응을 낼지는 GameFeelBinder가 정한다. 플레이어·적 코드는 이 스크립트를 몰라도 된다.
public class GameFeelDirector : MonoBehaviour
{
    [SerializeField] private GameTimeController _timeController;

    [Tooltip("주변 어둡게 (가운데가 비고 가장자리가 검은 그림)")]
    [SerializeField] private ScreenOverlay _dimOverlay;

    [Tooltip("화면 붉게 (붉은 공격 피격)")]
    [SerializeField] private ScreenOverlay _redOverlay;

    // 지금 지키고 있는 우선순위와 그 끝 시각 (실제 시간)
    private int _activePriority = int.MinValue;
    private float _priorityUntil;

    public static GameFeelDirector Instance { get; private set; }

    // Domain Reload를 꺼도 이전 플레이의 인스턴스 참조가 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (_timeController == null)
            _timeController = GetComponent<GameTimeController>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // position: 반응이 일어난 월드 위치 (이펙트·소리·흔들림 기준)
    // 반환: 화면 단위 연출까지 냈으면 true, 더 높은 반응에 밀려 이펙트·소리만 냈으면 false
    public bool Play(FeedbackPreset preset, Vector3 position)
    {
        if (preset == null)
            return false;

        PlayEffect(preset, position);
        PlaySound(preset, position);

        if (!preset.HasScreenLevelEffect)
            return true;

        if (IsBlockedBy(preset.Priority))
            return false;

        HoldPriority(preset);
        PlayTime(preset);
        PlayScreen(preset);
        PlayCameraShake(preset, position);
        return true;
    }

    // 사망·씬 전환처럼 연출을 모두 끊어야 할 때
    public void StopAll()
    {
        _activePriority = int.MinValue;
        _priorityUntil = 0f;

        if (_timeController != null)
            _timeController.ClearAll();

        if (_dimOverlay != null)
            _dimOverlay.Stop();

        if (_redOverlay != null)
            _redOverlay.Stop();
    }

    private bool IsBlockedBy(int priority)
    {
        bool isHolding = Time.unscaledTime < _priorityUntil;
        return isHolding && priority < _activePriority;
    }

    private void HoldPriority(FeedbackPreset preset)
    {
        if (preset.HoldPriorityDuration <= 0f)
            return;

        float until = Time.unscaledTime + preset.HoldPriorityDuration;
        bool isHolding = Time.unscaledTime < _priorityUntil;

        // 같은 우선순위가 이어지면 더 늦게 끝나는 쪽으로 늘린다. 더 낮은 반응은 IsBlockedBy에서 이미 걸러졌다
        if (isHolding && preset.Priority == _activePriority)
        {
            _priorityUntil = Mathf.Max(_priorityUntil, until);
            return;
        }

        _activePriority = preset.Priority;
        _priorityUntil = until;
    }

    private void PlayTime(FeedbackPreset preset)
    {
        if (_timeController == null)
            return;

        bool hasSlow = preset.SlowScale < 1f && preset.SlowDuration > 0f;

        if (preset.FreezeDuration > 0f)
            _timeController.Freeze(preset.FreezeDuration);

        if (hasSlow)
            _timeController.SlowMotion(preset.SlowScale, preset.SlowDuration);

        // 카메라 회전은 멈춤 · 느린 연출 중 더 긴 쪽 동안 늦춘다
        float lookDuration = Mathf.Max(preset.FreezeDuration, hasSlow ? preset.SlowDuration : 0f);
        if (preset.CameraLookScale < 1f && lookDuration > 0f)
            _timeController.SlowCameraLook(preset.CameraLookScale, lookDuration);
    }

    private void PlayScreen(FeedbackPreset preset)
    {
        ScreenOverlay overlay = GetOverlay(preset.ScreenEffectType);
        if (overlay == null)
            return;

        overlay.Play(preset.ScreenStrength, preset.ScreenFadeIn, preset.ScreenHold, preset.ScreenFadeOut);
    }

    private ScreenOverlay GetOverlay(FeedbackPreset.ScreenEffect effect)
    {
        switch (effect)
        {
            case FeedbackPreset.ScreenEffect.Dim:
                return _dimOverlay;
            case FeedbackPreset.ScreenEffect.RedFlash:
                return _redOverlay;
            default:
                return null;
        }
    }

    // 흔들림이 보이려면 플레이어 카메라에 CinemachineImpulseListener가 있어야 한다 (CameraShakePreset 참고)
    private static void PlayCameraShake(FeedbackPreset preset, Vector3 position)
    {
        if (preset.CameraShake != null)
            preset.CameraShake.Play(position, preset.CameraShakeStrength);
    }

    private static void PlayEffect(FeedbackPreset preset, Vector3 position)
    {
        if (preset.EffectPrefab == null)
            return;

        GameObject effect = Instantiate(preset.EffectPrefab, position, Quaternion.identity);
        Destroy(effect, preset.EffectLifetime);
    }

    private static void PlaySound(FeedbackPreset preset, Vector3 position)
    {
        if (preset.Sound == null || SoundManager.Instance == null)
            return;

        SoundManager.Instance.Play(preset.Sound, position);
    }
}
