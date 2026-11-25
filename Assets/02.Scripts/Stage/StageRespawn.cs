using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 플레이어가 죽으면 지금 싸우던 스테이지의 입구(StageZone 재시작 위치)에서 되살린다.
// - 웨이브가 시작된 구역을 기억한다. 그 구역을 아직 클리어하지 않았으면 구역을 처음 상태로 되돌린다
//   (필드 적 회수, 웨이브 1부터, 출입구 열림). 플레이어가 다시 들어가면 처음부터 싸운다
// - 그 구역을 이미 클리어했으면(다음 구역으로 가는 길에서 죽었으면) 되돌리지 않고 그 구역 입구에서 되살린다
// - 아직 어느 구역에도 들어가지 않았으면 게임을 시작한 위치에서 되살린다
// 사망 화면(UI_DeathScreen)이 있으면 그것을 띄우고, 플레이어가 키를 눌러 화면이 불타 가려졌을 때 되살린다. 없으면 바로 되살린다.
// 되살리기(체력·상태·애니메이션 초기화)는 PlayerController.Revive가 한다.
// 이어하기로 시작하면 StageProgress가 저장된 정화 구역을 RestoreCleared로 넣고, 마지막 구역 입구로 플레이어를 옮긴다(PlaceAtEntrance).
// 씬에 하나만 둔다.
public class StageRespawn : MonoBehaviour
{
    // 재시작 위치 위에서 바닥을 찾기 시작하는 높이 (m). 재시작 위치가 지면보다 낮게 놓여 있어도 지면 위에 세운다
    private const float GroundProbeHeight = 20f;

    // 바닥을 찾는 최대 거리 (m)
    private const float GroundProbeDistance = 60f;

    // 죽은 플레이어. 비어 있으면 씬에서 찾는다
    [SerializeField] private PlayerHealth _playerHealth;

    // 죽고 나서 되살릴 때까지 기다리는 시간 (초). 사망 애니메이션을 보여 주는 시간이다
    [SerializeField] private float _restartDelay = 3f;

    // 사망 화면. 비어 있으면 씬에서 찾는다. 씬에도 없으면 사망 화면 없이 되살린다
    [SerializeField] private UI_DeathScreen _deathScreen;

    private readonly HashSet<WaveStartArea> _clearedAreas = new HashSet<WaveStartArea>();
    private PlayerController _playerController;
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
            _playerController = _playerHealth.GetComponent<PlayerController>();

        if (_deathScreen == null)
            _deathScreen = FindAnyObjectByType<UI_DeathScreen>();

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

    // 이어하기: 저장에서 정화한 구역을 넣는다. 마지막에 넣은 구역이 지금 구역이 되어, 죽으면 그 구역 입구에서 되살아난다
    public void RestoreCleared(WaveStartArea area)
    {
        if (area == null)
            return;

        _clearedAreas.Add(area);
        _currentArea = area;
    }

    // 플레이어를 구역 입구(재시작 위치, 지면 위)로 옮긴다. 살아 있는 상태 그대로 옮기기만 한다
    public void PlaceAtEntrance(WaveStartArea area)
    {
        if (area == null || area.Zone == null || _playerHealth == null)
            return;

        PlayerMovement movement = _playerHealth.GetComponent<PlayerMovement>();
        if (movement == null)
            return;

        Transform point = area.Zone.SpawnPoint;
        movement.Teleport(FindGroundPosition(point.position), point.rotation);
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

        if (!_clearedAreas.Contains(_currentArea))
        {
            _currentArea.ResetArea();
            _currentArea.Zone.OpenGates();
        }

        Transform point = _currentArea.Zone.SpawnPoint;
        _playerController.Revive(FindGroundPosition(point.position), point.rotation);
    }

    // 재시작 위치 바로 위에서 아래로 지면을 찾는다. 못 찾으면 재시작 위치를 그대로 쓴다
    private static Vector3 FindGroundPosition(Vector3 position)
    {
        Vector3 origin = position + Vector3.up * GroundProbeHeight;
        int groundMask = (1 << Layers.Ground) | (1 << Layers.Environment);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, GroundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
            return hit.point;

        return position;
    }
}
