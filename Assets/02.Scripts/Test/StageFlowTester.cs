using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 스테이지 흐름 위치 테스트용. 실제 게임 씬에는 넣지 않는다.
// - 웨이브 시작 영역에 닿으면 첫 무리가 나올 등장 지점을 기둥으로 표시하고 로그를 남긴다
//   (Game 뷰에서 보려면 Game 뷰 위쪽의 Gizmos를 켠다)
// - 9: 마지막으로 웨이브가 시작된 구역의 재시작 위치(StageZone 스폰 지점)로 플레이어를 옮긴다
// - 0: 웨이브 시작 영역을 모두 되돌리고 출입구를 열어 다시 시험할 수 있게 한다
// - 엘리트: 시작할 때 꺼 두었다가 _eliteZone(스테이지 2)에 들어서면 나타나고 엘리트 바를 연결한다
//   (엘리트 스포너가 생기기 전까지 쓰는 임시 등장)
public class StageFlowTester : MonoBehaviour
{
    [SerializeField] private Transform _player;

    [SerializeField] private WaveStartArea[] _waveStartAreas;

    // 첫 무리를 모아서 내보낼 지점 수 (기획: 한 묶음은 한두 지점)
    [SerializeField, Min(1)] private int _pointsPerGroup = 2;

    [Header("엘리트 (임시 등장)")]
    [SerializeField] private StageZone _eliteZone;

    [SerializeField] private EliteRig _testElite;

    [SerializeField] private UI_EliteBarBinder _eliteBarBinder;

    [Header("표시")]
    [SerializeField] private Color _markerColor = new Color(1f, 0.2f, 0.1f, 0.6f);

    [SerializeField] private float _markerHeight = 12f;

    [SerializeField] private float _markerWidth = 1.5f;

    private readonly List<Transform> _activePoints = new List<Transform>();
    private CharacterController _playerController;
    private StageZone _lastZone;

    private void Awake()
    {
        if (_player != null)
            _playerController = _player.GetComponent<CharacterController>();

        if (_testElite != null)
            _testElite.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        foreach (WaveStartArea area in _waveStartAreas)
            area.WaveStartRequested += HandleWaveStartRequested;

        if (_eliteZone != null)
            _eliteZone.PlayerEntered += HandleEliteZoneEntered;
    }

    private void OnDisable()
    {
        foreach (WaveStartArea area in _waveStartAreas)
            area.WaveStartRequested -= HandleWaveStartRequested;

        if (_eliteZone != null)
            _eliteZone.PlayerEntered -= HandleEliteZoneEntered;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.digit9Key.wasPressedThisFrame)
            MovePlayerToRestartPoint();

        if (keyboard.digit0Key.wasPressedThisFrame)
            ResetAreas();
    }

    private void HandleWaveStartRequested(WaveStartArea area)
    {
        _lastZone = area.Zone;
        if (area.SpawnPoints == null)
        {
            Debug.LogWarning($"[StageFlowTester] {area.name}: 등장 지점이 연결되지 않았습니다.", area);
            return;
        }

        area.SpawnPoints.GetFarthestPoints(_player.position, _pointsPerGroup, _activePoints);

        var names = new List<string>();
        foreach (Transform point in _activePoints)
            names.Add(point.name);

        Debug.Log($"[StageFlowTester] 웨이브 시작: {area.name} → 첫 무리 등장 지점 {string.Join(", ", names)}", area);
    }

    // 엘리트를 켜면 Awake가 바로 돌아 부품이 준비되므로, 켠 직후에 엘리트 바를 연결해도 된다
    private void HandleEliteZoneEntered(StageZone zone)
    {
        if (_testElite == null || _testElite.gameObject.activeSelf)
            return;

        _testElite.gameObject.SetActive(true);
        if (_eliteBarBinder != null)
            _eliteBarBinder.Bind(_testElite);
    }

    // 캐릭터 컨트롤러가 켜져 있으면 위치를 바꿔도 되돌아가므로, 잠깐 끄고 옮긴다
    private void MovePlayerToRestartPoint()
    {
        StageZone zone = _lastZone;
        if (zone == null && _waveStartAreas.Length > 0)
            zone = _waveStartAreas[0].Zone;

        if (zone == null || _player == null)
            return;

        Transform restartPoint = zone.SpawnPoint;
        if (_playerController != null)
            _playerController.enabled = false;

        _player.SetPositionAndRotation(restartPoint.position, restartPoint.rotation);

        if (_playerController != null)
            _playerController.enabled = true;

        Debug.Log($"[StageFlowTester] {zone.name} 재시작 위치로 이동", zone);
    }

    private void ResetAreas()
    {
        foreach (WaveStartArea area in _waveStartAreas)
        {
            area.ResetArea();
            if (area.Zone != null)
                area.Zone.OpenGates();
        }

        _activePoints.Clear();
        Debug.Log("[StageFlowTester] 웨이브 시작 영역을 되돌리고 출입구를 열었습니다.");
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = _markerColor;
        foreach (Transform point in _activePoints)
        {
            if (point == null)
                continue;

            Vector3 center = point.position + Vector3.up * (_markerHeight * 0.5f);
            Gizmos.DrawCube(center, new Vector3(_markerWidth, _markerHeight, _markerWidth));
        }
    }
}
