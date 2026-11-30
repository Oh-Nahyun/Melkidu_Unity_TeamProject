using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Timeline;

// 엘리트 등장 연출 한 번을 재생하는 리그. EliteIntroDirector가 착지 지점에 만들고, 끝나면 스스로 사라진다.
// 연출의 모든 움직임은 이 리그의 로컬 공간에서 짠다. 원점 = 밟힐 잡몹의 처음 위치, +Z = 플레이어 쪽.
// Timeline이 기준점(EliteAnchor·VictimAnchor)과 연출 카메라를 움직이고, 이 스크립트가 엘리트·잡몹을 기준점에 붙인다.
// Timeline 트랙은 이름으로 찾아 런타임에 연결한다: Rig(이 오브젝트의 Animator), Elite(엘리트 Animator), Camera(CinemachineBrain).
// Camera 트랙의 샷은 클립 이름과 같은 이름의 자식 카메라에 연결한다.
[RequireComponent(typeof(PlayableDirector))]
[RequireComponent(typeof(Animator))]
public class EliteIntroRig : MonoBehaviour, INotificationReceiver
{
    public const string RigTrackName = "Rig";
    public const string EliteTrackName = "Elite";
    public const string CameraTrackName = "Camera";

    // 레터박스가 다 내려왔을 때 한쪽 띠가 차지하는 화면 높이 비율
    private const float LetterboxScreenRatio = 0.055f;

    // 지면 높이를 잴 때 레이를 쏘기 시작하는 높이(m, 대상 위). 엘리트가 도약 꼭대기에 있어도 그 위에서 쏜다.
    private const float GroundProbeHeight = 30f;
    private const float GroundProbeDistance = GroundProbeHeight * 2f;

    // 지면으로 보는 레이어. 울타리·건물(Environment) 위에 올라서지 않도록 지면만 본다.
    private const int GroundMask = 1 << Layers.Ground;

    // 카메라 아래 지면을 볼 때 카메라 중심 말고도 좌우·앞을 함께 본다. 옆으로 기운 경사에서 화면 가장자리가 땅을 뚫지 않게 하려는 것이다.
    private const float CameraGroundSampleSide = 1f;
    private const float CameraGroundSampleForward = 1.5f;

    // 연출이 끝나 엘리트·잡몹을 NavMesh에 되돌릴 때 찾을 반경(m)
    private const float NavMeshSnapRadius = 3f;

    [Header("기준점 (Timeline이 움직인다)")]

    [SerializeField]
    private Transform _eliteAnchor;

    [SerializeField]
    private Transform _victimAnchor;

    [Tooltip("두 번째 잡몹부터는 주 잡몹 옆에서 함께 도망친다. 옆으로 이 거리(m)보다 멀어지지 않게 붙인다")]
    [SerializeField, Min(0f)]
    private float _sideVictimMaxOffset = 1.5f;

    [Tooltip("두 번째 잡몹부터는 주 잡몹보다 이 거리(m)만큼 뒤에서 달린다")]
    [SerializeField, Min(0f)]
    private float _sideVictimBackOffset = 0.8f;

    [Header("연출 카메라 (샷 이름 = 오브젝트 이름)")]

    [SerializeField]
    private CinemachineCamera[] _cameras;

    [Header("경사 지형")]

    [Tooltip("엘리트·잡몹이 리그의 평평한 바닥 대신 실제 지면 높이를 따라가게 한다. 경사에서 떠 있거나 묻히지 않는다")]
    [SerializeField]
    private bool _followGround = true;

    [Tooltip("연출 카메라가 지면보다 이만큼(m)은 위에 있게 한다. 경사에서 카메라가 땅속으로 들어가 맵 아래가 보이는 것을 막는다")]
    [SerializeField, Min(0f)]
    private float _cameraGroundClearance = 0.4f;

    [Header("레터박스")]

