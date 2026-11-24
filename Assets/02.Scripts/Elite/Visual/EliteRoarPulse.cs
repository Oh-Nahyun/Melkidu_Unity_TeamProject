using System.Collections;
using UnityEngine;

// 격노 포효 때 머리 높이에서 포효 파동을 몇 번 내보낸다.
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
            SpawnShockwave();
            yield return wait;
        }

        _pulseRoutine = null;
    }

    private void SpawnShockwave()
    {
        float sizeScale = _rig.SizeScale;
        Vector3 focus = transform.position + Vector3.up * (_focusHeight * sizeScale);

        // 파동은 Awake 에서 지름을 정하므로 생성 뒤에 엘리트 크기 배율을 곱한다.
        EliteRoarShockwave wave = Instantiate(_shockwavePrefab, focus, Quaternion.identity);
        wave.transform.localScale *= sizeScale;
    }
}
