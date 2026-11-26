using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// 격노 컷신. 카메라를 엘리트로 옮기고 플레이어 입력을 잠근 뒤, 표효가 끝나면 플레이어 시점으로 돌려 잠금을 푼다.
// 씬에 연출 관리자(CinematicManager)가 있으면 시작할 때 바로 재생(PlayImmediately)으로 알리고, 입력 잠금 · HUD 숨김은 관리자에게 맡긴다
// (다른 기능이 연출 중임을 알고, 다른 연출과 겹치지 않는다). 플레이어 시점으로 다 돌아가면(Release) 관리자에 끝났다고 알린다.
// 관리자가 없는 씬(테스트 씬 등)에서는 지금처럼 직접 입력을 잠근다.
// 관리자를 거치면 ESC 두 번으로 건너뛸 수 있다(Skip). 관리자가 화면을 검게 덮은 뒤 부르므로 카메라를 바로 플레이어 시점으로 돌리고,
// 표효는 게임 화면에서 이어서 한다.
// 실행 순서: PlayerController(0)가 제자리 회전을 정한 뒤, CinemachineBrain(100)보다 먼저 그 회전을 취소한다.
[DefaultExecutionOrder(ExecutionOrder)]
public class EliteRageCinematic : MonoBehaviour
{
    private const int ExecutionOrder = 50;

    // 컷신 동안 통째로 끌 플레이어 조작 맵 이름
    private const string PlayerActionMapName = "Player";

    // 플레이어 카메라보다 높은 우선순위
    private const int CameraPriority = 100;

    // 플레이어 카메라로 돌아갈 때 쓰는 우선순위
    private const int HiddenCameraPriority = -100;

    // 카메라 시선을 가리는지 검사할 레이어
    private const int ViewObstacleMask = (1 << Layers.Ground) | (1 << Layers.Environment);

    // 벽에 막혔을 때 카메라를 벽에서 띄우는 거리(m)
    private const float WallPadding = 0.3f;

    private const float MinDirectionSqrMagnitude = 0.0001f;

    // 플레이어 카메라에서 흔들림 설정을 못 읽었을 때 받을 Impulse 채널 (CameraShakePreset 기본 채널)
    private const int DefaultImpulseChannel = 1;

    private enum Phase
    {
        None,
        BlendIn,
        Roar,
        BlendOut,
    }

    [Header("타이밍")]
    [Tooltip("카메라가 엘리트로 이동하는 시간(초)")]
    [SerializeField, Min(0f)] private float _blendInDuration = 0.7f;
    [Tooltip("표효가 끝난 뒤 플레이어 시점으로 돌아가는 시간(초). 다 돌아가면 입력 잠금을 푼다")]
    [SerializeField, Min(0f)] private float _blendOutDuration = 0.7f;

    [Header("구도 (엘리트 크기 1 기준, 크기 배율이 곱해진다)")]
    [Tooltip("엘리트에서 카메라까지 수평 거리(m)")]
    [SerializeField, Min(0f)] private float _cameraDistance = 4.5f;
    [Tooltip("카메라 높이(m)")]
    [SerializeField] private float _cameraHeight = 1.2f;
    [Tooltip("카메라가 바라볼 엘리트 높이(m)")]
    [SerializeField] private float _lookHeight = 1.6f;
    [Tooltip("엘리트→플레이어 방향에서 옆으로 비트는 각도(도). 플레이어가 엘리트를 가리지 않게 한다")]
    [SerializeField] private float _cameraYaw = 30f;
    [SerializeField, Range(1f, 179f)] private float _fieldOfView = 40f;

    private InputActionMap _playerActions;
    private CinemachineBrain _brain;
    private CinemachineBlendDefinition _savedBlend;
    private CinemachineCamera _camera;
    private PlayerTurn _playerTurn;

    private Phase _phase;
    private float _phaseStartTime;

    // 연출 관리자에 알린 이번 컷신. 관리자가 없으면 null
    private RageCinematicEntry _entry;

    public bool IsPlaying => _phase != Phase.None;

    // 카메라가 엘리트로 이동 중이면 true. 도착하면 표효를 시작한다.
    public bool IsHoldingRoar => _phase == Phase.BlendIn;

    // 이번 컷신을 플레이어가 건너뛰었는지. EliteRageController가 보고 레터박스를 걷는다
    public bool WasSkipped { get; private set; }

    // 건너뛸 수 있는 동안 (카메라가 엘리트로 가거나 엘리트를 보고 있을 때)
    public bool CanSkip => _phase == Phase.BlendIn || _phase == Phase.Roar;

