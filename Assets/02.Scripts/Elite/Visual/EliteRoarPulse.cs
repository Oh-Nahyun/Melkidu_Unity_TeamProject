using UnityEngine;

// 격노 포효 때 머리 높이에서 포효 파동을 몇 번 내보내고, 파동마다 화면 반응을 낸다.
// 표효 애니메이션 프레임에 맞춰 _startFrame ~ _endFrame 구간에 파동을 고르게 나눠 낸다.
[RequireComponent(typeof(EliteRig))]
public class EliteRoarPulse : MonoBehaviour
{
    [Tooltip("포효 파동 프리팹 (VFX_EliteRoarShockwave)")]
    [SerializeField] private EliteRoarShockwave _shockwavePrefab;

    [Tooltip("첫 파동을 내는 표효 클립 프레임. 웅크림이 끝나고 포효를 시작하는 순간")]
    [SerializeField, Min(0f)] private float _startFrame = 14f;

    [Tooltip("포효가 끝나는 표효 클립 프레임. 파동은 이 프레임 전에 모두 나간다")]
    [SerializeField, Min(0f)] private float _endFrame = 54f;

    [Tooltip("파동 횟수")]
    [SerializeField, Min(1)] private int _pulseCount = 6;

    [Tooltip("파동 중심 높이(m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다")]
    [SerializeField, Min(0f)] private float _focusHeight = 1.5f;

    [Header("화면 반응")]
    [Tooltip("첫 파동 반응: 짧은 멈춤 · 주변 어둡게 · 강한 흔들림 (FB_EliteRageRoar)")]
    [SerializeField] private FeedbackPreset _firstPulseFeedback;

    [Tooltip("이후 파동마다의 흔들림 (FB_EliteRagePulse)")]
    [SerializeField] private FeedbackPreset _pulseFeedback;

    private EliteRig _rig;
    private bool _isPlaying;
    private int _spawnedCount;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    private void OnEnable()
    {
        _rig.Died += Stop;
    }

    private void OnDisable()
    {
        _rig.Died -= Stop;
        Stop();
    }

    // 표효를 시작할 때 부른다. 실제 파동은 Tick이 표효 프레임에 맞춰 낸다.
    public void Play()
    {
        _isPlaying = _shockwavePrefab != null;
        _spawnedCount = 0;
    }

    public void Stop()
    {
        _isPlaying = false;
    }

    // clipFrame: 표효 클립의 현재 프레임
    public void Tick(float clipFrame)
    {
        if (!_isPlaying)
            return;

        while (_spawnedCount < _pulseCount && clipFrame >= GetPulseFrame(_spawnedCount))
        {
            Vector3 focus = SpawnShockwave();
            PlayFeedback(_spawnedCount == 0 ? _firstPulseFeedback : _pulseFeedback, focus);
            _spawnedCount++;
        }

        if (_spawnedCount >= _pulseCount)
        {
            _isPlaying = false;
        }
    }

    private float GetPulseFrame(int index)
    {
        float interval = Mathf.Max(0f, _endFrame - _startFrame) / _pulseCount;
        return _startFrame + interval * index;
    }

    private Vector3 SpawnShockwave()
    {
        float sizeScale = _rig.SizeScale;
        Vector3 focus = transform.position + Vector3.up * (_focusHeight * sizeScale);

        // 파동은 Awake 에서 지름을 정하므로 생성 뒤에 엘리트 크기 배율을 곱한다.
        EliteRoarShockwave wave = Instantiate(_shockwavePrefab, focus, Quaternion.identity);
        wave.transform.localScale *= sizeScale;
        return focus;
    }

    private static void PlayFeedback(FeedbackPreset preset, Vector3 position)
    {
        if (preset != null && GameFeelDirector.Instance != null)
        {
            GameFeelDirector.Instance.Play(preset, position);
        }
    }
}