    [SerializeField]
    private RectTransform _letterboxTop;

    [SerializeField]
    private RectTransform _letterboxBottom;

    [Tooltip("0 = 없음, 1 = 다 내려옴. Timeline의 Rig 트랙이 움직인다")]
    [SerializeField, Range(0f, 1f)]
    private float _letterbox;

    [Header("땅울림")]

    [SerializeField]
    private CameraShakePreset _rumbleShake;

    [SerializeField]
    private SoundCue _rumbleSound;

    [Header("밟기")]

    [SerializeField]
    private CameraShakePreset _stompShake;

    [SerializeField]
    private SoundCue _stompSound;

    [SerializeField]
    private GameObject _stompVfxPrefab;

    [Tooltip("착지 이펙트를 지우기까지의 시간(초)")]
    [SerializeField, Min(0f)]
    private float _stompVfxLifetime = 3f;

    [Tooltip("밟힌 잡몹을 위아래로 누르는 비율. 1이면 누르지 않고, 작을수록 납작해진다")]
    [SerializeField, Range(0.05f, 1f)]
    private float _crushFlattenScale = 0.5f;

    [Tooltip("밟힌 잡몹을 뒤집어 엎드리게 할지. 사망 모션이 등을 대고 눕기 때문이다")]
    [SerializeField]
    private bool _flipCrushedVictims = true;

    [Tooltip("뒤집은 잡몹을 땅에 묻히지 않게 올리는 높이(m). 누워 있는 몸 두께에 맞춘다")]
    [SerializeField, Min(0f)]
    private float _crushedFlipLift = 0.3f;

    [Tooltip("HideGrass 신호에서 지형 풀을 실제로 숨길지. 끄면 신호를 무시한다")]
    [SerializeField]
    private bool _canHideGrass = true;

    [Tooltip("발치 샷에서 주 잡몹이 쓰러져 있을 자리(리그 로컬, m). 사망 자세는 뒤로 넘어지므로 몸통 가운데가 엘리트 오른발 아래 오게 발 쪽으로 비켜 둔다")]
    [SerializeField]
    private Vector3 _crushedLeadPosition = new Vector3(-0.7f, 0f, 3.66f);

    [Tooltip("발치 샷에서 주 잡몹이 바라보는 방향(리그 로컬 Y 회전, 도). -90이면 왼쪽을 보고 오른쪽으로 넘어져 화면을 가로지른다")]
    [SerializeField]
    private float _crushedLeadYaw = -90f;

    [Tooltip("발치 샷에서 나머지 잡몹이 쓰러져 있을 자리(리그 로컬, m). 엘리트 뒤 왼쪽에 두고, 세 번째부터는 좌우를 번갈아 둔다")]
    [SerializeField]
    private Vector3 _crushedSidePosition = new Vector3(-1.5f, 0f, 5f);

    [Tooltip("나머지 잡몹이 바라보는 방향(리그 로컬 Y 회전, 도). 왼쪽 자리에서는 바깥(왼쪽)으로 넘어지게 오른쪽을 본다")]
    [SerializeField]
    private float _crushedSideYaw = 90f;

    [Tooltip("밟는 순간 화면 전체가 멈추는 시간(실제 시간, 초)")]
    [SerializeField, Min(0f)]
    private float _stompHitStop = 0.08f;

    [Header("포효")]

    [SerializeField]
    private CameraShakePreset _roarShake;

    [SerializeField]
    private SoundCue _roarSound;

    [Tooltip("포효 동안 퍼지는 파동 이펙트. 파동마다 화면도 함께 흔들린다")]
    [SerializeField]
    private EliteRoarShockwave _roarShockwavePrefab;

    [Tooltip("파동(흔들림) 횟수")]
    [SerializeField, Min(1)]
    private int _roarPulseCount = 3;

    [Tooltip("파동 사이 간격(초)")]
    [SerializeField, Min(0f)]
    private float _roarPulseInterval = 0.35f;

