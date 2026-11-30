using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

// 보스 첫 등장 연출 (스토리보드 4컷, 약 21초). 보스 연출 전용 카메라로 찍고, 플레이어 메인 카메라로는 찍지 않는다.
// 1컷 : 플레이어(대역)가 교회 쪽으로 걸어가는 모습을 플레이어 오른쪽 위에서 비스듬히 내려다본다
// 2컷 : 교회 앞 낮은 곳에서 교회를 올려다보며 출발해, 끊김 없이 위로 올라가며 지붕 위에 쭈그려 앉은 보스의 발 → 다리 → 얼굴을 비추고 얼굴을 꽉 채워 멈춘다
// 3컷 : 교회 정면 쪽(플레이어 뒤)에서, 보스가 일어나 뛰어내려 교회 앞에 착지한다
// 4컷 : 전투 준비 자세를 취하는 보스를 비추던 카메라가 물러나며 플레이어 전투 카메라 구도로 돌아간다
// 연출 동안 진짜 플레이어는 숨기고 조작을 막은 채 걸음이 끝날 자리로 옮겨 두고, 대역이 대신 걷는다. 4컷으로 넘어가는 순간 진짜 플레이어로 바꾼다.
// HUD 캔버스는 잠시 끄고 위아래 레터박스를 띄운다. 처음 한 번만 재생하고, ESC 두 번으로 건너뛸 수 있다 (건너뛰면 보스는 착지 자리에서 대기 자세로 선다).
// 씬의 교회 앞에 이 리그를 두면, 보스가 생성될 때 BossController 가 TryRequest 로 연출 매니저(CinematicManager)에 재생을 맡긴다.
// 보스 자리는 고정이다 : 지붕은 _perchPoint, 착지는 보스가 생성된 자리(구역의 보스 생성 지점)
[DefaultExecutionOrder(ExecutionOrder)]
public class BossIntroCinematic : MonoBehaviour
{
    // 플레이어 스크립트(0)와 Cinemachine(카메라 이동)이 돈 뒤에 연출 카메라·플레이어 방향을 정한다
    private const int ExecutionOrder = 200;

    [Header("보스가 쭈그려 앉는 지붕 자리 (위치, 보스가 바라볼 방향 = +Z). 착지는 보스가 생성된 자리에 한다")]
    [SerializeField] private Transform _perchPoint;

    [Header("연출 전용 카메라 (꺼 둔 Camera. 시작할 때 메인 카메라 설정을 복사한다)")]
    [SerializeField] private Camera _camera;

    [Header("착지 자리")]
    [Tooltip("켜면 보스가 생성된 자리 대신 _fixedLandingPosition (월드 좌표, 높이는 땅에 맞춘다)에 뛰어내려 착지한다. " +
        "1페이즈 전투와 페이즈 전환 연출도 이 자리에서 시작한다")]
    [SerializeField] private bool _useFixedLanding = true;

    [SerializeField] private Vector3 _fixedLandingPosition = new Vector3(-101.961f, 75.89f, -996.423f);

    [Header("1컷 : 대역 걷기")]
    [Tooltip("켜면 어디서 보스 구역에 들어왔든 대역이 _playerStartPosition (월드 좌표, 높이는 땅에 맞춘다)에서 걷기 시작한다. 끄면 플레이어가 서 있던 자리에서 걷는다")]
    [SerializeField] private bool _useFixedPlayerStart = true;

    [SerializeField] private Vector3 _playerStartPosition = new Vector3(-120.96f, 75.89f, -999.57f);

    [SerializeField] private AnimationClip _standInWalkClip;

    [SerializeField] private AnimationClip _standInIdleClip;

    [Tooltip("걷는 속도 (m/s). 걷기 클립의 실제 속도에 맞춘다")]
    [SerializeField, Min(0.1f)] private float _standInWalkSpeed = 1.36f;

    [Tooltip("보스 착지 자리와 이 거리(m)보다 가까워지면 더 걷지 않는다")]
    [SerializeField, Min(0f)] private float _standInStopDistance = 10f;

    [SerializeField, Min(0.1f)] private float _shot1Duration = 5f;

    [Tooltip("대역 기준 카메라 자리 (x = 오른쪽, y = 위, z = 앞). 시작에서 끝으로 천천히 다가간다")]
    [SerializeField] private Vector3 _shot1StartOffset = new Vector3(5f, 6f, -7f);

    [SerializeField] private Vector3 _shot1EndOffset = new Vector3(4f, 5f, -5.5f);

    [Tooltip("카메라가 바라볼 곳 : 대역 앞쪽 거리와 높이 (m). 화면 아래에 대역, 위쪽에 교회가 함께 들어오게 맞춘다")]
    [SerializeField] private float _shot1LookAhead = 4f;

    [SerializeField] private float _shot1LookHeight = 0f;

    [SerializeField, Range(10f, 90f)] private float _shot1Fov = 64f;

    [Header("2컷 : 교회 앞 낮은 곳에서 교회를 올려다보며 출발하는 카메라 자리와, 처음 바라볼 교회 정면")]
    [SerializeField] private Transform _churchShotStart;

    [SerializeField] private Transform _churchShotLookAt;

    [Header("2컷 : 끊김 없이 위로 올라가며 발 → 다리 → 얼굴을 비추고, 얼굴을 꽉 채워 잡은 채 멈춘다")]
    [SerializeField, Min(0.1f)] private float _faceRiseDuration = 7f;

    [SerializeField, Min(0f)] private float _faceHoldDuration = 3f;
    [SerializeField, Range(10f, 90f)] private float _riseStartFov = 45f;
    [SerializeField, Range(10f, 90f)] private float _faceFov = 28f;

    [Tooltip("얼굴 앞 카메라 거리 (m). 작을수록 얼굴을 꽉 채운다")]
    [SerializeField, Min(0.2f)] private float _faceDistance = 1.45f;

    [Tooltip("얼굴 기준 카메라 높이·옆 거리 (m)")]
    [SerializeField] private float _faceHeightOffset = -0.28f;

    [Tooltip("카메라를 몸 정면(0)과 보스의 시선 정면(1) 사이 어디에 둘지. 1이면 숙인 얼굴을 정면에서 마주 본다")]
    [SerializeField, Range(0f, 1f)] private float _faceGazeFollow = 1f;

    [SerializeField] private float _faceSideOffset;

    [Tooltip("보스가 내려다보는 곳 : 보스 앞 이 거리(m)의 땅. 멀수록 고개를 덜 숙이고 먼 곳을 바라본다")]
    [SerializeField, Min(1f)] private float _faceGazeDistance = 28f;

