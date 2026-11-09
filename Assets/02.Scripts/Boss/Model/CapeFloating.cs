using UnityEngine;

// 정지 상태에서 천 조각이 중력을 일부 거스르며 공중을 천천히 유영하게 한다.
// Cloth 정점을 직접 움직이지 않고 각 Cloth의 externalAcceleration만 바꾸므로, 고정점·충돌·이동 관성은 Cloth가 그대로 처리한다.
// 캐릭터나 상체·손이 빠르게 움직이면 부유 힘을 줄여 기존 물리 반응이 우선하게 한다.
public class CapeFloating : MonoBehaviour
{
    // 부유 효과를 줄 Cloth. 메인 망토는 넣지 않는다.
    [SerializeField] private Cloth[] _cloths;

    // 움직임 감지용 본(상체·손 등). 루트 기준 속도가 빠르면 공격 중으로 보고 부유를 줄인다.
    [SerializeField] private Transform[] _motionProbes;

    [Header("부유")]
    // 위쪽으로 받는 가속도 (m/s²). 중력 9.81보다 조금 작아야 천천히 가라앉으며 떠 있는 느낌이 난다.
    [SerializeField] private float _lift = 7.5f;

    // 위아래로 오르내리는 가속도 폭 (m/s²)
    [SerializeField] private float _bobStrength = 4f;

    // 좌우·앞뒤로 흔들리는 가속도 폭 (m/s²)
    [SerializeField] private float _swayStrength = 2.5f;

    // 기본 흔들림 속도 (초당 노이즈 진행량). 낮을수록 느리다.
    [SerializeField] private float _speed = 0.25f;

    // 고주파 노이즈 섞는 비율 (0이면 큰 흐름만). 단조로운 반복을 깨는 용도.
    [SerializeField, Range(0f, 1f)] private float _detail = 0.35f;

    [Header("상태 전환")]
    // 이 속도(m/s) 이하면 완전히 정지 상태로 본다
    [SerializeField] private float _idleSpeed = 0.4f;

    // 이 속도(m/s) 이상이면 부유를 끄고 기존 물리만 쓴다
    [SerializeField] private float _activeSpeed = 1.5f;

    // 이 회전 속도(deg/s) 이상이면 부유를 끈다
    [SerializeField] private float _activeTurnSpeed = 180f;

    // 감지 본(상체·손)의 루트 기준 속도(m/s)가 이 값 이하면 정지로 본다.
    // Idle 클립도 손을 1~3m/s로 움직이므로 루트 이동 기준보다 높게 잡는다.
    [SerializeField] private float _probeIdleSpeed = 2f;

    // 감지 본 속도(m/s)가 이 값 이상이면 공격 등으로 보고 부유를 끈다 (공격 클립 중앙값 약 3.3~3.7m/s)
    [SerializeField] private float _probeActiveSpeed = 4f;

    // 움직이기 시작할 때 부유가 빠지는 시간 (초). 짧을수록 돌진·공격 반응이 빠르다.
    [SerializeField] private float _fadeOutTime = 0.15f;

    // 다시 멈췄을 때 부유로 돌아오는 시간 (초)
    [SerializeField] private float _fadeInTime = 1.2f;

    // 노이즈 위상을 천 조각마다 떨어뜨리는 간격
    private const float SeedSpacing = 37.3f;

    // 축별 노이즈가 서로 겹치지 않게 하는 오프셋
    private const float AxisOffsetX = 11.7f;
    private const float AxisOffsetZ = 23.9f;

    // 고주파 노이즈의 주파수 배율 (정수 배가 아니어야 주기가 드러나지 않는다)
    private const float DetailFrequency = 2.37f;

    // 천 조각마다 흔들림 속도를 조금씩 다르게 하는 범위 (±)
    private const float SpeedVariation = 0.25f;

    private Vector3[] _baseAccelerations;
    private float[] _speedScales;
    private Vector3[] _lastProbeOffsets;
    private Vector3 _lastPosition;
    private float _lastYaw;
    private float _weight;
    private float _weightVelocity;