    [Tooltip("첫 흔들림의 세기 배율. 다음 파동부터 _roarPulseDecay씩 곱해 약해진다")]
    [SerializeField, Min(0f)]
    private float _roarShakeStrength = 1.6f;

    [SerializeField, Range(0f, 1f)]
    private float _roarPulseDecay = 0.75f;

    [Tooltip("파동이 퍼지는 중심의 높이(m). 엘리트 입 높이쯤")]
    [SerializeField, Min(0f)]
    private float _roarFocusHeight = 1.5f;

    private readonly List<EliteIntroVictim> _victims = new List<EliteIntroVictim>();

    // 잡몹마다 VictimAnchor 로컬 공간에서의 자리. 첫 잡몹은 원점이다.
    private readonly List<Vector3> _victimOffsets = new List<Vector3>();

    // 풀을 숨긴 지형과 원래 디테일·나무 표시 거리. 되돌릴 때 쓴다.
    private readonly List<Terrain> _hiddenGrassTerrains = new List<Terrain>();
    private readonly List<float> _detailDistances = new List<float>();
    private readonly List<float> _treeDistances = new List<float>();

    private PlayableDirector _director;
    private Animator _animator;

    private EliteRig _elite;
    private EliteMonsterAI _eliteAi;
    private bool _isPlaying;
    private Coroutine _roarRoutine;

    // 포효 순간. 엘리트 HP바를 이때 띄운다.
    public event Action RoarStarted;

    // 연출이 끝나 엘리트를 놓아준 뒤 한 번 호출된다. 직후 이 리그는 파괴된다.
    public event Action Finished;

    private void Awake()
    {
        _director = GetComponent<PlayableDirector>();
        _animator = GetComponent<Animator>();

        _director.playOnAwake = false;
        _director.extrapolationMode = DirectorWrapMode.None;

        // 게임 시간으로 흘러야 히트 스톱·슬로모션 때 연출도 함께 멈추고 느려진다.
        _director.timeUpdateMode = DirectorUpdateMode.GameTime;

        ApplyLetterbox();
    }

    private void OnEnable()
    {
        _director.stopped += HandleDirectorStopped;
    }

    private void OnDisable()
    {
        _director.stopped -= HandleDirectorStopped;
        StopRoarPulses();
    }

    private void Update()
    {
        if (!_isPlaying)
            return;

        for (int i = 0; i < _victims.Count; i++)
        {
            _victims[i].Tick();
        }
    }

    // Animator(Timeline)가 기준점을 움직인 뒤에 엘리트·잡몹을 붙여야 같은 프레임에 맞는다.
    private void LateUpdate()
    {
        if (!_isPlaying)
            return;

        FollowAnchors();
        ApplyLetterbox();
    }

    private void OnDestroy()
    {
        // 씬을 내리거나 도중에 지워지면 엘리트를 붙잡힌 채로 두지 않는다.
        if (_isPlaying)
        {
            Cleanup();
        }
    }

    // victims는 비어 있으면 안 된다. 첫 잡몹이 밟히고, 나머지는 옆에서 함께 도망치다 충격파에 죽는다.
    public void Play(
        TimelineAsset timeline,
        EliteRig elite,
        IReadOnlyList<EliteIntroVictim> victims,
        CinemachineBrain brain
    )
    {
        if (_isPlaying || timeline == null || elite == null || victims.Count == 0)
            return;

        _elite = elite;
        CaptureElite();
        CaptureVictims(victims);

        Bind(timeline, brain);
        _director.Play(timeline);
        _isPlaying = true;

        // 첫 프레임부터 제자리에 있게 한다. 바로 평가하지 않으면 기준점이 아직 원점이라 엘리트가 한 프레임 땅에 보인다.
        _director.Evaluate();
        FollowAnchors();
    }

