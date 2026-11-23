using System;
using UnityEngine;
using Random = UnityEngine.Random;

// 보스가 걷거나 달릴 때 발이 땅에 닿는 순간 발 뒤쪽으로 흙먼지를 일으키고, 걸음을 Stepped 로 알린다 (발소리 등).
// 보스 루트(Animator 가 있는 오브젝트)에 붙인다. 발 뼈는 휴머노이드 아바타에서 찾는다.
// 내딛던 발이 땅 높이에서 멈추는 순간을 한 걸음으로 보고, 보스가 움직이는 중일 때만 먼지를 낸다.
// 애니메이션에 따라 발이 바닥보다 조금 낮게 내려가거나 딛은 발이 미끄러지기도 해서,
// 높이 대신 몸 이동 속도에 대한 발 속도의 배율로 걸음을 센다 (내딛는 발은 몸의 약 2배, 딛은 발은 1배 미만).
[RequireComponent(typeof(Animator))]
public class BossFootDust : MonoBehaviour
{
    [Header("흙먼지 파티클 (World 시뮬레이션, 방출 0). 비워두면 먼지를 내지 않는다")]
    [SerializeField] private ParticleSystem _dustPrefab;

    [Header("먼지를 내는 최소 이동 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _minMoveSpeed = 0.6f;

    [Header("발을 내딛는 중이라고 보는 발 속도 (몸 이동 속도의 배율). 이 배율을 넘었다가 내려와야 한 걸음으로 센다")]
    [SerializeField, Min(0f)] private float _swingSpeedRatio = 1.5f;

    [Header("발이 땅을 딛었다고 보는 발 속도 (몸 이동 속도의 배율)")]
    [SerializeField, Min(0f)] private float _plantSpeedRatio = 1f;

    [Header("먼지를 내는 발의 최대 높이 (보스 발밑 기준, m). 공중에서 멈춘 발은 무시한다")]
    [SerializeField, Min(0f)] private float _maxPlantHeight = 0.25f;

    [Header("한 걸음에 내는 먼지 수 (걷기 속도일 때, 달리면 속도에 비례해 늘어난다)")]
    [SerializeField, Min(0)] private int _dustPerStep = 6;

    [Header("이 속도에서 먼지 수가 2배가 된다 (m/s)")]
    [SerializeField, Min(0.1f)] private float _doubleDustSpeed = 6f;

    [Header("먼지가 발 뒤로 퍼지는 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _backwardSpeed = 1.2f;

    [Header("먼지가 위로 솟는 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _upwardSpeed = 0.5f;

    [Header("먼지 속도에 더하는 무작위 퍼짐 (m/s)")]
    [SerializeField, Min(0f)] private float _spread = 0.5f;

    [Header("발 뒤쪽으로 띄우는 거리 (m)")]
    [SerializeField, Min(0f)] private float _behindOffset = 0.12f;

    [Header("땅에 있다고 보는 보스 발밑과 바닥 사이의 최대 거리 (m). 점프 중에는 먼지를 내지 않는다")]
    [SerializeField, Min(0f)] private float _maxGroundGap = 0.15f;

    [Header("공중으로 보는 보스의 위아래 이동 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _airborneVerticalSpeed = 0.8f;

    /// <summary>
    /// 바닥 확인 레이 대상 레이어. 테스트 씬 바닥처럼 Default 레이어인 바닥도 포함한다
    /// </summary>
    private static readonly int GroundLayerMask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;

    /// <summary>
    /// 바닥 확인 레이를 쏘기 시작하는 보스 발밑 위 높이 (m)
    /// </summary>
    private const float GroundCheckStartHeight = 0.3f;

    /// <summary>
    /// 발이 땅에 닿은 순간 발 위치를 알린다 (먼지 프리팹이 비어 있어도 알린다)
    /// </summary>
    public event Action<Vector3> Stepped;

    private Animator _animator;
    private Transform _leftFoot;
    private Transform _rightFoot;
    private ParticleSystem _dust;

    // 보스 이동 속도를 재기 위한 직전 위치
    private Vector3 _previousPosition;
    private bool _hasPreviousPosition;

    // 발마다 직전 위치와, 내딛는 중이라 다음에 멈추면 한 걸음으로 셀지
    private Vector3 _previousLeftFoot;
    private Vector3 _previousRightFoot;
    private bool _isLeftSwinging;
    private bool _isRightSwinging;

    private void Awake()
    {
        _animator = GetComponent<Animator>();

        if (_animator.isHuman)
        {
            _leftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            _rightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
        }

        if (_dustPrefab != null)
            _dust = Instantiate(_dustPrefab);
    }

    private void OnDestroy()
    {
        if (_dust != null)
            Destroy(_dust.gameObject);
    }

    private void OnEnable()
    {
        _hasPreviousPosition = false;
    }

    // 애니메이션이 뼈를 움직인 뒤의 발 위치를 쓴다
    private void LateUpdate()
    {
        if (_leftFoot == null || _rightFoot == null) return;
        if (_dust == null && Stepped == null) return;

        bool hadPrevious = _hasPreviousPosition;
        Vector3 velocity = GetVelocity();
        bool isAirborne = Mathf.Abs(velocity.y) > _airborneVerticalSpeed || !IsNearGround();
        velocity.y = 0f;
        bool isMoving = !isAirborne && velocity.magnitude >= _minMoveSpeed;

        if (hadPrevious && Time.deltaTime > 0f)
        {
            CheckStep(_leftFoot, _previousLeftFoot, ref _isLeftSwinging, isMoving, velocity);
            CheckStep(_rightFoot, _previousRightFoot, ref _isRightSwinging, isMoving, velocity);
        }

        _previousLeftFoot = _leftFoot.position;
        _previousRightFoot = _rightFoot.position;
    }

    // 점프·공중 공격처럼 보스 발밑이 바닥에서 떨어져 있으면 땅이 아니다
    private bool IsNearGround()
    {
        Vector3 origin = transform.position + Vector3.up * GroundCheckStartHeight;
        float distance = GroundCheckStartHeight + _maxGroundGap;

        return Physics.Raycast(origin, Vector3.down, distance, GroundLayerMask, QueryTriggerInteraction.Ignore);
    }

    private Vector3 GetVelocity()
    {
        Vector3 position = transform.position;
        Vector3 velocity = Vector3.zero;
        float deltaTime = Time.deltaTime;

        if (_hasPreviousPosition && deltaTime > 0f)
        {
            velocity = (position - _previousPosition) / deltaTime;
        }

        _previousPosition = position;
        _hasPreviousPosition = true;

        return velocity;
    }

    private void CheckStep(Transform foot, Vector3 previousFootPosition, ref bool isSwinging, bool isMoving,
        Vector3 velocity)
    {
        if (!isMoving)
        {
            isSwinging = false;
            return;
        }

        float footSpeed = Vector3.Distance(foot.position, previousFootPosition) / Time.deltaTime;
        float speedRatio = footSpeed / velocity.magnitude;

        if (speedRatio > _swingSpeedRatio)
        {
            isSwinging = true;
            return;
        }

        if (!isSwinging || speedRatio > _plantSpeedRatio) return;

        isSwinging = false;

        float height = foot.position.y - transform.position.y;

        if (height > _maxPlantHeight) return;

        Stepped?.Invoke(foot.position);
        EmitDust(foot.position, velocity);
    }

    // 이동 반대 방향(발 뒤쪽)으로 낮게 퍼지는 흙먼지를 낸다
    private void EmitDust(Vector3 footPosition, Vector3 velocity)
    {
        if (_dust == null) return;

        float speed = velocity.magnitude;
        Vector3 backward = -velocity / speed;
        int count = Mathf.RoundToInt(_dustPerStep * (1f + speed / _doubleDustSpeed));

        Vector3 position = footPosition + backward * _behindOffset;
        position.y = transform.position.y;

        for (int i = 0; i < count; i++)
        {
            var emitParams = new ParticleSystem.EmitParams
            {
                position = position + Random.insideUnitSphere * _spread * _behindOffset,
                velocity = backward * _backwardSpeed + Vector3.up * _upwardSpeed + Random.insideUnitSphere * _spread,
                applyShapeToPosition = false
            };

            _dust.Emit(emitParams, 1);
        }
    }
}
