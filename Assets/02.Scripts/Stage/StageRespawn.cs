using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 플레이어가 죽으면 지금 싸우던 스테이지의 입구(StageZone 재시작 위치)에서 되살린다.
public class StageRespawn : MonoBehaviour
{
    // 재시작 위치 위에서 바닥을 찾기 시작하는 높이 (m)
    private const float GroundProbeHeight = 20f;

    // 바닥을 찾는 최대 거리 (m)
    private const float GroundProbeDistance = 60f;

    // 웨이브 시작 공간이 이보다 가까우면(재시작 위치가 그 안에 있으면) 방향을 정하지 않고 재시작 위치의 방향을 쓴다 (m)
    private const float MinFacingDistance = 0.5f;

    // 죽은 플레이어
    [SerializeField] private PlayerHealth _playerHealth;

    // 죽고 나서 되살릴 때까지 기다리는 시간 (초)
    [SerializeField] private float _restartDelay = 3f;

    // 사망 화면
    [SerializeField] private UI_DeathScreen _deathScreen;

    private readonly HashSet<WaveStartArea> _clearedAreas = new HashSet<WaveStartArea>();
    private PlayerController _playerController;
    private PlayerCamera _playerCamera;
    private LightSwarmGuide _guide;
    private WaveStartArea[] _waveStartAreas;
    private WaveStartArea _currentArea;
    private Vector3 _startPosition;
    private Quaternion _startRotation;
    private Coroutine _restartRoutine;

    private void Awake()
    {
        if (_playerHealth == null)
            _playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (_playerHealth != null)
        {
            _playerController = _playerHealth.GetComponent<PlayerController>();
            _playerCamera = _playerHealth.GetComponent<PlayerCamera>();
        }

        if (_deathScreen == null)
            _deathScreen = FindAnyObjectByType<UI_DeathScreen>();

        _guide = FindAnyObjectByType<LightSwarmGuide>();

        _waveStartAreas = FindObjectsByType<WaveStartArea>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        if (_playerHealth != null)
            _playerHealth.DiedEvent += HandlePlayerDied;

        foreach (WaveStartArea area in _waveStartAreas)
        {
            area.WaveStartRequested += HandleWaveStartRequested;
            area.ZoneCleared += HandleZoneCleared;
        }
    }

    private void OnDisable()
    {
        if (_playerHealth != null)
            _playerHealth.DiedEvent -= HandlePlayerDied;

        foreach (WaveStartArea area in _waveStartAreas)
        {
            if (area == null)
                continue;

            area.WaveStartRequested -= HandleWaveStartRequested;
            area.ZoneCleared -= HandleZoneCleared;
        }

        if (_restartRoutine != null)
        {
            StopCoroutine(_restartRoutine);
            _restartRoutine = null;
        }
    }

    // 어느 구역에도 들어가기 전에 죽으면 돌아올 위치
    private void Start()
    {
        if (_playerHealth == null)
            return;

        _startPosition = _playerHealth.transform.position;
        _startRotation = _playerHealth.transform.rotation;
    }

    // 이어하기: 저장에서 정화한 구역을 넣는다
    public void RestoreCleared(WaveStartArea area)
    {
        if (area == null)
            return;

        _clearedAreas.Add(area);
        _currentArea = area;
    }

    // 플레이어를 구역 입구(재시작 위치, 지면 위)로 옮긴다
    public void PlaceAtEntrance(WaveStartArea area)
    {
        if (area == null || area.Zone == null || _playerHealth == null)
            return;

        PlayerMovement movement = _playerHealth.GetComponent<PlayerMovement>();
        if (movement == null)
            return;

        Transform point = area.Zone.SpawnPoint;
        Vector3 position = FindGroundPosition(point.position);
        Quaternion facing = GetFacing(area, position, point.rotation);
        movement.Teleport(position, facing);
        LookCamera(facing);
    }

    private void HandleWaveStartRequested(WaveStartArea area)
    {
        _currentArea = area;
    }

    private void HandleZoneCleared(WaveStartArea area)
    {
        _clearedAreas.Add(area);
    }

    private void HandlePlayerDied()
    {
        if (_restartRoutine != null || _playerController == null)
            return;

        _restartRoutine = StartCoroutine(RestartAfterDelay());
    }

    private IEnumerator RestartAfterDelay()
    {
        yield return new WaitForSeconds(_restartDelay);

        _restartRoutine = null;
        if (_deathScreen != null)
            _deathScreen.Play(Restart);
        else
            Restart();
    }

    // 싸우던 구역을 되돌리고 그 구역 입구에서 되살린다
    private void Restart()
    {
        if (_currentArea == null || _currentArea.Zone == null)
        {
            _playerController.Revive(_startPosition, _startRotation);
            return;
        }

        bool isCleared = _clearedAreas.Contains(_currentArea);
        if (!isCleared)
        {
            _currentArea.ResetArea();
            _currentArea.Zone.OpenGates();
        }

        Transform point = _currentArea.Zone.SpawnPoint;
        Vector3 position = FindGroundPosition(point.position);
        Quaternion facing = GetFacing(_currentArea, position, point.rotation);
        _playerController.Revive(position, facing);
        LookCamera(facing);

        if (_guide != null)
            _guide.GuideAfterRevive(_currentArea, isCleared, position);
    }

    // 카메라 시점을 몸과 같은 쪽으로 돌린다
    private void LookCamera(Quaternion facing)
    {
        if (_playerCamera != null)
            _playerCamera.LookTowards(facing * Vector3.forward);
    }

    // position에서 구역의 웨이브 시작 공간(트리거 가운데) 쪽을 수평으로 바라보는 방향
    private static Quaternion GetFacing(WaveStartArea area, Vector3 position, Quaternion fallback)
    {
        Vector3 target = area.TryGetComponent(out Collider trigger) ? trigger.bounds.center : area.transform.position;
        Vector3 direction = target - position;
        direction.y = 0f;
        return direction.sqrMagnitude > MinFacingDistance * MinFacingDistance ? Quaternion.LookRotation(direction) : fallback;
    }

    // 재시작 위치 바로 위에서 아래로 지면을 찾는다
    private static Vector3 FindGroundPosition(Vector3 position)
    {
        Vector3 origin = position + Vector3.up * GroundProbeHeight;
        int groundMask = (1 << Layers.Ground) | (1 << Layers.Environment);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
            return hit.point;

        return position;
    }
}
