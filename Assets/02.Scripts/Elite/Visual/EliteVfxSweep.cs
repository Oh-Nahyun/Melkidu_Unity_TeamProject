using UnityEngine;

// 효과가 켜지면 이 오브젝트를 시작점에서 끝점까지 정해진 시간 동안 옮긴다.
// 자식 파티클이 이동 거리만큼 방출(Rate over Distance)하면 지면 파열이 앞으로 달려 나가는 모습이 된다.
public class EliteVfxSweep : MonoBehaviour
{
    [Tooltip("출발 위치 (효과 루트 기준 로컬 좌표)")]
    [SerializeField] private Vector3 _from = Vector3.zero;

    [Tooltip("도착 위치 (효과 루트 기준 로컬 좌표)")]
    [SerializeField] private Vector3 _to = new Vector3(0f, 0f, 8f);

    [Tooltip("출발 전 대기 시간(초)")]
    [SerializeField, Min(0f)] private float _delay;

    [Tooltip("출발부터 도착까지 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _duration = 0.35f;

    [Tooltip("진행도 곡선 (가로 = 0~1 시간, 세로 = 0~1 거리)")]
    [SerializeField] private AnimationCurve _progress = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private float _startTime;

    private void OnEnable()
    {
        _startTime = Time.time;
        transform.localPosition = _from;
    }

    private void Update()
    {
        float t = Mathf.Clamp01((Time.time - _startTime - _delay) / _duration);
        transform.localPosition = Vector3.LerpUnclamped(_from, _to, _progress.Evaluate(t));
    }
}
