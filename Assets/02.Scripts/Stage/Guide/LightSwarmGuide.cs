using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 구역을 정화하면 빛무리로 다음 구역 가는 길을 안내한다 (「길찾기 (빛무리 안내) 세부 기획서」).
public class LightSwarmGuide : MonoBehaviour
{
    // 부활 길: 점 사이 간격(m)과 지면을 찾을 때 위에서 내려 쏘는 높이(m)
    private const float ReviveRouteStep = 3f;
    private const float GroundProbeHeight = 20f;
    private const int GroundMask = (1 << Layers.Ground) | (1 << Layers.Environment);

    // 안내하는 길들
    [SerializeField] private GuideRoute[] _routes;

    // 씬에 하나 두는 빛무리 (평소에는 꺼져 있다)
    [SerializeField] private LightSwarm _swarm;

    // 정화 보상 화면
    [SerializeField] private UI_PurifyRewardPanel _rewardPanel;

    // 비어 있으면 씬에서 찾는다
    [SerializeField] private PlayerHealth _playerHealth;

    [SerializeField] private PlayerCamera _playerCamera;

    [Header("시간 (초, 실제 시간. 일시정지 중에는 멈춘다)")]
    // 정화 보상 화면이 완전히 사라진 뒤 빛무리가 나타날 때까지
    [SerializeField] private float _delayAfterReward = 0.5f;

    // 정화 보상 화면이 끝났다는 알림이 오지 않을 때 최대로 기다리는 시간 (구역을 정화한 때부터)
    [SerializeField] private float _rewardWaitTimeout = 15f;

    // 정화 보상 화면이 없을 때 구역을 정화한 뒤 기다리는 시간
    [SerializeField] private float _noPanelDelay = 8.5f;

    // 훈련장처럼 "구역에서 나감"으로 시작하는 길: 구역 밖으로 나간 뒤 나타날 때까지
    [SerializeField] private float _delayAfterLeave = 0.3f;

    // 이어하기로 정화한 구역 입구에서 시작했을 때, 씬이 뜨고 빛무리가 나타날 때까지
    [SerializeField] private float _delayAfterContinue = 1.5f;

    // 부활한 뒤 빛무리가 나타날 때까지
    [SerializeField] private float _delayAfterRevive = 1f;

    // 카메라가 빛무리를 비추는 시간
    [SerializeField] private float _cameraFocusTime = 3f;

    [Header("소리 (비우면 내지 않는다)")]
    // 나타날 때 맑은 종소리 같은 짧은 소리
    [SerializeField] private SoundCue _appearCue;

    // 나는 동안 아주 작은 반짝임 소리
    [SerializeField] private SoundCue _loopCue;

    // 나와 있는 동안 가끔 들리는 아이 웃음소리 (클립 여러 개면 무작위, 같은 클립은 연달아 나오지 않는다)
    [SerializeField] private SoundCue _laughCue;

    // 나타나기 시작한 뒤 첫 웃음소리까지 (초, 실제 시간)
    [SerializeField, Min(0f)] private float _firstLaughDelay = 0.5f;

    // 웃음소리 사이 간격 범위 (초, 실제 시간). 이 안에서 무작위로 고른다
    [SerializeField] private Vector2 _laughInterval = new Vector2(3f, 5f);

    private GuideRoute _activeRoute;

    // 부활했을 때 웨이브 시작 공간까지 안내하는 길
    private GuideRoute _reviveRoute;
    private readonly List<Vector3> _revivePoints = new List<Vector3>();
    private Coroutine _startRoutine;
    private int _rewardHiddenCount;
    private SoundHandle _loopHandle;

    // 다음 웃음소리까지 남은 시간 (초, 실제 시간)
    private float _laughTimer;

    // 전투가 시작되면 빛무리를 흩뜨리기 위해 지켜보는 웨이브 시작 영역 (보스 시작 영역 포함)
    private WaveStartArea[] _waveStartAreas;

    private void Awake()
    {
        if (_playerHealth == null)
            _playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (_playerCamera == null)
            _playerCamera = FindAnyObjectByType<PlayerCamera>();

        _waveStartAreas = FindObjectsByType<WaveStartArea>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (GuideRoute route in _routes)
        {
            if (route == null)
                continue;

            if (route.ClearedArea != null)
                route.ClearedArea.ZoneCleared += HandleZoneCleared;

            if (route.LeftZone != null)
                route.LeftZone.PlayerExited += HandleZoneExited;
        }

        foreach (WaveStartArea area in _waveStartAreas)
            area.WaveStartRequested += HandleWaveStarted;

        if (_swarm != null)
            _swarm.Dispersed += HandleSwarmDispersed;

        if (_rewardPanel != null)
            _rewardPanel.Hidden += HandleRewardHidden;

        if (_playerHealth != null)
            _playerHealth.DiedEvent += HandlePlayerDied;
    }

