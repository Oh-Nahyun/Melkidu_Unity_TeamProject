using UnityEngine;

// SoundTest 씬 전용. 캡슐을 리스너(카메라) 주위로 원을 그리며 걷게 하고, 일정 간격으로 발소리를 낸다.
// 실제 몬스터에서 애니메이션 이벤트가 SoundEmitter.PlaySound를 부르는 부분을 타이머로 대신한다.
[RequireComponent(typeof(SoundEmitter))]
public class FootstepTestWalker : MonoBehaviour
{
    private const float FullCircleDegrees = 360f;

    [Tooltip("이 위치를 중심으로 원을 그리며 걷는다. AudioListener가 있는 카메라를 넣는다")]
    [SerializeField]
    private Transform _center;

    [Tooltip("중심에서 떨어진 거리(m)")]
    [SerializeField]
    private float _radius = 3f;

    [Tooltip("한 바퀴 도는 데 걸리는 시간(초)")]
    [SerializeField]
    private float _lapDuration = 8f;

    [Tooltip("발소리 간격(초)")]
    [SerializeField]
    private float _stepInterval = 0.45f;

    [Tooltip("SoundEmitter의 Cues 배열에서 발소리 큐의 인덱스")]
    [SerializeField]
    private int _footstepCueIndex;

    private SoundEmitter _emitter;
    private float _angle;
    private float _nextStepTime;

    private void Awake()
    {
        _emitter = GetComponent<SoundEmitter>();
    }

    private void Update()
    {
        Walk();

        if (Time.time < _nextStepTime)
            return;

        _nextStepTime = Time.time + _stepInterval;
        _emitter.PlaySound(_footstepCueIndex);
    }

    // 중심 주위를 일정 속도로 돈다. 높이는 그대로 둔다.
    private void Walk()
    {
        if (_center == null || _lapDuration <= 0f)
            return;

        _angle = (_angle + FullCircleDegrees / _lapDuration * Time.deltaTime) % FullCircleDegrees;
        Vector3 offset = Quaternion.Euler(0f, _angle, 0f) * Vector3.forward * _radius;
        Vector3 center = _center.position;
        transform.position = new Vector3(center.x + offset.x, transform.position.y, center.z + offset.z);
    }
}
