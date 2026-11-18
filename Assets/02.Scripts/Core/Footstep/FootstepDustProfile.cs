using UnityEngine;

// 발 먼지 한 종류의 설정 (어떤 먼지를, 얼마나, 어떻게 퍼뜨릴지와 걸음 판정 기준). FootstepDust 컴포넌트가 고른다.
// 거리·속도·크기 값은 캐릭터 크기 1 기준이며, FootstepDust 가 캐릭터 스케일을 곱한다.
// 에셋은 11.ScriptableObjects/Footstep 폴더에 둔다.
[CreateAssetMenu(fileName = "FDP_FootstepDust", menuName = "Scriptable Objects/FootstepDustProfile")]
public class FootstepDustProfile : ScriptableObject
{
    // 먼지
    [Tooltip("먼지 파티클 프리팹 (VFX_FootstepDust). 월드 공간 시뮬레이션, 방출 0 으로 Emit 으로만 쓰는 설정이어야 한다. 같은 프로필을 쓰는 캐릭터는 이 파티클 하나를 함께 쓴다.")]
    [SerializeField] private ParticleSystem _dustPrefab;

    [Tooltip("한 걸음에 내는 먼지 수 (걷기 속도일 때). 빨리 움직이면 속도에 비례해 늘어난다.")]
    [SerializeField, Min(0)] private int _dustPerStep = 6;

    [Tooltip("이 이동 속도(m/s)에서 먼지 수가 2배가 된다.")]
    [SerializeField, Min(0.1f)] private float _doubleDustSpeed = 6f;

    [Tooltip("먼지 한 알의 크기 범위 (m). 최소 ~ 최대 사이에서 무작위로 고른다.")]
    [SerializeField] private Vector2 _sizeRange = new Vector2(0.3f, 0.6f);

    [Tooltip("먼지가 발 뒤로 퍼지는 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _backwardSpeed = 1.2f;

    [Tooltip("먼지가 위로 솟는 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _upwardSpeed = 0.5f;

    [Tooltip("먼지 속도에 더하는 무작위 퍼짐 (m/s)")]
    [SerializeField, Min(0f)] private float _spread = 0.5f;

    [Tooltip("발 뒤쪽으로 띄우는 거리 (m)")]
    [SerializeField, Min(0f)] private float _behindOffset = 0.12f;

    // 걸음 판정
    [Tooltip("이 속도(m/s) 이상으로 움직일 때만 먼지를 낸다. 제자리 공격·회전 중 발 디딤에는 먼지가 나지 않는다.")]
    [SerializeField, Min(0f)] private float _minMoveSpeed = 0.5f;

    [Tooltip("발을 내딛는 중이라고 보는 발 속도 (몸 이동 속도의 배율). 이 배율을 넘었다가 내려와야 한 걸음으로 센다.")]
    [SerializeField, Min(0f)] private float _swingSpeedRatio = 1.5f;

    [Tooltip("발이 땅을 딛었다고 보는 발 속도 (몸 이동 속도의 배율)")]
    [SerializeField, Min(0f)] private float _plantSpeedRatio = 1f;

    [Tooltip("먼지를 내는 발의 최대 높이 (캐릭터 발밑 기준, m). 공중에서 멈춘 발은 무시한다.")]
    [SerializeField, Min(0f)] private float _maxPlantHeight = 0.25f;

    [Tooltip("땅에 있다고 보는 캐릭터 발밑과 바닥 사이의 최대 거리 (m). 점프 중에는 먼지를 내지 않는다.")]
    [SerializeField, Min(0f)] private float _maxGroundGap = 0.15f;

    [Tooltip("공중으로 보는 위아래 이동 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _airborneVerticalSpeed = 0.8f;

    public ParticleSystem DustPrefab => _dustPrefab;
    public int DustPerStep => _dustPerStep;
    public float DoubleDustSpeed => _doubleDustSpeed;
    public Vector2 SizeRange => _sizeRange;
    public float BackwardSpeed => _backwardSpeed;
    public float UpwardSpeed => _upwardSpeed;
    public float Spread => _spread;
    public float BehindOffset => _behindOffset;
    public float MinMoveSpeed => _minMoveSpeed;
    public float SwingSpeedRatio => _swingSpeedRatio;
    public float PlantSpeedRatio => _plantSpeedRatio;
    public float MaxPlantHeight => _maxPlantHeight;
    public float MaxGroundGap => _maxGroundGap;
    public float AirborneVerticalSpeed => _airborneVerticalSpeed;
}