    // 연출 카메라들의 리그 로컬 위치. EliteIntroDirector가 프리팹에서 읽어 무대 방향을 고를 때 쓴다.
    public void GetCameraLocalPositions(List<Vector3> results)
    {
        results.Clear();
        foreach (CinemachineCamera shotCamera in _cameras)
        {
            if (shotCamera != null)
            {
                results.Add(transform.InverseTransformPoint(shotCamera.transform.position));
            }
        }
    }

    void INotificationReceiver.OnNotify(Playable origin, INotification notification, object context)
    {
        if (!_isPlaying || notification is not EliteIntroCue cue)
            return;

        switch (cue.CueType)
        {
            case EliteIntroCueType.VictimFlee:
                SetVictimsRunning(true);
                break;
            case EliteIntroCueType.Rumble:
                PlayFeedback(_rumbleShake, _rumbleSound, _victimAnchor.position);
                break;
            case EliteIntroCueType.SlowMotion:
                if (GameTimeController.Instance != null)
                {
                    GameTimeController.Instance.SlowMotion(cue.SlowScale, cue.SlowDuration);
                }
                break;
            case EliteIntroCueType.Stomp:
                Stomp();
                break;
            case EliteIntroCueType.Roar:
                Roar();
                break;
            case EliteIntroCueType.HideGrass:
                HideGrass();
                break;
            case EliteIntroCueType.ShowGrass:
                ShowGrass();
                break;
            case EliteIntroCueType.PlaceCrushedVictims:
                PlaceCrushedVictims();
                break;
        }
    }

    private void CaptureElite()
    {
        _eliteAi = _elite.GetComponent<EliteMonsterAI>();
        if (_eliteAi != null)
        {
            // 생성 직후에 끄면 Start도 다시 켤 때까지 미뤄진다.
            _eliteAi.enabled = false;
        }

        // 위치는 기준점이 정한다. 에이전트는 끄지 않고 위치만 따라가지 않게 해서 EliteMotor가 그대로 동작하게 한다.
        _elite.Agent.updatePosition = false;
        _elite.SetInvulnerable(true);
    }

    private void ReleaseElite()
    {
        if (_elite == null)
            return;

        NavMeshAgent agent = _elite.Agent;
        agent.Warp(GetNearestNavMeshPoint(_elite.transform.position));
        agent.updatePosition = true;
        _elite.SetInvulnerable(false);

        if (_eliteAi != null)
        {
            _eliteAi.enabled = true;
        }
    }

    private void CaptureVictims(IReadOnlyList<EliteIntroVictim> victims)
    {
        _victims.Clear();
        _victimOffsets.Clear();

        Vector3 leadPosition = transform.InverseTransformPoint(victims[0].Body.position);
        for (int i = 0; i < victims.Count; i++)
        {
            EliteIntroVictim victim = victims[i];
            victim.Capture();
            _victims.Add(victim);
            _victimOffsets.Add(i == 0 ? Vector3.zero : GetSideOffset(victim, leadPosition));
        }
    }

    // 옆 잡몹은 지금 서 있는 쪽(좌우)을 지키되, 주 잡몹 바로 옆 뒤에서 달리게 한다.
    private Vector3 GetSideOffset(EliteIntroVictim victim, Vector3 leadPosition)
    {
        Vector3 local = transform.InverseTransformPoint(victim.Body.position) - leadPosition;
        float side = Mathf.Clamp(local.x, -_sideVictimMaxOffset, _sideVictimMaxOffset);
        if (Mathf.Approximately(side, 0f))
        {
            side = _sideVictimMaxOffset;
        }

        return new Vector3(side, 0f, -_sideVictimBackOffset);
    }

