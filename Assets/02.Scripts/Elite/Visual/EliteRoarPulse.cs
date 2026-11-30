using UnityEngine;

// 격노 포효 때 머리 높이에서 포효 파동을 몇 번 내보내고, 파동마다 화면 반응을 낸다.
// 표효 애니메이션 프레임에 맞춰 _startFrame ~ _endFrame 구간에 파동을 고르게 나눠 낸다.
// 표효를 시작하면 붉은 기운이 소용돌이치며 모이고(응축), 첫 파동이 터지는 순간 모이기를 멈춘다.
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

    [Header("응축")]
    [Tooltip("표효 시작부터 첫 파동까지 발밑으로 모이는 붉은 기운 (VFX_EliteRageGather). 비우면 없다")]
    [SerializeField] private ParticleSystem _gatherPrefab;

    [Tooltip("응축 효과 크기 배율. 플레이어 크기로 만든 효과라 엘리트 덩치에 맞춰 키운다. 엘리트 크기 배율이 함께 곱해진다")]
    [SerializeField, Min(0.01f)] private float _gatherScale = 1.5f;

    [Header("화면 반응")]
    [Tooltip("첫 파동 반응: 짧은 멈춤 · 주변 어둡게 · 강한 흔들림 (FB_EliteRageRoar)")]
    [SerializeField] private FeedbackPreset _firstPulseFeedback;

    [Tooltip("이후 파동마다의 흔들림 (FB_EliteRagePulse)")]
    [SerializeField] private FeedbackPreset _pulseFeedback;

    private EliteRig _rig;
    private bool _isPlaying;
    private int _spawnedCount;
    private ParticleSystem _gather;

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
        StartGather();
    }

    public void Stop()
    {
        _isPlaying = false;
        ReleaseGather();
    }

    // clipFrame: 표효 클립의 현재 프레임
    public void Tick(float clipFrame)
    {
        if (!_isPlaying)
            return;

        while (_spawnedCount < _pulseCount && clipFrame >= GetPulseFrame(_spawnedCount))
        {
            if (_spawnedCount == 0)
            {
                ReleaseGather();
            }

            Vector3 focus = SpawnShockwave();
            PlayFeedback(_spawnedCount == 0 ? _firstPulseFeedback : _pulseFeedback, focus);
            _spawnedCount++;
        }

        if (_spawnedCount >= _pulseCount)
        {
            _isPlaying = false;
        }
    }

    // 엘리트 자식으로 두지 않는다(피격 번쩍임·사망 디졸브가 자식 렌더러를 모아 바꾸므로). 표효 중에는 엘리트가 제자리에 있다.
    private void StartGather()
    {
        ReleaseGather();
        if (_gatherPrefab == null)
            return;

        _gather = Instantiate(_gatherPrefab, transform.position, Quaternion.identity);
        _gather.transform.localScale = Vector3.one * (_gatherScale * _rig.SizeScale);
        ApplyGatherTheme(_gather);
        _gather.Play(true);
    }

    // 응축 머티리얼은 주황·빨강 기본색이라 테마 색조로 옮긴다. 시작 색은 이미 녹색이라 건드리지 않는다.
    private static void ApplyGatherTheme(ParticleSystem gather)
    {
        foreach (ParticleSystem particle in gather.GetComponentsInChildren<ParticleSystem>(true))
        {
            EliteTheme.TintParticle(particle, true, false);
        }
    }

    // 모이기를 멈추고 남은 파티클이 다 사라지면 지운다.
    private void ReleaseGather()
    {
        if (_gather == null)
            return;

        _gather.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(_gather.gameObject, GetMaxLifetime(_gather));
        _gather = null;
    }

    private static float GetMaxLifetime(ParticleSystem root)
    {
        float max = 0f;
        foreach (ParticleSystem particle in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            max = Mathf.Max(max, particle.main.startLifetime.constantMax);
        }

        return max;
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
        wave.ApplyTheme();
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