    private void OnDisable()
    {
        foreach (GuideRoute route in _routes)
        {
            if (route == null)
                continue;

            if (route.ClearedArea != null)
                route.ClearedArea.ZoneCleared -= HandleZoneCleared;

            if (route.LeftZone != null)
                route.LeftZone.PlayerExited -= HandleZoneExited;
        }

        foreach (WaveStartArea area in _waveStartAreas)
        {
            if (area != null)
                area.WaveStartRequested -= HandleWaveStarted;
        }

        if (_swarm != null)
            _swarm.Dispersed -= HandleSwarmDispersed;

        if (_rewardPanel != null)
            _rewardPanel.Hidden -= HandleRewardHidden;

        if (_playerHealth != null)
            _playerHealth.DiedEvent -= HandlePlayerDied;

        // 씬을 내리는 중일 수 있으므로 빛무리는 건드리지 않고 기다리던 안내와 소리만 멈춘다
        if (_startRoutine != null)
        {
            StopCoroutine(_startRoutine);
            _startRoutine = null;
        }

        _activeRoute = null;
        StopLoopSound();
    }

    private void HandleZoneCleared(WaveStartArea area)
    {
        GuideRoute route = FindRoute(area);
        if (route == null)
            return;

        StopGuide();
        _startRoutine = StartCoroutine(StartAfterReward(route));
    }

    // 이어하기: 정화한 구역 입구에서 시작하면, 정화 연출 없이 그 구역에서 다음 구역으로 가는 길을 안내한다
    public void GuideFromCleared(WaveStartArea area)
    {
        GuideRoute route = FindRoute(area);
        if (route == null)
            return;

        StopGuide();
        _startRoutine = StartCoroutine(StartAfterContinue(route));
    }

    // 부활: from(부활 위치)에서 플레이어 앞에 다시 피어올라 안내한다
    public void GuideAfterRevive(WaveStartArea area, bool isCleared, Vector3 from)
    {
        if (area == null)
            return;

        GuideRoute route = isCleared ? FindRoute(area) : GetReviveRoute(area, from);
        if (route == null)
            return;

        StopGuide();
        _startRoutine = StartCoroutine(StartAfterRevive(route));
    }

    private IEnumerator StartAfterRevive(GuideRoute route)
    {
        yield return UnpausedTime.Wait(_delayAfterRevive);
        _startRoutine = null;
        BeginRoute(route, true, false);
    }

    // 부활 위치에서 웨이브 시작 공간(트리거 가운데)까지 곧게 잇는 길.
    private GuideRoute GetReviveRoute(WaveStartArea area, Vector3 from)
    {
        if (!area.TryGetComponent(out Collider trigger))
            return null;

        if (_reviveRoute == null)
            _reviveRoute = gameObject.AddComponent<GuideRoute>();

        Vector3 target = trigger.bounds.center;
        Vector3 flat = target - from;
        flat.y = 0f;
        int segments = Mathf.Max(1, Mathf.CeilToInt(flat.magnitude / ReviveRouteStep));

        _revivePoints.Clear();
        for (int i = 0; i <= segments; i++)
        {
            var point = Vector3.Lerp(from, target, (float)i / segments);
            _revivePoints.Add(SnapToGround(point, from.y));
        }

        _reviveRoute.SetPoints(_revivePoints);
        return _reviveRoute;
    }

    // 위에서 아래로 지면을 찾아 그 높이로 맞춘다
    private static Vector3 SnapToGround(Vector3 point, float fallbackY)
    {
        var origin = new Vector3(point.x, Mathf.Max(point.y, fallbackY) + GroundProbeHeight, point.z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundProbeHeight * 2f + 50f, GroundMask, QueryTriggerInteraction.Ignore))
            return hit.point;