    [Tooltip("올라가는 길이 교회 벽에서 떨어지는 정도 (m). 곡선 가운데가 이만큼 바깥으로 부푼다")]
    [SerializeField, Min(0f)] private float _riseArcOut = 2.5f;

    [Tooltip("얼굴에서 멈춘 동안 천천히 다가가는 거리 (m)")]
    [SerializeField, Min(0f)] private float _faceHoldPush = 0.1f;

    [Tooltip("보스가 고개를 숙여 교회 앞 땅(뛰어내릴 자리)을 내려다보는 데 걸리는 시간 (올라가는 시간 대비 비율)")]
    [SerializeField, Range(0.01f, 1f)] private float _faceLookDownRatio = 0.35f;

    [Header("3컷 : 뛰어내리기 (착지 자리 기준 카메라 자리 : x = 오른쪽, y = 위, z = 플레이어 쪽. 보스 동작 시간)")]
    [SerializeField] private Vector3 _shot3Offset = new Vector3(2.2f, 1.3f, 5.0f);

    [Tooltip("착지한 뒤 카메라가 겨누는 높이 (m). 낮을수록 발밑 땅이 많이 보인다")]
    [SerializeField] private float _shot3LandLookHeight = 0.5f;

    [Tooltip("착지한 뒤 보스가 고개를 숙여 내려다보는 땅 (보스 앞 거리, m)")]
    [SerializeField, Min(0f)] private float _landLookDownDistance = 1.2f;

    [Tooltip("지붕 위 보스를 당겨 잡는 시작 화각. 뛰어내리는 동안 착지 화각으로 넓어진다")]
    [SerializeField, Range(10f, 90f)] private float _shot3StartFov = 14f;

    [SerializeField, Range(10f, 90f)] private float _shot3Fov = 55f;

    [Tooltip("땅에 꽂히는 순간 빠르게 당겨 잡는 화각과 시간 (초)")]
    [SerializeField, Range(10f, 90f)] private float _shot3LandFov = 34f;

    [SerializeField, Min(0.01f)] private float _shot3LandZoomDuration = 0.3f;
    [SerializeField, Min(0.1f)] private float _shot3Duration = 3f;
    [SerializeField, Min(0f)] private float _riseDuration = 0.45f;
    [SerializeField, Min(0f)] private float _leapWindupDuration = 0.3f;
    [SerializeField, Min(0.1f)] private float _airDuration = 0.95f;

    [Tooltip("지붕과 착지 자리를 잇는 선보다 더 솟아오르는 높이 (m)")]
    [SerializeField, Min(0f)] private float _leapArcHeight = 2.5f;

    [Tooltip("착지 클립(Boss_IntroLand)에서 땅에 꽂히는 순간까지의 시간 (초). 이만큼 먼저 착지 동작을 시작해 땅에 닿는 순간에 맞춘다")]
    [SerializeField, Min(0f)] private float _landImpactTime = 0.08f;

    [Tooltip("카메라가 날아오는 보스를 따라가는 부드러움 (초)")]
    [SerializeField, Min(0.01f)] private float _shot3LookSmoothTime = 0.12f;

    [Header("4컷 : 전투 준비 자세를 비춘 뒤, 카메라가 오른쪽으로 돌아 플레이어 숄더뷰로 돌아가기")]
    [Tooltip("보스 기준 카메라 자리 (x = 보스의 오른쪽 = 화면 왼쪽, y = 위, z = 플레이어 쪽)")]
    [SerializeField] private Vector3 _shot4Offset = new Vector3(0.9f, 1.5f, 3f);

    [SerializeField] private float _shot4LookHeight = 1.5f;
    [SerializeField, Range(10f, 90f)] private float _shot4Fov = 34f;
    [SerializeField, Min(0f)] private float _shot4HoldDuration = 0.8f;
    [SerializeField, Min(0.1f)] private float _shot4BlendDuration = 2.2f;

    [Tooltip("돌아가는 길이 카메라 오른쪽·위로 부푸는 정도 (m). 클수록 크게 돌아 들어간다")]
    [SerializeField, Min(0f)] private float _shot4SwingOut = 2.2f;

    [SerializeField, Min(0f)] private float _shot4SwingUp = 0.6f;

    [Tooltip("4컷 동안 잠깐 보스를 고정해 플레이어 카메라가 보스 쪽을 보게 한 뒤, 돌아가는 길 몇 % 지점에서 고정을 풀지")]
    [SerializeField, Range(0f, 1f)] private float _lockOnReleaseProgress = 0.85f;

    [Header("화면 : 시작 페이드, 레터박스")]
    [SerializeField, Min(0f)] private float _fadeDuration = 0.35f;

    [SerializeField, Range(0f, 0.3f)] private float _letterboxHeight = 0.11f;
    [SerializeField, Min(0.01f)] private float _letterboxInDuration = 0.6f;

    [Tooltip("4컷에서 플레이어 카메라로 돌아가는 동안 몇 % 지점부터 레터박스를 걷을지")]
    [SerializeField, Range(0f, 1f)] private float _letterboxOutStart = 0.55f;

    [Header("카메라 흔들림 : 착지 충격, 손떨림")]
    [SerializeField, Min(0f)] private float _landingShakeAmplitude = 0.22f;

    [SerializeField, Min(0.01f)] private float _landingShakeDuration = 0.5f;
    [SerializeField, Min(0f)] private float _handheldAmplitude = 0.025f;
    [SerializeField, Min(0f)] private float _handheldFrequency = 0.5f;

    [Header("착지 먼지·효과음 (비워두면 없음) : 도약(일어나 뛰어오르기 시작할 때), 착지(땅에 닿는 순간)")]
    [SerializeField] private GameObject _landingEffectPrefab;

    [SerializeField] private SoundCue _leapCue;
    [SerializeField] private SoundCue _landingCue;

    [Header("연출 효과음 (비워두면 없음) : 1컷 시작 횃불, 2컷 시작 바람, 4컷 시작 검 뽑기")]
    [SerializeField] private SoundCue _torchCue;

    [SerializeField] private SoundCue _windCue;
    [SerializeField] private SoundCue _swordDrawCue;

    [Header("연출 효과음 : 2컷 망토 펄럭임과, 2컷 시작부터 몇 초 뒤에 낼지")]
    [SerializeField] private SoundCue _capeFlapCue;

    [SerializeField, Min(0f)] private float _capeFlapDelay = 5.4f;