    private void OnEnable()
    {
        if (!HasAllReferences())
        {
            Debug.LogError($"[CapeFloating] {name}: Cloth 또는 감지 본 참조가 비어 있어 비활성화한다", this);
            enabled = false;
            return;
        }

        _baseAccelerations = new Vector3[_cloths.Length];
        _speedScales = new float[_cloths.Length];
        for (int i = 0; i < _cloths.Length; i++)
        {
            _baseAccelerations[i] = _cloths[i].externalAcceleration;
            _speedScales[i] = 1f + Mathf.Lerp(-SpeedVariation, SpeedVariation, Mathf.PerlinNoise(i * SeedSpacing, 0f));
        }

        _lastProbeOffsets = new Vector3[_motionProbes.Length];
        SampleMotion(out _, out _, out _);
        _weight = 0f;
        _weightVelocity = 0f;
    }

    private void OnDisable()
    {
        if (_baseAccelerations == null)
            return;

        for (int i = 0; i < _cloths.Length; i++)
        {
            if (_cloths[i] != null)
                _cloths[i].externalAcceleration = _baseAccelerations[i];
        }
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

        UpdateWeight(deltaTime);

        float time = Time.time * _speed;
        for (int i = 0; i < _cloths.Length; i++)
        {
            Vector3 floating = FloatingAcceleration(time * _speedScales[i], i * SeedSpacing);
            _cloths[i].externalAcceleration = Vector3.Lerp(_baseAccelerations[i], floating, _weight);
        }
    }

    private bool HasAllReferences()
    {
        if (_cloths == null || _motionProbes == null)
            return false;

        foreach (Cloth cloth in _cloths)
        {
            if (cloth == null)
                return false;
        }

        foreach (Transform probe in _motionProbes)
        {
            if (probe == null)
                return false;
        }

        return true;
    }

    // 정지 정도(0~1)를 갱신한다. 움직임이 생기면 빠르게, 멈추면 천천히 바꿔 전환이 튀지 않게 한다.
    private void UpdateWeight(float deltaTime)
    {
        SampleMotion(out float moveDistance, out float probeDistance, out float turnAngle);
        float moveActivity = Mathf.InverseLerp(_idleSpeed, _activeSpeed, moveDistance / deltaTime);
        float probeActivity = Mathf.InverseLerp(_probeIdleSpeed, _probeActiveSpeed, probeDistance / deltaTime);

        float target = 1f - Mathf.Max(moveActivity, probeActivity);
        if (turnAngle / deltaTime >= _activeTurnSpeed)
            target = 0f;

        float smoothTime = target < _weight ? _fadeOutTime : _fadeInTime;
        _weight = Mathf.Clamp01(Mathf.SmoothDamp(_weight, target, ref _weightVelocity, smoothTime, Mathf.Infinity, deltaTime));
    }

    // 지난 프레임 이후 루트 이동량·회전량과, 감지 본 중 루트 기준으로 가장 많이 움직인 거리를 구한다.
    private void SampleMotion(out float moveDistance, out float probeDistance, out float turnAngle)
    {
        Vector3 position = transform.position;
        float yaw = transform.eulerAngles.y;

        moveDistance = Vector3.Distance(position, _lastPosition);
        turnAngle = Mathf.Abs(Mathf.DeltaAngle(_lastYaw, yaw));
        probeDistance = 0f;

        for (int i = 0; i < _motionProbes.Length; i++)
        {
            Vector3 offset = transform.InverseTransformPoint(_motionProbes[i].position);
            probeDistance = Mathf.Max(probeDistance, Vector3.Distance(offset, _lastProbeOffsets[i]));
            _lastProbeOffsets[i] = offset;
        }

        _lastPosition = position;
        _lastYaw = yaw;
    }

    // 캐릭터 기준 위쪽 부유 + 위아래 오르내림 + 좌우·앞뒤 흔들림을 월드 가속도로 만든다.
    private Vector3 FloatingAcceleration(float time, float seed)
    {
        float bob = Noise(time, seed);
        float swayX = Noise(time, seed + AxisOffsetX);
        float swayZ = Noise(time, seed + AxisOffsetZ);

        var local = new Vector3(swayX * _swayStrength, _lift + bob * _bobStrength, swayZ * _swayStrength);
        return transform.TransformDirection(local);
    }

    // -1~1 범위의 부드러운 노이즈. 큰 흐름에 고주파를 약하게 섞어 단순한 사인 반복처럼 보이지 않게 한다.
    private float Noise(float time, float seed)
    {
        float coarse = Mathf.PerlinNoise(time, seed) * 2f - 1f;
        float fine = Mathf.PerlinNoise(time * DetailFrequency, seed + DetailFrequency) * 2f - 1f;
        return (coarse + fine * _detail) / (1f + _detail);
    }
}