        point.y = fallbackY;
        return point;
    }

    private IEnumerator StartAfterContinue(GuideRoute route)
    {
        yield return UnpausedTime.Wait(_delayAfterContinue);
        _startRoutine = null;
        BeginRoute(route, false);
    }

    // 훈련장 밖으로 나가면 다음 구역까지 안내한다
    private void HandleZoneExited(StageZone zone)
    {
        GuideRoute route = FindRoute(zone);
        if (route == null || route == _activeRoute)
            return;

        StopGuide();
        _startRoutine = StartCoroutine(StartAfterLeave(route));
    }

    private IEnumerator StartAfterLeave(GuideRoute route)
    {
        yield return UnpausedTime.Wait(_delayAfterLeave);
        _startRoutine = null;

        // 그 사이 훈련장으로 돌아갔으면 띄우지 않는다
        if (route.LeftZone != null && route.LeftZone.IsPlayerInside)
            yield break;

        BeginRoute(route, true);
    }

    private IEnumerator StartAfterReward(GuideRoute route)
    {
        // 정화 보상 화면이 뜨고 완전히 사라질 때까지 기다린다
        if (_rewardPanel != null)
        {
            int hiddenCount = _rewardHiddenCount;
            float waited = 0f;
            while (_rewardHiddenCount == hiddenCount && waited < _rewardWaitTimeout)
            {
                waited += UnpausedTime.DeltaTime;
                yield return null;
            }
        }
        else
        {
            yield return UnpausedTime.Wait(_noPanelDelay);
        }

        yield return UnpausedTime.Wait(_delayAfterReward);
        _startRoutine = null;

        // 어느 스테이지든 길의 시작점이 아니라 플레이어 앞에서 피어오른다
        BeginRoute(route, true);
    }

    // 플레이어가 죽었으면 띄우지 않는다.
    private void BeginRoute(GuideRoute route, bool startAheadOfPlayer, bool canFocusCamera = true)
    {
        bool isDead = _playerHealth != null && _playerHealth.IsDead;
        if (isDead || _swarm == null || _playerHealth == null)
            return;

        if (!_swarm.Begin(route, _playerHealth.transform, startAheadOfPlayer))
            return;

        _activeRoute = route;
        _laughTimer = _firstLaughDelay;
        PlaySounds();

        if (canFocusCamera && route.FocusCamera && _playerCamera != null)
            _playerCamera.FocusOn(_swarm.transform, _cameraFocusTime);
    }

    private void Update()
    {
        UpdateLaugh();
    }

    // 빛무리가 안내하는 동안(흩어지기 전) 정해 둔 간격마다 웃음소리를 하나씩 낸다. 일시정지 중에는 시간이 흐르지 않는다
    private void UpdateLaugh()
    {
        if (_laughCue == null || _activeRoute == null || _swarm == null || !_swarm.IsVisible || _swarm.IsDispersing)
            return;

        _laughTimer -= UnpausedTime.DeltaTime;
        if (_laughTimer > 0f)
            return;

        _laughTimer = Random.Range(_laughInterval.x, _laughInterval.y);
        if (SoundManager.Instance != null)
            SoundManager.Instance.Play(_laughCue, _swarm.transform);
    }

    // 전투 중에는 빛무리를 쓰지 않는다
    private void HandleWaveStarted(WaveStartArea area)
    {
        if (_startRoutine != null)
        {
            StopCoroutine(_startRoutine);
            _startRoutine = null;
        }

        if (_swarm != null)
            _swarm.Disperse();
    }

    // 끝점 도착 · 전투 시작으로 흩어지면 안내를 끝낸다
    private void HandleSwarmDispersed()
    {
        _activeRoute = null;
        StopLoopSound();
    }

    private void HandleRewardHidden()
    {
        _rewardHiddenCount++;
    }

    private void HandlePlayerDied()
    {
        StopGuide();
    }

    // 기다리던 안내를 취소하고 떠 있는 빛무리를 바로 없앤다
    private void StopGuide()
    {
        if (_startRoutine != null)
        {
            StopCoroutine(_startRoutine);
            _startRoutine = null;
        }

        _activeRoute = null;
        StopLoopSound();
        if (_swarm != null && _swarm.IsVisible)
            _swarm.Hide();
    }

    private GuideRoute FindRoute(StageZone leftZone)
    {
        foreach (GuideRoute route in _routes)
        {
            if (route != null && route.LeftZone == leftZone && route.IsValid)
                return route;
        }

        return null;
    }

    private GuideRoute FindRoute(WaveStartArea area)
    {
        foreach (GuideRoute route in _routes)
        {
            if (route != null && route.ClearedArea == area && route.IsValid)
                return route;
        }

        return null;
    }

    private void PlaySounds()
    {
        SoundManager sound = SoundManager.Instance;
        if (sound == null)
            return;

        if (_appearCue != null)
            sound.Play(_appearCue, _swarm.transform.position);

        if (_loopCue != null)
            _loopHandle = sound.Play(_loopCue, _swarm.transform);
    }

    private void StopLoopSound()
    {
        _loopHandle.Stop();
        _loopHandle = SoundHandle.None;
    }
}