    private void Awake()
    {
        _playerActions = InputSystem.actions != null ? InputSystem.actions.FindActionMap(PlayerActionMapName) : null;
    }

    private void OnDisable()
    {
        Release();
    }

    private void Update()
    {
        if (_phase == Phase.None)
            return;

        // PlayerTurn은 Camera.main 쪽으로 몸을 돌리므로 컷신 카메라를 보고 돌지 않게 막는다.
        if (_playerTurn != null)
        {
            _playerTurn.StopTurn();
        }

        float elapsed = Time.time - _phaseStartTime;
        switch (_phase)
        {
            case Phase.BlendIn:
                if (elapsed >= _blendInDuration) SetPhase(Phase.Roar);
                break;
            case Phase.BlendOut:
                if (elapsed >= _blendOutDuration) Release();
                break;
        }
    }

    // 카메라를 엘리트로 옮기고 플레이어를 잠근다. player가 null이어도 카메라 연출은 한다.
    public void Begin(Transform player)
    {
        if (IsPlaying)
            return;

        WasSkipped = false;
        if (CinematicManager.Instance != null)
        {
            _entry = new RageCinematicEntry(this);
            CinematicManager.Instance.PlayImmediately(_entry);
        }
        else
        {
            SetPlayerInputEnabled(false);
        }

        _playerTurn = player != null ? player.GetComponentInChildren<PlayerTurn>() : null;

        _brain = FindBrain();
        if (_brain != null)
        {
            _savedBlend = _brain.DefaultBlend;
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _blendInDuration);
        }

