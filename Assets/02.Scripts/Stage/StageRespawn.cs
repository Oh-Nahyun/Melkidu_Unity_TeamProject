using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 플레이어가 죽으면 지금 싸우던 스테이지의 입구(StageZone 재시작 위치)에서 다시 시작한다.
// - 웨이브가 시작된 구역을 체크포인트로 기억한다. 아직 어느 구역도 시작하지 않았으면 씬 처음부터 다시 한다
// - 죽고 나서 잠시(사망 연출) 기다린 뒤 씬을 다시 불러온다. 몹·웨이브·플레이어 상태가 모두 처음으로 돌아간다
// - 다시 불러온 뒤에는 이미 클리어한 구역을 끝난 상태로 두고(출입구 열림, 다시 닿아도 웨이브 없음) 체크포인트 구역 입구로 플레이어를 옮긴다
// 씬에 하나만 둔다.
public class StageRespawn : MonoBehaviour
{
    // 재시작 위치 위에서 바닥을 찾기 시작하는 높이 (m). 재시작 위치가 지면보다 낮게 놓여 있어도 지면 위에 세운다
    private const float GroundProbeHeight = 20f;

    // 바닥을 찾는 최대 거리 (m)
    private const float GroundProbeDistance = 60f;

    // 죽은 플레이어. 비어 있으면 씬에서 찾는다
    [SerializeField] private PlayerHealth _playerHealth;

    // 죽고 나서 다시 시작할 때까지 기다리는 시간 (초). 사망 애니메이션을 보여 주는 시간이다
    [SerializeField] private float _restartDelay = 3f;

    // 다시 시작해도 남겨 둘 진행 상황. 씬을 다시 불러와도 유지되도록 static으로 둔다
    private static string _savedSceneName;
    private static StageZoneId? _checkpointZoneId;
    private static readonly HashSet<StageZoneId> ClearedZoneIds = new HashSet<StageZoneId>();

    private WaveStartArea[] _waveStartAreas;
    private CharacterController _playerController;
    private Coroutine _restartRoutine;

    // 에디터에서 도메인 리로드 없이 플레이를 다시 시작해도 지난 진행 상황이 남지 않게 지운다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSavedProgress()
    {
        _savedSceneName = null;
        _checkpointZoneId = null;
        ClearedZoneIds.Clear();
    }

    private void Awake()
    {
        if (_playerHealth == null)
            _playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (_playerHealth != null)
            _playerController = _playerHealth.GetComponent<CharacterController>();

        _waveStartAreas = FindObjectsByType<WaveStartArea>(FindObjectsSortMode.None);

        // 다른 씬에서 남은 진행 상황은 쓰지 않는다
        if (_savedSceneName != SceneManager.GetActiveScene().name)
            ClearSavedProgress();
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

    private void Start()
    {
        RestoreProgress();
    }

    private void HandleWaveStartRequested(WaveStartArea area)
    {
        if (area.Zone == null)
            return;

        _savedSceneName = SceneManager.GetActiveScene().name;
        _checkpointZoneId = area.Zone.ZoneId;
    }

    private void HandleZoneCleared(WaveStartArea area)
    {
        if (area.Zone == null)
            return;

        _savedSceneName = SceneManager.GetActiveScene().name;
        ClearedZoneIds.Add(area.Zone.ZoneId);
    }

    private void HandlePlayerDied()
    {
        if (_restartRoutine != null)
            return;

        _restartRoutine = StartCoroutine(RestartAfterDelay());
    }

    private IEnumerator RestartAfterDelay()
    {
        yield return new WaitForSeconds(_restartDelay);

        _restartRoutine = null;
        ReloadActiveScene();
    }

    // 지금 씬을 다시 불러온다. 에디터에서는 빌드 목록에 없는 테스트 씬도 불러올 수 있게 경로로 불러온다
    private static void ReloadActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.buildIndex);
#endif
    }

    // 클리어한 구역을 끝난 상태로 돌리고, 체크포인트 구역 입구로 플레이어를 옮긴다
    private void RestoreProgress()
    {
        if (_checkpointZoneId == null)
            return;

        StageZone checkpointZone = null;
        foreach (WaveStartArea area in _waveStartAreas)
        {
            if (area.Zone == null)
                continue;

            if (ClearedZoneIds.Contains(area.Zone.ZoneId))
                area.MarkCleared();

            if (area.Zone.ZoneId == _checkpointZoneId)
                checkpointZone = area.Zone;
        }

        if (checkpointZone != null)
            TeleportPlayer(checkpointZone.SpawnPoint);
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

    // 캐릭터 컨트롤러가 켜져 있으면 위치를 바꿔도 되돌아가므로, 잠깐 끄고 옮긴다
    private void TeleportPlayer(Transform point)
    {
        if (_playerHealth == null)
            return;

        if (_playerController != null)
            _playerController.enabled = false;

        _playerHealth.transform.SetPositionAndRotation(FindGroundPosition(point.position), point.rotation);

        if (_playerController != null)
            _playerController.enabled = true;
    }
}
