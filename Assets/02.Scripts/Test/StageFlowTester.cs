using UnityEngine;
using UnityEngine.InputSystem;

// 스테이지 흐름 위치 테스트용. 실제 게임 씬에는 넣지 않는다.
// - 9: 마지막으로 웨이브가 시작된 구역의 재시작 위치(StageZone 스폰 지점)로 플레이어를 옮긴다
// - 0: 웨이브 시작 영역을 모두 되돌리고(필드 잡몹 회수) 출입구를 열어 다시 시험할 수 있게 한다
// 필드 잡몹을 한 번에 처치하려면 플레이 중 BattleZone 컴포넌트 메뉴의 Kill All Field Mobs를 쓴다.
public class StageFlowTester : MonoBehaviour
{
    [SerializeField] private Transform _player;

    [SerializeField] private WaveStartArea[] _waveStartAreas;

    private CharacterController _playerController;
    private StageZone _lastZone;

    private void Awake()
    {
        if (_player != null)
            _playerController = _player.GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        foreach (WaveStartArea area in _waveStartAreas)
            area.WaveStartRequested += HandleWaveStartRequested;
    }

    private void OnDisable()
    {
        foreach (WaveStartArea area in _waveStartAreas)
            area.WaveStartRequested -= HandleWaveStartRequested;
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
        Debug.Log($"[StageFlowTester] 웨이브 시작: {area.Zone.name}", area);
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

        Debug.Log("[StageFlowTester] 웨이브 시작 영역을 되돌리고 출입구를 열었습니다.");
    }
}