    // 이름으로 트랙을 찾아 이번 재생의 대상에 연결한다. 프리팹 안 참조는 런타임에 맞추는 편이 Timeline을 바꿔도 안전하다.
    private void Bind(TimelineAsset timeline, CinemachineBrain brain)
    {
        foreach (TrackAsset track in timeline.GetOutputTracks())
        {
            switch (track.name)
            {
                case RigTrackName:
                    _director.SetGenericBinding(track, _animator);
                    break;
                case EliteTrackName:
                    _director.SetGenericBinding(track, _elite.Animator);
                    break;
                case CameraTrackName:
                    _director.SetGenericBinding(track, brain);
                    BindShots(track);
                    break;
            }
        }
    }

    private void BindShots(TrackAsset cameraTrack)
    {
        foreach (TimelineClip clip in cameraTrack.GetClips())
        {
            if (clip.asset is not CinemachineShot shot)
                continue;

            CinemachineCamera shotCamera = FindCamera(clip.displayName);
            if (shotCamera == null)
            {
                Debug.LogWarning($"[{nameof(EliteIntroRig)}] 샷 '{clip.displayName}'과 이름이 같은 카메라가 없습니다.", this);
                continue;
            }

            _director.SetReferenceValue(shot.VirtualCamera.exposedName, shotCamera);
        }
    }

    private CinemachineCamera FindCamera(string cameraName)
    {
        foreach (CinemachineCamera shotCamera in _cameras)
        {
            if (shotCamera != null && shotCamera.name == cameraName)
                return shotCamera;
        }

        return null;
    }

    // Timeline 기준점은 리그 원점 높이의 평평한 바닥 위에서 움직인다. 경사에서는 그 자리의 지면 높이만큼 올리거나 내린다.
    // CinemachineBrain(실행 순서 100)보다 먼저 실행되므로 카메라 보정도 같은 프레임에 반영된다.
    private void FollowAnchors()
    {
        if (_elite != null)
        {
            _elite.transform.SetPositionAndRotation(OnGround(_eliteAnchor.position), _eliteAnchor.rotation);
        }

        for (int i = 0; i < _victims.Count; i++)
        {
            if (!_victims[i].IsCaptured)
                continue;

            Vector3 position = _victimAnchor.TransformPoint(_victimOffsets[i]);
            _victims[i].Body.SetPositionAndRotation(OnGround(position), _victimAnchor.rotation);
        }

        KeepCamerasAboveGround();
    }

    // 리그 바닥 기준 높이를 지키면서 그 자리의 실제 지면으로 옮긴다.
    private Vector3 OnGround(Vector3 position)
    {
        if (!_followGround || !TryGetGroundHeight(position, out float ground))
            return position;

        position.y += ground - transform.position.y;
        return position;
    }

    // 카메라 주변 지면 중 가장 높은 곳보다 _cameraGroundClearance 이상 위에 있게 한다. 낮을 때만 올리므로 매 프레임 불러도 쌓이지 않는다.
    private void KeepCamerasAboveGround()
    {
        foreach (CinemachineCamera shotCamera in _cameras)
        {
            if (shotCamera == null)
                continue;

            Transform cameraTransform = shotCamera.transform;
            Vector3 position = cameraTransform.position;
            if (!TryGetHighestGroundAround(position, cameraTransform.forward, out float ground))
                continue;

            float minY = ground + _cameraGroundClearance;
            if (position.y < minY)
            {
                position.y = minY;
                cameraTransform.position = position;
            }
        }
    }

    private bool TryGetHighestGroundAround(Vector3 position, Vector3 forward, out float highest)
    {
        forward.y = 0f;
        forward = forward.sqrMagnitude > 0f ? forward.normalized : transform.forward;
        var right = Vector3.Cross(Vector3.up, forward);
        Vector3 ahead = forward * CameraGroundSampleForward;
        Vector3 side = right * CameraGroundSampleSide;

        highest = float.NegativeInfinity;
        bool hasHit = false;
        hasHit |= TryRaiseHighest(position, ref highest);
        hasHit |= TryRaiseHighest(position + side, ref highest);
        hasHit |= TryRaiseHighest(position - side, ref highest);
        hasHit |= TryRaiseHighest(position + ahead + side, ref highest);
        hasHit |= TryRaiseHighest(position + ahead - side, ref highest);
        return hasHit;
    }