    [Header("연출 효과음 : 뛰어내리며 떨어지는 소리와, 땅에 닿기 몇 초 전에 낼지 (소리의 가장 큰 부분이 착지 직전에 오도록)")]
    [SerializeField] private SoundCue _descentCue;

    [SerializeField, Min(0f)] private float _descentLeadTime = 1.27f;

    [Header("건너뛸 때 길게 이어지는 연출 소리(횃불·바람·망토)를 줄여 끄는 시간 (초)")]
    [SerializeField, Min(0f)] private float _skipSoundFadeTime = 0.3f;

    // Input System 프로젝트 액션 중 플레이어 조작 맵 이름. 연출 동안 통째로 끈다
    private const string PlayerActionMapName = "Player";

    /// <summary>
    /// 대역·플레이어를 비출 때 겨누는 몸 높이 (m)
    /// </summary>
    private const float BodyLookHeight = 1.2f;

    /// <summary>
    /// 지붕 위 보스 발치를 겨누는 높이 (m)
    /// </summary>
    private const float FeetLookHeight = 0.2f;

    /// <summary>
    /// 머리 뼈를 못 찾았을 때 얼굴 높이 (m)
    /// </summary>
    private const float FallbackHeadHeight = 1.2f;

    /// <summary>
    /// 애니메이션 전환 시간 (초)
    /// </summary>
    private const float CrossFadeDuration = 0.15f;

    private const float LandCrossFadeDuration = 0.08f;

    /// <summary>
    /// 흔들림 잡음 위상을 축마다 다르게 두는 간격
    /// </summary>
    private const float NoiseAxisOffset = 17.3f;

    /// <summary>
    /// 착지 흔들림 잡음 속도
    /// </summary>
    private const float ShakeNoiseSpeed = 25f;

    private static readonly int IntroSquatHash = Animator.StringToHash("IntroSquat");
    private static readonly int IntroRiseHash = Animator.StringToHash("IntroRise");
    private static readonly int IntroLeapHash = Animator.StringToHash("IntroLeap");
    private static readonly int IntroAirHash = Animator.StringToHash("IntroAir");
    private static readonly int IntroLandHash = Animator.StringToHash("IntroLand");
    private static readonly int RoarHash = Animator.StringToHash("Roar");
    private static readonly int IdleHash = Animator.StringToHash("Idle");

    // 연출 동안 길 안내 빛무리를 둘 자리 (대역 기준, x = 오른쪽, z = 앞, m. 높이는 빛무리가 정한다)
    private static readonly Vector3 GuideStandInOffset = new Vector3(1.2f, 0f, 0.6f);

    // 이번 플레이에서 이미 재생했는지 (처음 한 번만 재생한다)
    private static bool _hasPlayed;

    // 연출이 끝난 순간의 보스 (착지 자리) · 플레이어 (걸음이 끝난 자리) 자리와 방향. 재시작으로 연출 없이 다시 싸워도
    // 페이즈 전환 · 사망 연출과 2페이즈 시작 자리를 이 자리로 맞춘다 (BossController.RecordBattleStart)
    private static bool _hasEndPose;
    private static BossBattleStart _endPose;

    public static BossIntroCinematic Instance { get; private set; }

    public bool IsPlaying => _isPlaying;

    private bool _isPlaying;
    private Coroutine _routine;
    private Action _onFinished;

    // 연출 매니저에 맡긴 재생 요청 (끝나면 매니저에 알린다)
    private BossCinematicRequest _request;

    // 보스
    private BossController _boss;
    private Transform _bossTransform;
    private Animator _bossAnimator;
    private BossMove _bossMove;
    private BossIntroLookAt _bossLookAt;
    private bool _defaultBossRootMotion;
    private Vector3 _landingPosition;

    // 2컷에서 보스가 고개 숙여 내려다보는 곳
    private Vector3 _faceGazeTarget;

    // 플레이어와 대역
    private Transform _player;
    private CharacterController _playerController;
    private PlayerTargeting _playerTargeting;

    // 4컷에서 카메라 방향을 맞추려고 이 연출이 잠깐 건 보스 고정인지 (연출이 직접 풀어야 한다)
    private bool _isTemporaryLockOn;
    private Renderer[] _playerRenderers;
    private bool[] _playerRendererStates;

    // 숨긴 진짜 플레이어 모델의 애니메이션 이벤트를 꺼 둔다 (바라보는 방향을 붙잡는 동안 제자리 돌기 동작의 발소리가 나지 않게)
    private Animator _playerAnimator;
    private bool _playerAnimatorFiredEvents;
    private InputActionMap _playerActions;
    private BossIntroStandIn _standIn;

    // 씬의 길 안내 빛무리 (떠 있을 때만 대역 옆으로 데려온다)
    private LightSwarm _guide;
    private Vector3 _standInEnd;
    private Quaternion _playerFacing;
    private bool _isHoldingPlayerFacing;

    // 카메라
    private Camera _mainCamera;
    private int _mainCullingMask;
    private Vector3 _cameraPosition;
    private Quaternion _cameraRotation;
    private float _cameraFov;
    private float _shakeStartTime = float.NegativeInfinity;

    private BossIntroScreen _screen;

    // 길게 이어지는 연출 소리. 건너뛰면 줄여 끈다
    private SoundHandle _torchSound;
    private SoundHandle _windSound;
    private SoundHandle _capeFlapSound;

