using System;
using System.Collections;
using UnityEngine;

// 패링 누적 → 그로기 → 저항 시간을 관리하는 공통 컴포넌트.
// 잡몹 threshold 1, 엘리트 3, 보스 5(+저항 시간)처럼 인스펙터 값만 바꿔 쓴다.
// 수치는 기획 확정 전 예시 값이다.
public class ParryStack : MonoBehaviour
{
    [SerializeField] private int _threshold = 3;
    [SerializeField] private float _groggyDuration = 3f;
    [SerializeField] private float _resistDuration = 0f;

    private int _current;
    private float _groggyUntil;
    private float _resistUntil;
    private Coroutine _groggyRoutine;

    public int Current => _current;
    public int Threshold => _threshold;

    // 그로기 지속 시간(초). 그로기 연출 길이를 맞출 때 읽는다.
    public float GroggyDuration => _groggyDuration;
    public bool IsGroggy => Time.time < _groggyUntil;
    public bool IsResisting => !IsGroggy && Time.time < _resistUntil;

    // 누적 변경 (current, threshold). HUD에서 구독한다.
    public event Action<int, int> StackChanged;

    // 그로기 진입(true) / 해제(false).
    public event Action<bool> GroggyChanged;

    // 그로기 지속 시간(초)을 바꾼다. 기획 수치를 다른 데이터에서 읽는 적(잡몹은 NormalMonsterStat)이 Awake에서 호출한다.
    // 이미 진행 중인 그로기의 남은 시간은 바꾸지 않는다.
    public void SetGroggyDuration(float duration)
    {
        _groggyDuration = Mathf.Max(0f, duration);
    }

    public ParryResult Add()
    {
        if (IsGroggy || IsResisting)
            return ParryResult.Blocked;

        _current++;
        StackChanged?.Invoke(_current, _threshold);

        if (_current < _threshold)
            return ParryResult.Staggered;

        StartGroggy();
        return ParryResult.Groggy;
    }

    // 페이즈 전환 등에서 누적과 그로기를 초기화한다.
    public void ResetStack()
    {
        if (_groggyRoutine != null)
        {
            StopCoroutine(_groggyRoutine);
            _groggyRoutine = null;
            GroggyChanged?.Invoke(false);
        }

        _current = 0;
        _groggyUntil = 0f;
        _resistUntil = 0f;
        StackChanged?.Invoke(_current, _threshold);
    }

    private void StartGroggy()
    {
        _current = 0;
        _groggyUntil = Time.time + _groggyDuration;
        _resistUntil = _groggyUntil + _resistDuration;
        StackChanged?.Invoke(_current, _threshold);
        GroggyChanged?.Invoke(true);

        if (_groggyRoutine != null)
            StopCoroutine(_groggyRoutine);

        _groggyRoutine = StartCoroutine(EndGroggyAfter(_groggyDuration));
    }

    private IEnumerator EndGroggyAfter(float duration)
    {
        yield return new WaitForSeconds(duration);
        _groggyRoutine = null;
        GroggyChanged?.Invoke(false);
    }

    private void OnDisable()
    {
        if (_groggyRoutine == null)
            return;

        StopCoroutine(_groggyRoutine);
        _groggyRoutine = null;
        _groggyUntil = 0f;
        GroggyChanged?.Invoke(false);
    }
}
