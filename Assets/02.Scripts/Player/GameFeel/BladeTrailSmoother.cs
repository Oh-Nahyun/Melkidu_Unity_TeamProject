using UnityEngine;

// 빠르게 휘두르는 칼끝을 따라가는 리본 트레일이 프레임 사이에서 꺾여 보이지 않게 한다.
// 프레임마다 지난 위치와 현재 위치를 곡선(Hermite)으로 이어 일정 간격마다 파티클을 직접 생성하므로,
// 파티클 시스템의 Emission(이동 거리당 생성)은 꺼 두고 이 컴포넌트가 생성을 맡는다
[RequireComponent(typeof(ParticleSystem))]
public class BladeTrailSmoother : MonoBehaviour
{
    [Tooltip("곡선을 따라 파티클을 찍는 간격(m). 작을수록 곡선이 매끄럽지만 파티클 수가 늘어난다")]
    [SerializeField] private float _pointSpacing = 0.015f;

    [Tooltip("한 프레임에 찍을 수 있는 최대 파티클 수. 순간이동처럼 크게 움직였을 때 한꺼번에 너무 많이 생성하지 않게 한다")]
    [SerializeField] private int _maxPointsPerFrame = 64;

    // 구간 끝의 접선을 이번 구간 방향보다 반 구간 앞으로 기울인다. 일정하게 도는 칼끝의 실제 접선에 가깝다
    private const float TangentLead = 0.5f;

    private ParticleSystem _particleSystem;
    private ParticleSystem.EmitParams _emitParams;
    private ParticleSystem.Particle[] _particles;
    private Vector3 _lastPosition;
    private Vector3 _lastSegment;
    private Vector3 _lastTangent;
    private bool _hasLastPosition;
    private bool _hasLastTangent;

    private void Awake()
    {
        _particleSystem = GetComponent<ParticleSystem>();
        _emitParams = new ParticleSystem.EmitParams();
        _particles = new ParticleSystem.Particle[_particleSystem.main.maxParticles];
    }

    private void OnDisable()
    {
        ResetHistory();
    }

    // 애니메이션이 뼈 위치를 갱신한 뒤의 칼끝 위치를 쓴다
    private void LateUpdate()
    {
        if (!_particleSystem.isEmitting)
        {
            ResetHistory();
            return;
        }

        Vector3 current = transform.position;

        if (!_hasLastPosition)
        {
            _particleSystem.Emit(EmitParamsAt(current), 1);
            _lastPosition = current;
            _hasLastPosition = true;
            return;
        }

        Vector3 segment = current - _lastPosition;
        if (segment.sqrMagnitude <= Mathf.Epsilon) return;

        // 시작 접선은 지난 구간이 끝날 때 쓴 접선을 그대로 이어 받아, 프레임 경계에서 방향이 꺾이지 않게 한다
        Vector3 startTangent = _hasLastTangent ? _lastTangent : segment;
        Vector3 endTangent = _hasLastTangent ? segment + (segment - _lastSegment) * TangentLead : segment;

        EmitAlongCurve(_lastPosition, startTangent, current, endTangent);

        _lastPosition = current;
        _lastSegment = segment;
        _lastTangent = endTangent;
        _hasLastTangent = true;
    }

    // 지난 위치에서 현재 위치까지 곡선을 따라 일정 간격으로 파티클을 찍는다 (지난 위치는 지난 프레임에 이미 찍었으므로 제외)
    private void EmitAlongCurve(Vector3 from, Vector3 fromTangent, Vector3 to, Vector3 toTangent)
    {
        float distance = Vector3.Distance(from, to);
        int steps = Mathf.Clamp(Mathf.CeilToInt(distance / _pointSpacing), 1, _maxPointsPerFrame);

        for (int i = 1; i <= steps; i++)
        {
            _particleSystem.Emit(EmitParamsAt(Hermite(from, fromTangent, to, toTangent, (float)i / steps)), 1);
        }

        SpreadAgesWithinFrame(steps);
    }

    // 이번 프레임에 만든 파티클은 나이가 모두 같아 리본의 연결 순서와 사라지는 시점이 뭉친다.
    // 곡선 앞쪽(지난 위치 쪽) 점일수록 프레임 안에서 먼저 지나간 것으로 보고 나이를 조금씩 더해 준다
    private void SpreadAgesWithinFrame(int emittedCount)
    {
        int count = _particleSystem.GetParticles(_particles);
        int firstNew = count - emittedCount;
        if (firstNew < 0) return;

        float frameTime = Time.deltaTime;

        for (int i = 0; i < emittedCount; i++)
        {
            float elapsedInFrame = frameTime * (1f - (float)(i + 1) / emittedCount);
            ref ParticleSystem.Particle particle = ref _particles[firstNew + i];
            particle.remainingLifetime = Mathf.Max(0f, particle.startLifetime - elapsedInFrame);
        }

        _particleSystem.SetParticles(_particles, count);
    }

    private ParticleSystem.EmitParams EmitParamsAt(Vector3 position)
    {
        _emitParams.position = position;
        return _emitParams;
    }

    private void ResetHistory()
    {
        _hasLastPosition = false;
        _hasLastTangent = false;
    }

    // 두 점과 각 점의 접선으로 정한 3차 곡선 위의 점 (t: 0이면 from, 1이면 to)
    private static Vector3 Hermite(Vector3 from, Vector3 fromTangent, Vector3 to, Vector3 toTangent, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        float fromWeight = 2f * t3 - 3f * t2 + 1f;
        float fromTangentWeight = t3 - 2f * t2 + t;
        float toWeight = -2f * t3 + 3f * t2;
        float toTangentWeight = t3 - t2;

        return fromWeight * from + fromTangentWeight * fromTangent + toWeight * to + toTangentWeight * toTangent;
    }
}