    // Domain Reload 를 꺼도 이전 플레이의 상태가 남지 않게 한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        _hasPlayed = false;
        _hasEndPose = false;
    }

    // 등장 연출이 끝난 순간의 보스 · 플레이어 자리. 이번 플레이에서 아직 끝까지 재생한 적이 없으면 false
    public static bool TryGetEndPose(out BossBattleStart pose)
    {
        pose = _endPose;
        return _hasEndPose;
    }

    // 보스가 생성될 때 부른다. 연출 매니저에 재생을 맡겼거나 이미 맡겨 두었으면 true (연출이 끝나면 onFinished 를 부른다).
    // 씬에 연출이 없거나 이미 한 번 재생했으면 false 를 돌려주고, 보스는 원래대로 스폰 대기를 한다
    public static bool TryRequest(BossController boss, Action onFinished)
    {
        if (Instance == null || boss == null) return false;
        if (Instance._request != null) return true;
        if (_hasPlayed) return false;

        Instance.Request(boss, onFinished);
        return true;
    }

    private void Request(BossController boss, Action onFinished)
    {
        _hasPlayed = true;
        _onFinished = onFinished;
        _request = new BossCinematicRequest(nameof(BossIntroCinematic), () => Play(boss), Skip);
        _request.Submit();
    }

    private void Awake()
    {
        if (_camera != null)
            _camera.enabled = false;
    }

    private void OnEnable()
    {
        Instance = this;
    }

    // 연출 도중 꺼지면 바꿔 둔 것을 모두 되돌리고 보스 전투를 시작하게 한다. 차례를 기다리던 중이면 요청만 거둔다
    private void OnDisable()
    {
        if (_isPlaying)
        {
            if (_routine != null)
                StopCoroutine(_routine);

            Finish();
        }
        else if (_request != null)
        {
            CompleteRequest();
        }

        if (Instance == this)
            Instance = null;
    }

    private void LateUpdate()
    {
        if (!_isPlaying) return;

        // 조작을 막아도 플레이어 스크립트가 제자리에서 몸을 돌릴 수 있어, 보스를 바라보게 붙잡아 둔다
        if (_isHoldingPlayerFacing && _player != null)
            _player.rotation = _playerFacing;

        KeepGuideBesideStandIn();
        ApplyCamera();
    }

    // 길 안내 빛무리가 떠 있으면, 연출 동안 걸어가는 대역 옆 (대역 기준 오른쪽 앞)에 둔다.
    // 빛무리가 움직인 뒤(Update)에 덮어쓰고, 연출이 끝나면 그 자리에서 빛무리가 원래대로 안내를 이어 간다
    private void KeepGuideBesideStandIn()
    {
        if (_guide == null || !_guide.IsVisible || _standIn == null) return;

        _guide.MoveTo(_standIn.Position + _standIn.Rotation * GuideStandInOffset);
    }

    // 보스가 막 생성된 프레임이라 보스의 다른 컴포넌트가 아직 준비되지 않았을 수 있다.
    // 화면을 바로 검게 가리고 보스만 지붕으로 옮겨 둔 뒤, 다음 프레임에 나머지를 준비한다
    // 연출 매니저가 차례를 주면 부른다
    private void Play(BossController boss)
    {
        _isPlaying = true;

        _screen = new BossIntroScreen();
        _screen.HideHud();
        _screen.SetFade(1f);

        _boss = boss;
        _bossTransform = boss.transform;

        // 정해 둔 착지 자리가 있으면 그 자리 (페이즈 전환 연출 · 1페이즈 전투도 이 자리에서 시작한다), 없으면 보스가 생성된 자리
        _landingPosition = _useFixedLanding ? BossIntroStandIn.SnapToGround(_fixedLandingPosition) : _bossTransform.position;

        if (_perchPoint != null)
            _bossTransform.SetPositionAndRotation(_perchPoint.position, _perchPoint.rotation);

        _routine = StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        yield return null;

        Begin();
        _torchSound = PlayCinematicSound(_torchCue);

        yield return WalkShot();
        yield return FaceRiseShot();
        yield return LeapShot();
        yield return ReturnShot();

        _routine = null;
        Finish();
    }

    // 보스를 지붕에 앉히고, 플레이어를 숨겨 대역을 세우고, 연출 카메라를 켠다
    private void Begin()
    {
        SetupBoss();
        SetupPlayer();
        SetupCamera();
    }

    // 착지 자리(_fixedLandingPosition, 끄면 보스가 생성된 교회 앞 자리)에 착지한다
    private void SetupBoss()
    {
        _bossAnimator = _boss.GetComponentInChildren<Animator>();
        _bossMove = _boss.GetComponent<BossMove>();

        if (_bossMove != null)
        {
            if (_bossMove.TryGetGroundHeight(_landingPosition, out float groundY))
                _landingPosition.y = groundY;

            // 지붕 위·공중 높이는 연출이 직접 맞추므로 바닥 따라가기를 멈춘다
            _bossMove.SetGroundFollowSuspended(true);
        }

        _defaultBossRootMotion = _bossAnimator.applyRootMotion;
        _bossAnimator.applyRootMotion = false;
        _bossAnimator.Play(IntroSquatHash, 0, 0f);

        // 쭈그려 앉아 주위를 살피던 보스가 2컷 끝에 고개를 돌려 카메라를 노려보게 한다
        _bossLookAt = _bossAnimator.gameObject.AddComponent<BossIntroLookAt>();

        if (_perchPoint != null)
            _bossTransform.SetPositionAndRotation(_perchPoint.position, _perchPoint.rotation);
    }

    // 대역은 지금 플레이어 자리에서 착지 자리 쪽으로 걷는다. 진짜 플레이어는 숨긴 채 걸음이 끝날 자리로 미리 옮겨 둔다
    private void SetupPlayer()
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();

        if (player == null) return;

        _player = player.transform;
        _playerController = player.GetComponent<CharacterController>();
        _playerTargeting = player.GetComponent<PlayerTargeting>();

        _playerActions = InputSystem.actions != null ? InputSystem.actions.FindActionMap(PlayerActionMapName) : null;

        if (_playerActions != null)
            _playerActions.Disable();

        // 어디서 들어왔든 정해 둔 자리에서 걷기 시작한다 (연출 카메라로 찍으므로 플레이어가 순간 이동하는 모습은 보이지 않는다)
        Vector3 start = _useFixedPlayerStart ? BossIntroStandIn.SnapToGround(_playerStartPosition) : _player.position;
        Vector3 toLanding = _landingPosition - start;
        toLanding.y = 0f;

        Vector3 direction = (toLanding.sqrMagnitude > Mathf.Epsilon) ? toLanding.normalized : _player.forward;
        float walkDistance = Mathf.Clamp(toLanding.magnitude - _standInStopDistance, 0f,
            _standInWalkSpeed * _shot1Duration);

        _standInEnd = BossIntroStandIn.SnapToGround(start + direction * walkDistance);
        _playerFacing = Quaternion.LookRotation(direction);

        // 길 안내 빛무리가 떠 있으면 대역 옆에 데려다 둔다 (KeepGuideBesideStandIn)
        _guide = FindAnyObjectByType<LightSwarm>();

        // 대역이 걸을 때 인게임과 같은 플레이어 걷기 발소리를 낸다 (진짜 플레이어의 PlayerSound 로, 같은 큐 · 간격 규칙)
        Animator playerModel = player.GetComponentInChildren<Animator>();
        PlayerSound playerSound = player.GetComponent<PlayerSound>();
        Action<float> onFootstep = (playerSound != null) ? clipWeight => playerSound.PlayFootstep(false, clipWeight) : null;
        _standIn = BossIntroStandIn.Create(playerModel, _standInWalkClip, _standInIdleClip, start, _playerFacing, onFootstep);

        // 아직 화면이 검은 동안 대역 옆으로 바로 옮기고 원래 자리의 빛 알갱이를 지운다 (원래 자리에서 사라지는 모습이 보이지 않게)
        if (_guide != null && _guide.IsVisible)
            _guide.Teleport(_standIn.Position + _standIn.Rotation * GuideStandInOffset);

        _playerRenderers = player.GetComponentsInChildren<Renderer>();
        _playerRendererStates = new bool[_playerRenderers.Length];

        for (int i = 0; i < _playerRenderers.Length; i++)
        {
            _playerRendererStates[i] = _playerRenderers[i].enabled;
            _playerRenderers[i].enabled = false;
        }

        // 숨긴 플레이어는 발소리를 내지 않는다 (발소리는 걷는 대역만 낸다)
        _playerAnimator = playerModel;

        if (_playerAnimator != null)
        {
            _playerAnimatorFiredEvents = _playerAnimator.fireEvents;
            _playerAnimator.fireEvents = false;
        }

        TeleportPlayer(_standInEnd, _playerFacing);
        _isHoldingPlayerFacing = true;
    }

    // 메인 카메라는 그대로 두되 아무것도 그리지 않게 하고(다른 스크립트의 Camera.main 은 그대로 쓸 수 있다), 연출 카메라가 위에 그린다
    private void SetupCamera()
    {
        _mainCamera = Camera.main;

        if (_camera == null) return;

        if (_mainCamera != null)
        {
            _camera.CopyFrom(_mainCamera);
            _camera.depth = _mainCamera.depth + 1f;
            CopyRenderSettings(_mainCamera, _camera);

            _mainCullingMask = _mainCamera.cullingMask;
            _mainCamera.cullingMask = 0;
        }

        _cameraPosition = _camera.transform.position;
        _cameraRotation = _camera.transform.rotation;
        _cameraFov = _camera.fieldOfView;
        _camera.enabled = true;
    }

    private static void CopyRenderSettings(Camera source, Camera target)
    {
        if (!source.TryGetComponent(out UniversalAdditionalCameraData sourceData)) return;
        if (!target.TryGetComponent(out UniversalAdditionalCameraData targetData)) return;

        targetData.renderPostProcessing = sourceData.renderPostProcessing;
        targetData.antialiasing = sourceData.antialiasing;
        targetData.volumeLayerMask = sourceData.volumeLayerMask;
        targetData.renderShadows = sourceData.renderShadows;
    }

    // 1컷 : 검은 화면에서 밝아지며, 걸어가는 대역을 오른쪽 위에서 비스듬히 내려다본다
    private IEnumerator WalkShot()
    {
        float elapsed = 0f;

        while (elapsed < _shot1Duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _shot1Duration);

            UpdateScreenIntro(elapsed);

            if (_standIn != null)
            {
                _standIn.WalkTo(_standInEnd, _standInWalkSpeed, Time.deltaTime);

                Vector3 anchor = _standIn.Position + Vector3.up * BodyLookHeight;
                var offset = Vector3.Lerp(_shot1StartOffset, _shot1EndOffset, SmoothStep01(t));
                Vector3 position = anchor + _standIn.Rotation * offset;
                Vector3 lookAt = anchor + _standIn.Rotation * new Vector3(0f, _shot1LookHeight, _shot1LookAhead);

                SetCamera(position, lookAt, _shot1Fov);
            }

            yield return null;
        }

        // 남은 걸음은 마저 걷고 선다 (화면 밖). 발소리는 걸어가는 1컷에서만 낸다
        if (_standIn != null)
        {
            _standIn.WalkTo(_standInEnd, float.MaxValue, Time.deltaTime);
            _standIn.StopFootsteps();
        }
    }

    // 시작 페이드와 레터박스가 들어오는 모습
    private void UpdateScreenIntro(float elapsed)
    {
        float fade = (_fadeDuration > 0f) ? 1f - Mathf.Clamp01(elapsed / _fadeDuration) : 0f;
        _screen.SetFade(fade);
        _screen.SetLetterbox(_letterboxHeight * SmoothStep01(elapsed / _letterboxInDuration));
    }

    // 2컷 : 교회 앞 낮은 곳에서 교회를 올려다보며 출발해, 끊김 없이 위로 올라가며 보스의 발 → 다리 → 얼굴을 비춘다.
    // 끝에서는 얼굴을 화면 가득 잡고 멈춘 채 아주 조금씩 다가간다
    private IEnumerator FaceRiseShot()
    {
        Vector3 forward = Flatten(_bossTransform.forward);
        var right = Vector3.Cross(Vector3.up, forward);
        Vector3 feet = _bossTransform.position + Vector3.up * FeetLookHeight;
        Vector3 start = (_churchShotStart != null) ? _churchShotStart.position : feet + forward * _riseArcOut;
        Vector3 churchLook = (_churchShotLookAt != null) ? _churchShotLookAt.position : feet;

        // 보스가 내려다볼 곳 : 교회 앞 먼 땅 (플레이어가 다가오는 쪽)
        _faceGazeTarget = _bossTransform.position + forward * _faceGazeDistance;
        _faceGazeTarget.y = _landingPosition.y;

        // 2컷이 시작되면 바람 소리를 깔고, 정해 둔 시간 뒤에 망토 펄럭임을 낸다
        _windSound = PlayCinematicSound(_windCue);
        float shotElapsed = 0f;
        bool hasPlayedCapeFlap = false;

        float elapsed = 0f;

        while (elapsed < _faceRiseDuration)
        {
            elapsed += Time.deltaTime;
            shotElapsed += Time.deltaTime;
            TickCapeFlap(shotElapsed, ref hasPlayedCapeFlap);
            float t = SmoothStep01(elapsed / _faceRiseDuration);

            Vector3 head = GetBossHeadPosition();
            Vector3 faceCamera = GetFaceCameraPosition(head, forward, right, 0f);

            // 가운데가 교회 벽 바깥(보스 앞쪽)으로 부푸는 곡선을 따라 올라가, 벽을 뚫지 않고 얼굴 앞에 닿는다
            Vector3 control = Vector3.Lerp(start, faceCamera, 0.5f) + forward * _riseArcOut;
            Vector3 position = QuadraticBezier(start, control, faceCamera, t);

            // 시선은 교회 정면 → 발 → 다리 → 얼굴 순서로 부드럽게 옮긴다
            Vector3 lookAt = CubicBezier(churchLook, feet, GetBossHipsPosition(), head, t);
            SetCamera(position, lookAt, Mathf.Lerp(_riseStartFov, _faceFov, t));

            // 쭈그린 채 고개를 숙여 교회 앞 먼 땅을 내려다본다. 고개는 끝까지 들지 않는다
            SetBossLookAt(_faceGazeTarget, SmoothStep01(elapsed / (_faceRiseDuration * _faceLookDownRatio)));

            yield return null;
        }

        elapsed = 0f;

        while (elapsed < _faceHoldDuration)
        {
            elapsed += Time.deltaTime;
            shotElapsed += Time.deltaTime;
            TickCapeFlap(shotElapsed, ref hasPlayedCapeFlap);
            float t = SmoothStep01(elapsed / Mathf.Max(_faceHoldDuration, Mathf.Epsilon));

            Vector3 head = GetBossHeadPosition();
            Vector3 position = GetFaceCameraPosition(head, forward, right, _faceHoldPush * t);
            SetCamera(position, head, _faceFov);
            SetBossLookAt(_faceGazeTarget, 1f);

            yield return null;
        }
    }

    // 2컷 시작부터 _capeFlapDelay 가 지나면 망토 펄럭임을 한 번 낸다
    private void TickCapeFlap(float shotElapsed, ref bool hasPlayed)
    {
        if (hasPlayed || shotElapsed < _capeFlapDelay) return;

        hasPlayed = true;
        _capeFlapSound = PlayCinematicSound(_capeFlapCue);
    }

    // 연출 소리는 연출 카메라가 보는 장면에 맞춘 2D 소리라 자리와 상관없이 같은 크기로 들린다 (큐의 Spatial Blend 0)
    private SoundHandle PlayCinematicSound(SoundCue cue)
    {
        return BossSound.Play(cue, _landingPosition);
    }

    // 얼굴 앞 카메라 자리. 보스의 시선(교회 앞 먼 땅) 위에 두어, 숙인 얼굴을 정면에서 마주 보게 한다.
    // push 만큼 얼굴 쪽으로 더 다가간다
    private Vector3 GetFaceCameraPosition(Vector3 head, Vector3 forward, Vector3 right, float push)
    {
        Vector3 gaze = (_faceGazeTarget - head).normalized;
        Vector3 direction = Vector3.Slerp(forward, gaze, _faceGazeFollow).normalized;

        return head + direction * (_faceDistance - push) + right * _faceSideOffset + Vector3.up * _faceHeightOffset;
    }

    // 3컷 : 보스가 일어나 도약하고, 포물선을 그리며 교회 앞에 착지한다.
    // 카메라는 교회 앞 착지 자리와 플레이어 사이 낮은 곳에서 교회를 올려다보며, 날아오는 보스를 따라간다
    private IEnumerator LeapShot()
    {
        Vector3 perch = _bossTransform.position;
        Vector3 cameraPosition = _landingPosition + Quaternion.LookRotation(GetBossToPlayer()) * _shot3Offset;
        Vector3 lookAt = perch + Vector3.up * BodyLookHeight;
        Vector3 lookVelocity = Vector3.zero;

        float takeoffTime = _riseDuration + _leapWindupDuration;
        float landTime = takeoffTime + _airDuration;
        bool hasLeapt = false;
        bool hasTakenOff = false;
        bool hasLanded = false;
        bool isLandingAnimation = false;
        bool hasPlayedDescent = false;

        _bossAnimator.CrossFadeInFixedTime(IntroRiseHash, CrossFadeDuration);

        float elapsed = 0f;

        while (elapsed < _shot3Duration)
        {
            elapsed += Time.deltaTime;

            // 일어나는 동안은 플레이어를 노려보다가 뛰어오르면 애니메이션대로 돌아가고,
            // 땅에 꽂힌 뒤에는 고개를 숙여 발 앞 땅을 내려다본다
            if (hasLanded)
            {
                Vector3 groundAhead = _landingPosition + GetBossToPlayer() * _landLookDownDistance;
                SetBossLookAt(groundAhead, SmoothStep01((elapsed - landTime) / _shot3LandZoomDuration));
            }
            else
            {
                SetBossLookAt(_standInEnd + Vector3.up * BodyLookHeight, 1f - SmoothStep01(elapsed / takeoffTime));
            }

            if (!hasLeapt && elapsed >= _riseDuration)
            {
                hasLeapt = true;
                _bossAnimator.CrossFadeInFixedTime(IntroLeapHash, CrossFadeDuration);
                BossSound.Play(_leapCue, perch);
            }

            // 떨어지는 소리는 가장 큰 부분이 착지 직전에 오도록 땅에 닿기 _descentLeadTime 전에 낸다
            if (!hasPlayedDescent && elapsed >= landTime - _descentLeadTime)
            {
                hasPlayedDescent = true;
                PlayCinematicSound(_descentCue);
            }

            if (!hasTakenOff && elapsed >= takeoffTime)
            {
                hasTakenOff = true;
                _bossAnimator.CrossFadeInFixedTime(IntroAirHash, CrossFadeDuration);
            }

            if (hasTakenOff && !hasLanded)
            {
                float s = Mathf.Clamp01((elapsed - takeoffTime) / _airDuration);
                _bossTransform.position = GetLeapPosition(perch, _landingPosition, s);
                _bossTransform.rotation = Quaternion.LookRotation(Flatten(_landingPosition - perch));

                // 착지 동작(칼을 들고 내려와 땅에 꽂히며 깊게 쭈그림)을 미리 시작해, 땅에 꽂히는 순간을 땅에 닿는 순간에 맞춘다
                if (!isLandingAnimation && elapsed >= landTime - _landImpactTime)
                {
                    isLandingAnimation = true;
                    _bossAnimator.CrossFadeInFixedTime(IntroLandHash, LandCrossFadeDuration);
                }

                if (s >= 1f)
                {
                    hasLanded = true;
                    Land();
                }
            }

            // 일어나는 동안은 지붕 위 보스를 당겨 잡고, 뛰어내리는 동안 화각을 넓혀 착지까지 담는다.
            // 땅에 꽂히는 순간에는 빠르게 당겨 잡되, 겨누는 높이를 낮춰 발밑 땅까지 보여 준다
            float landZoom = hasLanded ? SmoothStep01((elapsed - landTime) / _shot3LandZoomDuration) : 0f;
            float lookHeight = Mathf.Lerp(BodyLookHeight, _shot3LandLookHeight, landZoom);
            Vector3 bossTarget = _bossTransform.position + Vector3.up * lookHeight;
            lookAt = Vector3.SmoothDamp(lookAt, bossTarget, ref lookVelocity, _shot3LookSmoothTime);

            float zoomOut = SmoothStep01((elapsed - _riseDuration) / Mathf.Max(landTime - _riseDuration, Mathf.Epsilon));
            float fov = Mathf.Lerp(Mathf.Lerp(_shot3StartFov, _shot3Fov, zoomOut), _shot3LandFov, landZoom);
            SetCamera(cameraPosition, lookAt, fov);

            yield return null;
        }

        if (!hasLanded)
            Land();
    }

    // 땅에 닿는 순간 : 착지 자리에 붙이고 플레이어를 바라보게 한 뒤, 먼지·충격음·흔들림을 낸다
    private void Land()
    {
        _bossTransform.SetPositionAndRotation(_landingPosition, Quaternion.LookRotation(GetBossToPlayer()));

        if (_landingEffectPrefab != null)
            Instantiate(_landingEffectPrefab, _landingPosition, _bossTransform.rotation);

        BossSound.Play(_landingCue, _landingPosition);
        _shakeStartTime = Time.time;
    }

    // 4컷 : 진짜 플레이어로 바꾸고, 전투 준비 자세(포효)를 비춘 뒤 카메라가 오른쪽으로 크게 돌며 플레이어 숄더뷰로 돌아간다
    private IEnumerator ReturnShot()
    {
        SwapStandInToPlayer();
        BeginCameraLockOn();

        _bossAnimator.CrossFadeInFixedTime(RoarHash, CrossFadeDuration);
        PlayCinematicSound(_swordDrawCue);

        BossSound bossSound = _boss.GetComponent<BossSound>();

        if (bossSound != null)
            bossSound.PlayRoar();

        Vector3 toPlayer = GetBossToPlayer();
        var bossBasis = Quaternion.LookRotation(toPlayer);
        Vector3 bossLook = _bossTransform.position + Vector3.up * _shot4LookHeight;
        Vector3 startPosition = _bossTransform.position + bossBasis * _shot4Offset;

        Vector3 groundAhead = _landingPosition + toPlayer * _landLookDownDistance;
        float elapsed = 0f;

        while (elapsed < _shot4HoldDuration)
        {
            elapsed += Time.deltaTime;
            SetCamera(startPosition, bossLook, _shot4Fov);

            // 포효하며 숙였던 고개를 든다
            SetBossLookAt(groundAhead, 1f - SmoothStep01(elapsed / _shot4HoldDuration));

            yield return null;
        }

        SetBossLookAt(groundAhead, 0f);

        // 카메라 오른쪽·위로 부푼 곡선을 따라 돌아, 플레이어 어깨 뒤 메인 카메라 자리에 닿는다.
        // 처음엔 보스를 계속 바라보며 돌고, 끝으로 갈수록 메인 카메라가 보는 방향으로 맞춘다
        elapsed = 0f;

        while (elapsed < _shot4BlendDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / _shot4BlendDuration);
            float t = SmoothStep01(progress);

            Transform target = (_mainCamera != null) ? _mainCamera.transform : _camera.transform;
            float targetFov = (_mainCamera != null) ? _mainCamera.fieldOfView : _shot4Fov;

            Vector3 swingSide = Flatten(target.right);
            Vector3 control = Vector3.Lerp(startPosition, target.position, 0.5f)
                              + swingSide * _shot4SwingOut + Vector3.up * _shot4SwingUp;
            Vector3 position = QuadraticBezier(startPosition, control, target.position, t);

            var lookAtBoss = Quaternion.LookRotation(bossLook - position);
            var rotation = Quaternion.Slerp(lookAtBoss, target.rotation, t * t);
            SetCameraRotation(position, rotation, Mathf.Lerp(_shot4Fov, targetFov, t));

            float letterboxOut = Mathf.Clamp01((progress - _letterboxOutStart) / (1f - _letterboxOutStart));
            _screen.SetLetterbox(_letterboxHeight * (1f - SmoothStep01(letterboxOut)));

            // 플레이어 카메라가 보스 쪽으로 다 돌았으면 잠깐 걸었던 고정을 푼다
            if (progress >= _lockOnReleaseProgress)
                EndCameraLockOn();

            yield return null;
        }
    }

    // 연출 매니저가 건너뛰면 남은 컷을 멈추고, 보스를 플레이어를 바라보는 대기 자세로 세운 뒤 끝낸다
    private void Skip()
    {
        if (!_isPlaying) return;

        StopAllCoroutines();
        _routine = null;

        // 건너뛰면 길게 이어지던 횃불 · 바람 · 망토 소리를 줄여 끈다
        _torchSound.Stop(_skipSoundFadeTime);
        _windSound.Stop(_skipSoundFadeTime);
        _capeFlapSound.Stop(_skipSoundFadeTime);

        if (_bossAnimator != null)
            _bossAnimator.CrossFadeInFixedTime(IdleHash, 0f);

        if (_bossTransform != null && _player != null)
        {
            Vector3 toPlayer = Flatten(_player.position - _landingPosition);

            if (toPlayer.sqrMagnitude > Mathf.Epsilon)
                _bossTransform.rotation = Quaternion.LookRotation(toPlayer);
        }

        Finish();
    }

    // 대역을 없애고 같은 자리에 미리 옮겨 둔 진짜 플레이어를 보인다 (컷이 바뀌는 순간이라 바뀌는 모습은 보이지 않는다)
    private void SwapStandInToPlayer()
    {
        if (_standIn != null)
        {
            _standIn.Destroy();
            _standIn = null;
        }

        ShowPlayer();
    }

    // 연출을 끝낸다 : 화면·카메라·플레이어·보스를 원래대로 돌리고 전투를 시작하게 알린다
    private void Finish()
    {
        _isPlaying = false;
        _isHoldingPlayerFacing = false;
        EndCameraLockOn();

        if (_standIn != null)
        {
            _standIn.Destroy();
            _standIn = null;
        }

        ShowPlayer();

        if (_playerActions != null)
            _playerActions.Enable();

        if (_mainCamera != null)
            _mainCamera.cullingMask = _mainCullingMask;

        if (_camera != null)
            _camera.enabled = false;

        if (_screen != null)
        {
            _screen.Destroy();
            _screen = null;
        }

        RestoreBoss();
        RecordEndPose();
        CompleteRequest();
    }

    // 착지한 보스와 걸음이 끝난 자리에 선 플레이어의 자리 · 방향을 기억한다 (RestoreBoss · ShowPlayer 뒤에 부른다)
    private void RecordEndPose()
    {
        if (_boss == null) return;

        bool hasPlayer = _player != null;
        _endPose = new BossBattleStart(
            _bossTransform.position,
            _bossTransform.rotation,
            hasPlayer,
            hasPlayer ? _player.position : Vector3.zero,
            hasPlayer ? _player.rotation : Quaternion.identity
        );
        _hasEndPose = true;
    }

    // 연출 매니저에 끝났다고 알린 뒤 보스 전투를 시작하게 한다
    private void CompleteRequest()
    {
        BossCinematicRequest request = _request;
        _request = null;
        request?.Complete();

        Action onFinished = _onFinished;
        _onFinished = null;
        onFinished?.Invoke();
    }

    private void RestoreBoss()
    {
        if (_boss == null) return;

        // 도중에 끝났으면 지붕이나 공중에 남지 않게 착지 자리로 옮긴다
        _bossTransform.position = _landingPosition;

        if (_bossAnimator != null)
            _bossAnimator.applyRootMotion = _defaultBossRootMotion;

        if (_bossMove != null)
            _bossMove.SetGroundFollowSuspended(false);

        if (_bossLookAt != null)
        {
            Destroy(_bossLookAt);
            _bossLookAt = null;
        }
    }

    // 전투가 시작될 때 메인 카메라가 보스 쪽을 보도록, 4컷 동안 플레이어가 보스를 잠깐 고정하게 한다.
    // 고정 중에는 PlayerCamera 가 보스가 화면 중앙 영역에 들어오게 시점을 돌린다. 이미 고정 중이면 건드리지 않는다
    private void BeginCameraLockOn()
    {
        if (_playerTargeting == null || _player == null || _playerTargeting.IsLockedOn) return;

        _playerTargeting.ToggleLockOn(Flatten(_landingPosition - _player.position));
        _isTemporaryLockOn = _playerTargeting.IsLockedOn;
    }

    private void EndCameraLockOn()
    {
        if (!_isTemporaryLockOn) return;

        _isTemporaryLockOn = false;

        if (_playerTargeting != null)
            _playerTargeting.ReleaseLockOn();
    }

    // 보스가 고개를 돌려 target 을 바라보는 정도를 정한다 (0 = 애니메이션 그대로)
    private void SetBossLookAt(Vector3 target, float weight)
    {
        if (_bossLookAt == null) return;

        _bossLookAt.Target = target;
        _bossLookAt.Weight = weight;
    }

    private void ShowPlayer()
    {
        if (_playerAnimator != null)
        {
            _playerAnimator.fireEvents = _playerAnimatorFiredEvents;
            _playerAnimator = null;
        }

        if (_playerRenderers == null) return;

        for (int i = 0; i < _playerRenderers.Length; i++)
        {
            if (_playerRenderers[i] != null)
                _playerRenderers[i].enabled = _playerRendererStates[i];
        }

        _playerRenderers = null;
        _playerRendererStates = null;
    }

    private void TeleportPlayer(Vector3 position, Quaternion rotation)
    {
        bool wasControllerEnabled = _playerController != null && _playerController.enabled;

        if (wasControllerEnabled)
            _playerController.enabled = false;

        _player.SetPositionAndRotation(position, rotation);

        if (wasControllerEnabled)
            _playerController.enabled = true;
    }

    private Vector3 GetBossToPlayer()
    {
        Vector3 playerPosition = (_player != null) ? _player.position : _standInEnd;
        Vector3 toPlayer = Flatten(playerPosition - _landingPosition);

        return (toPlayer.sqrMagnitude > Mathf.Epsilon) ? toPlayer : Flatten(-_bossTransform.forward);
    }

    private Vector3 GetBossHeadPosition()
    {
        Transform head = _bossAnimator.isHuman ? _bossAnimator.GetBoneTransform(HumanBodyBones.Head) : null;

        return (head != null) ? head.position : _bossTransform.position + Vector3.up * FallbackHeadHeight;
    }

    private Vector3 GetBossHipsPosition()
    {
        Transform hips = _bossAnimator.isHuman ? _bossAnimator.GetBoneTransform(HumanBodyBones.Hips) : null;

        return (hips != null) ? hips.position : _bossTransform.position + Vector3.up * FallbackHeadHeight * 0.5f;
    }

    // 지붕 → 착지 자리 직선에 포물선 높이를 더한다
    private Vector3 GetLeapPosition(Vector3 from, Vector3 to, float s)
    {
        var position = Vector3.Lerp(from, to, s);
        position.y += 4f * _leapArcHeight * s * (1f - s);

        return position;
    }

    private void SetCamera(Vector3 position, Vector3 lookAt, float fov)
    {
        Vector3 forward = lookAt - position;
        Quaternion rotation = (forward.sqrMagnitude > Mathf.Epsilon) ? Quaternion.LookRotation(forward) : _cameraRotation;

        SetCameraRotation(position, rotation, fov);
    }

    private void SetCameraRotation(Vector3 position, Quaternion rotation, float fov)
    {
        _cameraPosition = position;
        _cameraRotation = rotation;
        _cameraFov = fov;
    }

    // 정한 자리에 손떨림과 착지 흔들림을 더해 연출 카메라에 넣는다
    private void ApplyCamera()
    {
        if (_camera == null) return;

        float time = Time.time;
        Vector3 shake = GetNoise(time * _handheldFrequency) * _handheldAmplitude;

        float shakeElapsed = time - _shakeStartTime;

        if (shakeElapsed < _landingShakeDuration)
        {
            float decay = 1f - shakeElapsed / _landingShakeDuration;
            shake += GetNoise(time * ShakeNoiseSpeed) * (_landingShakeAmplitude * decay * decay);
        }

        _camera.transform.SetPositionAndRotation(_cameraPosition + _cameraRotation * shake, _cameraRotation);
        _camera.fieldOfView = _cameraFov;
    }

    // -1 ~ 1 사이의 부드러운 3축 잡음
    private static Vector3 GetNoise(float time)
    {
        return new Vector3(
            Mathf.PerlinNoise(time, 0f) * 2f - 1f,
            Mathf.PerlinNoise(time, NoiseAxisOffset) * 2f - 1f,
            0f
        );
    }

    private static Vector3 QuadraticBezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    private static Vector3 CubicBezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    private static Vector3 Flatten(Vector3 direction)
    {
        direction.y = 0f;
        return direction.normalized;
    }

    private static float SmoothStep01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
