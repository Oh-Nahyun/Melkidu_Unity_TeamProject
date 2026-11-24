using System.Collections;
using UnityEngine;

// 격노 포효 때 머리 높이에서 포효 파동을 몇 번 내보내고, 파동마다 화면 반응을 낸다.
[RequireComponent(typeof(EliteRig))]
public class EliteRoarPulse : MonoBehaviour
{
    [Tooltip("포효 파동 프리팹 (VFX_EliteRoarShockwave)")]
    [SerializeField] private EliteRoarShockwave _shockwavePrefab;

    [Tooltip("포효 시작 뒤 첫 파동까지 기다리는 시간(초). 입을 벌리는 순간에 맞춘다")]
    [SerializeField, Min(0f)] private float _startDelay = 0f;

    [Tooltip("파동 횟수")]
    [SerializeField, Min(1)] private int _pulseCount = 3;

    [Tooltip("파동 사이 간격(초)")]
    [SerializeField, Min(0f)] private float _pulseInterval = 0.35f;

    [Tooltip("파동 중심 높이(m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다")]
    [SerializeField, Min(0f)] private float _focusHeight = 1.5f;

    [Header("화면 반응")]
    [Tooltip("첫 파동 반응: 짧은 멈춤 · 주변 어둡게 · 강한 흔들림 (FB_EliteRageRoar)")]
    [SerializeField] private FeedbackPreset _firstPulseFeedback;

    [Tooltip("이후 파동마다의 흔들림 (FB_EliteRagePulse)")]
    [SerializeField] private FeedbackPreset _pulseFeedback;

    private EliteRig _rig;
    private Coroutine _pulseRoutine;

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

    public void Play()
    {
        if (_shockwavePrefab == null)
            return;

        Stop();
        _pulseRoutine = StartCoroutine(PulseRoutine());
    }

    public void Stop()
    {
        if (_pulseRoutine == null)
            return;

        StopCoroutine(_pulseRoutine);
        _pulseRoutine = null;
    }

    private IEnumerator PulseRoutine()
    {
        if (_startDelay > 0f)
        {
            yield return new WaitForSeconds(_startDelay);
        }

        var wait = new WaitForSeconds(_pulseInterval);
        for (int i = 0; i < _pulseCount; i++)
        {
            Vector3 focus = SpawnShockwave();
            PlayFeedback(i == 0 ? _firstPulseFeedback : _pulseFeedback, focus);
            yield return wait;
        }

        _pulseRoutine = null;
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