        // 블렌드가 시작되면 활성 카메라가 바뀌므로 그 전에 플레이어 카메라의 흔들림 설정을 읽는다.
        CinemachineImpulseListener playerListener = FindActiveListener();
        _camera = CreateCamera(player, playerListener);
        SetPhase(Phase.BlendIn);
    }

    // 표효가 끝나면 부른다. 플레이어 시점으로 돌아간 뒤 잠금을 푼다.
    public void End()
    {
        if (!IsPlaying || _phase == Phase.BlendOut)
            return;

        if (_brain != null)
        {
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _blendOutDuration);
        }

        // 바로 지우면 블렌드 없이 끊기므로 우선순위만 내리고, 다 돌아간 뒤 Release에서 지운다.
        if (_camera != null)
        {
            SetCameraPriority(_camera, HiddenCameraPriority);
        }

        SetPhase(Phase.BlendOut);
    }

    // 건너뛰기. 화면이 검게 덮인 뒤 불리므로 블렌드 없이 바로 플레이어 시점으로 돌아간다 (표효 · 무적은 EliteRageController가 그대로 진행한다)
    public void Skip()
    {
        if (!CanSkip)
            return;

        WasSkipped = true;
        Release();

        // 레터박스도 검은 화면 동안 걷는다 (EliteRageController가 만든 것. 화면이 밝아질 때 남아 있지 않게)
        foreach (EliteRageLetterbox letterbox in FindObjectsByType<EliteRageLetterbox>(FindObjectsSortMode.None))
        {
            letterbox.Hide();
        }
    }

    // 사망 등으로 중단되면 바로 되돌린다.
    public void Cancel()
    {
        Release();
    }

    private void SetPhase(Phase phase)
    {
        _phase = phase;
        _phaseStartTime = Time.time;
    }

    private void Release()
    {
        if (_phase == Phase.None)
            return;

        if (_camera != null)
        {
            Destroy(_camera.gameObject);
            _camera = null;
        }

        if (_brain != null)
        {
            _brain.DefaultBlend = _savedBlend;
            _brain = null;
        }

        _playerTurn = null;
        _phase = Phase.None;

        if (_entry != null)
        {
            RageCinematicEntry entry = _entry;
            _entry = null;
            entry.Finish();
        }
        else
        {
            SetPlayerInputEnabled(true);
        }
    }

    private CinemachineCamera CreateCamera(Transform player, CinemachineImpulseListener playerListener)
    {
        float scale = transform.lossyScale.y;
        Vector3 lookPoint = transform.position + Vector3.up * (_lookHeight * scale);
        Vector3 position = GetCameraPosition(player, lookPoint, scale);

        var cameraObject = new GameObject("EliteRageCamera");
        cameraObject.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookPoint - position));

        CinemachineCamera rageCamera = cameraObject.AddComponent<CinemachineCamera>();
        SetCameraPriority(rageCamera, CameraPriority);

        LensSettings lens = LensSettings.Default;
        lens.FieldOfView = _fieldOfView;
        rageCamera.Lens = lens;

        // 표효 파동 흔들림(Impulse)을 받는다. 런타임 AddComponent는 기본값(채널·세기)이 비어 있어 플레이어 카메라 설정을 복사한다.
        CinemachineImpulseListener listener = cameraObject.AddComponent<CinemachineImpulseListener>();
        if (playerListener != null)
        {
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(playerListener), listener);
        }
        else
        {
            SetDefaultListener(listener);
        }

        return rageCamera;
    }

    private static void SetDefaultListener(CinemachineImpulseListener listener)
    {
        listener.ChannelMask = DefaultImpulseChannel;
        listener.Gain = 1f;
        listener.UseCameraSpace = true;
        listener.ReactionSettings = new CinemachineImpulseListener.ImpulseReaction
        {
            AmplitudeGain = 1f,
            FrequencyGain = 1f,
            Duration = 1f,
        };
    }

    // 지금 화면을 찍는 카메라(플레이어 카메라)의 흔들림 수신 설정
    private CinemachineImpulseListener FindActiveListener()
    {
        if (_brain == null || _brain.ActiveVirtualCamera is not Component activeCamera)
            return null;

        return activeCamera.GetComponent<CinemachineImpulseListener>();
    }

    // 엘리트 앞(플레이어 쪽)에서 옆으로 비튼 자리. 한쪽이 벽에 막히면 반대쪽, 둘 다 막히면 벽 앞까지 당긴다.
    private Vector3 GetCameraPosition(Transform player, Vector3 lookPoint, float scale)
    {
        Vector3 forward = player != null ? player.position - transform.position : transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < MinDirectionSqrMagnitude)
        {
            forward = transform.forward;
            forward.y = 0f;
        }

        forward.Normalize();
        Vector3 first = GetDesiredPosition(Quaternion.Euler(0f, _cameraYaw, 0f) * forward, scale);
        if (!IsBlocked(lookPoint, first, out RaycastHit hit))
            return first;

        Vector3 second = GetDesiredPosition(Quaternion.Euler(0f, -_cameraYaw, 0f) * forward, scale);
        if (!IsBlocked(lookPoint, second, out _))
            return second;

        return hit.point + (lookPoint - first).normalized * WallPadding;
    }

    private Vector3 GetDesiredPosition(Vector3 direction, float scale)
    {
        return transform.position + direction * (_cameraDistance * scale) + Vector3.up * (_cameraHeight * scale);
    }

    private static void SetCameraPriority(CinemachineCamera target, int value)
    {
        PrioritySettings priority = target.Priority;
        priority.Enabled = true;
        priority.Value = value;
        target.Priority = priority;
    }

    private static bool IsBlocked(Vector3 from, Vector3 to, out RaycastHit hit)
    {
        return Physics.Linecast(from, to, out hit, ViewObstacleMask, QueryTriggerInteraction.Ignore);
    }

    private static CinemachineBrain FindBrain()
    {
        Camera mainCamera = Camera.main;
        return mainCamera != null ? mainCamera.GetComponent<CinemachineBrain>() : null;
    }

    // 프로토타입: 등장 연출과 같이 플레이어 조작 맵을 통째로 끈다.
    private void SetPlayerInputEnabled(bool isEnabled)
    {
        if (_playerActions == null)
            return;

        if (isEnabled)
        {
            _playerActions.Enable();
        }
        else
        {
            _playerActions.Disable();
        }
    }

    // 연출 관리자에 알리는 격노 컷신. 입력 잠금 · HUD 숨김은 관리자가 한다
    private sealed class RageCinematicEntry : ICinematic
    {
        private readonly EliteRageCinematic _owner;
        private System.Action _onFinished;

        public RageCinematicEntry(EliteRageCinematic owner)
        {
            _owner = owner;
        }

        public string Name => "엘리트 격노";
        public bool LocksPlayerInput => true;
        public bool HidesHud => true;
        public bool CanSkip => _owner != null && _owner.CanSkip;

        public void Play(System.Action onFinished)
        {
            _onFinished = onFinished;
        }

        public void Skip()
        {
            if (_owner != null)
                _owner.Skip();
        }

        // 플레이어 시점으로 다 돌아갔거나 중단됐을 때 부른다
        public void Finish()
        {
            System.Action onFinished = _onFinished;
            _onFinished = null;
            onFinished?.Invoke();
        }
    }
}