    private static bool TryRaiseHighest(Vector3 position, ref float highest)
    {
        if (!TryGetGroundHeight(position, out float ground))
            return false;

        highest = Mathf.Max(highest, ground);
        return true;
    }

    // 연출이 끝나 에이전트를 다시 켤 때 쓸 가장 가까운 NavMesh 위 지점. 경사·턱 때문에 기준점이 NavMesh에서 살짝 벗어나도
    // 에이전트 생성에 실패하지 않게 한다. 못 찾으면 그 자리를 그대로 쓴다.
    public static Vector3 GetNearestNavMeshPoint(Vector3 position)
    {
        return NavMesh.SamplePosition(position, out NavMeshHit hit, NavMeshSnapRadius, NavMesh.AllAreas)
            ? hit.position
            : position;
    }

    // 그 자리 위에서 아래로 쏴서 지면(Ground 레이어) 높이를 찾는다. EliteIntroDirector도 무대를 고를 때 쓴다.
    public static bool TryGetGroundHeight(Vector3 position, out float height)
    {
        Vector3 from = position + Vector3.up * GroundProbeHeight;
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, GroundProbeDistance, GroundMask, QueryTriggerInteraction.Ignore))
        {
            height = hit.point.y;
            return true;
        }

        height = 0f;
        return false;
    }

    private void SetVictimsRunning(bool isRunning)
    {
        for (int i = 0; i < _victims.Count; i++)
        {
            _victims[i].SetRunning(isRunning);
        }
    }

    private void Stomp()
    {
        Vector3 landing = _eliteAnchor.position;

        if (GameTimeController.Instance != null)
        {
            GameTimeController.Instance.Freeze(_stompHitStop);
        }

        PlayFeedback(_stompShake, _stompSound, landing);

        if (_stompVfxPrefab != null)
        {
            GameObject vfx = Instantiate(_stompVfxPrefab, landing, Quaternion.identity);
            Destroy(vfx, _stompVfxLifetime);
        }

        CrushVictims();
    }

    private void Roar()
    {
        PlayFeedback(null, _roarSound, _eliteAnchor.position);
        StopRoarPulses();
        _roarRoutine = StartCoroutine(RoarPulseRoutine());
        RoarStarted?.Invoke();
    }

    // 포효 소리에 맞춰 파동을 몇 번 내보낸다. 파동마다 화면이 흔들리고, 뒤로 갈수록 약해진다.
    private IEnumerator RoarPulseRoutine()
    {
        float strength = _roarShakeStrength;
        var wait = new WaitForSeconds(_roarPulseInterval);
        for (int i = 0; i < _roarPulseCount; i++)
        {
            Vector3 focus = _eliteAnchor.position + Vector3.up * _roarFocusHeight;
            if (_roarShake != null)
            {
                _roarShake.Play(focus, strength);
            }

            if (_roarShockwavePrefab != null)
            {
                EliteRoarShockwave wave = Instantiate(_roarShockwavePrefab, focus, Quaternion.identity);
                wave.ApplyTheme();
            }

            strength *= _roarPulseDecay;
            yield return wait;
        }

        _roarRoutine = null;
    }

    private void StopRoarPulses()
    {
        if (_roarRoutine == null)
            return;

        StopCoroutine(_roarRoutine);
        _roarRoutine = null;
    }

    // 지형의 디테일·나무 표시 거리를 0으로 해 풀을 숨긴다. 맵에 따라 풀을 디테일이 아니라 나무로 심기도 해서 둘 다 끈다.
    // 나무도 함께 사라지지만 바닥 가까운 짧은 샷이라 배경에 거의 걸리지 않는다. 지형 데이터(에셋)는 건드리지 않는다.
    private void HideGrass()
    {
        if (!_canHideGrass || _hiddenGrassTerrains.Count > 0)
            return;

        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            _hiddenGrassTerrains.Add(terrain);
            _detailDistances.Add(terrain.detailObjectDistance);
            _treeDistances.Add(terrain.treeDistance);
            terrain.detailObjectDistance = 0f;
            terrain.treeDistance = 0f;
        }
    }

    private void ShowGrass()
    {
        for (int i = 0; i < _hiddenGrassTerrains.Count; i++)
        {
            Terrain terrain = _hiddenGrassTerrains[i];
            if (terrain == null)
                continue;

            terrain.detailObjectDistance = _detailDistances[i];
            terrain.treeDistance = _treeDistances[i];
        }

        _hiddenGrassTerrains.Clear();
        _detailDistances.Clear();
        _treeDistances.Clear();
    }

    // 밟힌 잡몹은 사망 자세대로 뒤로(도망치던 반대쪽, 발치 카메라 쪽) 넘어져 카메라 바로 옆에 눕는다.
    // 발치 샷으로 바뀌는 순간 쓰러진 몸을 엘리트 오른발 아래 화면 가로 방향으로 옮겨, 발을 중심으로 화면을 채우게 한다.
    private void PlaceCrushedVictims()
    {
        for (int i = 0; i < _victims.Count; i++)
        {
            GetCrushedPlacement(i, out Vector3 localPosition, out float localYaw);
            Vector3 position = OnGround(transform.TransformPoint(localPosition));
            Quaternion rotation = transform.rotation * Quaternion.Euler(0f, localYaw, 0f);
            _victims[i].PlaceCrushed(position, rotation);
        }
    }

    // 주 잡몹은 오른발 아래, 나머지는 엘리트 뒤 왼쪽부터 좌우를 번갈아 둔다(오른쪽 자리는 X와 방향을 뒤집는다).
    private void GetCrushedPlacement(int index, out Vector3 localPosition, out float localYaw)
    {
        if (index == 0)
        {
            localPosition = _crushedLeadPosition;
            localYaw = _crushedLeadYaw;
            return;
        }

        bool isLeft = index % 2 == 1;
        localPosition = _crushedSidePosition;
        localYaw = _crushedSideYaw;
        if (!isLeft)
        {
            localPosition.x = -localPosition.x;
            localYaw = -localYaw;
        }
    }

    private void CrushVictims()
    {
        for (int i = 0; i < _victims.Count; i++)
        {
            _victims[i].Crush(_crushFlattenScale, _flipCrushedVictims ? _crushedFlipLift : -1f);
        }
    }

    private static void PlayFeedback(CameraShakePreset shake, SoundCue sound, Vector3 position)
    {
        if (shake != null)
        {
            shake.Play(position);
        }

        if (sound != null && SoundManager.Instance != null)
        {
            SoundManager.Instance.Play(sound, position);
        }
    }

    private void ApplyLetterbox()
    {
        float height = _letterbox * LetterboxScreenRatio;

        if (_letterboxTop != null)
        {
            _letterboxTop.anchorMin = new Vector2(0f, 1f - height);
        }

        if (_letterboxBottom != null)
        {
            _letterboxBottom.anchorMax = new Vector2(1f, height);
        }
    }

    private void HandleDirectorStopped(PlayableDirector director)
    {
        if (!_isPlaying)
            return;

        Cleanup();
        Finished?.Invoke();
        Destroy(gameObject);
    }

    // 끝났거나 중단됐을 때 공통 정리. 밟기 전에 끊겨도 잡몹을 붙잡힌 채로 두지 않는다.
    private void Cleanup()
    {
        _isPlaying = false;
        ShowGrass();
        CrushVictims();
        _victims.Clear();
        _victimOffsets.Clear();
        ReleaseElite();
    }
}
