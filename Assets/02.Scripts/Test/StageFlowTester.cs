using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// 스테이지 흐름·웨이브 진행 테스트용. 실제 게임 씬에는 넣지 않는다. (키는 플레이 중 Game 뷰를 클릭한 뒤 누른다)
// - 5: 플레이어를 바로 죽인다 (죽으면 스테이지 입구에서 다시 시작하는지 확인용)
// - 6: 아직 시작하지 않은 다음 웨이브 시작 영역 안으로 플레이어를 옮겨 웨이브를 시작한다
// - 7: 필드의 적(잡몹·엘리트·보스)을 한 번에 처치한다. 웨이브마다 보충분이 있어 몇 번 누르면 웨이브가 끝난다
// - 8: 자동 처치를 켜고 끈다. 켜 두면 진행 중인 구역이 클리어될 때까지 일정 간격으로 적을 처치한다(웨이브 사이 휴식은 기다린다)
// - 9: 마지막으로 웨이브가 시작된 구역의 재시작 위치(StageZone 스폰 지점)로 플레이어를 옮긴다
// - 0: 웨이브 시작 영역을 모두 되돌리고(필드 잡몹 회수) 출입구를 열어 다시 시험할 수 있게 한다
public class StageFlowTester : MonoBehaviour
{
    // 한 번에 확실히 죽이는 피해량. 어떤 체력이든 한 번에 0이 된다
    private const float KillDamage = 1000000f;

    // 웨이브 시작 영역 안으로 옮길 때 바닥 위로 띄우는 높이 (m). 떨어지면서 바닥에 선다
    private const float TeleportHeight = 1f;

    private const float GuideMargin = 10f;
    private const float GuideWidth = 340f;
    private const float GuideLineHeight = 20f;

    [SerializeField] private Transform _player;

    [Tooltip("6 키로 들어갈 순서대로 넣는다")]
    [SerializeField] private WaveStartArea[] _waveStartAreas;

    [Tooltip("자동 처치가 켜져 있을 때 적을 처치하는 간격 (초). 소환 중인 적은 피해를 받지 않으므로 다음 간격에 다시 처치한다")]
    [SerializeField, Min(0.1f)] private float _autoKillInterval = 0.5f;

    [Tooltip("화면 왼쪽 위에 키 안내를 보여 준다")]
    [SerializeField] private bool _showKeyGuide = true;

    private CharacterController _playerController;
    private PlayerHealth _playerHealth;
    private WaveStartArea _lastArea;
    private Coroutine _autoKillRoutine;

    private void Awake()
    {
        if (_player != null)
        {
            _playerController = _player.GetComponent<CharacterController>();
            _playerHealth = _player.GetComponent<PlayerHealth>();
        }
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

        StopAutoKill();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.digit5Key.wasPressedThisFrame)
            KillPlayer();

        if (keyboard.digit6Key.wasPressedThisFrame)
            MovePlayerToNextWaveStart();

        if (keyboard.digit7Key.wasPressedThisFrame)
            Debug.Log($"[StageFlowTester] 적 {KillAllEnemies()}마리 처치");

        if (keyboard.digit8Key.wasPressedThisFrame)
            ToggleAutoKill();

        if (keyboard.digit9Key.wasPressedThisFrame)
            MovePlayerToRestartPoint();

        if (keyboard.digit0Key.wasPressedThisFrame)
            ResetAreas();
    }

    private void HandleWaveStartRequested(WaveStartArea area)
    {
        _lastArea = area;
        Debug.Log($"[StageFlowTester] 웨이브 시작: {area.Zone.name}", area);
    }

    // 목록 순서대로 아직 시작하지 않은 첫 영역의 가운데로 옮긴다. 영역 트리거에 닿으면서 웨이브가 시작된다
    private void MovePlayerToNextWaveStart()
    {
        foreach (WaveStartArea area in _waveStartAreas)
        {
            if (area.HasStarted)
                continue;

            Bounds bounds = area.GetComponent<Collider>().bounds;
            var position = new Vector3(bounds.center.x, area.transform.position.y + TeleportHeight, bounds.center.z);
            TeleportPlayer(position, _player.rotation);
            Debug.Log($"[StageFlowTester] {area.Zone.name} 웨이브 시작 영역으로 이동", area);
            return;
        }

        Debug.Log("[StageFlowTester] 모든 웨이브 시작 영역이 이미 시작됐습니다. 0으로 되돌린 뒤 다시 시험하세요.");
    }

    // 잡몹은 체력을 직접 0으로 만든다(소환 중에는 피해를 받지 않기 때문). 엘리트·보스는 큰 피해를 준다
    // 키를 누를 때만 씬을 찾으므로 매 프레임 비용은 없다
    private static int KillAllEnemies()
    {
        int killed = 0;
        foreach (NormalMonster monster in FindObjectsByType<NormalMonster>(FindObjectsSortMode.None))
        {
            if (monster.IsDead)
                continue;

            monster.DecreaseHealth(monster.Health);
            killed++;
        }

        foreach (EliteRig elite in FindObjectsByType<EliteRig>(FindObjectsSortMode.None))
        {
            if (elite.IsDead || elite.Damageable == null)
                continue;

            elite.Damageable.TakeDamage(CreateKillDamage(elite.transform.position));
            killed++;
        }

        foreach (BossHealth boss in FindObjectsByType<BossHealth>(FindObjectsSortMode.None))
        {
            if (boss.IsDead)
                continue;

            boss.TakeDamage(CreateKillDamage(boss.transform.position));
            killed++;
        }

        return killed;
    }

    // 무적 중이면 피해를 받지 않으므로, 막 맞은 직후라면 다시 누른다
    private void KillPlayer()
    {
        if (_playerHealth == null || _playerHealth.IsDead)
            return;

        _playerHealth.TakeDamage(CreateKillDamage(_player.position));
        Debug.Log("[StageFlowTester] 플레이어 처치");
    }

    private static DamageInfo CreateKillDamage(Vector3 position)
    {
        return new DamageInfo(KillDamage, position, Vector3.forward, true, true);
    }

    private void ToggleAutoKill()
    {
        if (_autoKillRoutine != null)
        {
            StopAutoKill();
            Debug.Log("[StageFlowTester] 자동 처치 끔");
            return;
        }

        BattleZone zone = _lastArea != null ? _lastArea.GetComponent<BattleZone>() : null;
        if (zone == null || !zone.IsInProgress)
        {
            Debug.Log("[StageFlowTester] 진행 중인 웨이브가 없습니다. 6으로 웨이브를 먼저 시작하세요.");
            return;
        }

        _autoKillRoutine = StartCoroutine(AutoKill(zone));
        Debug.Log($"[StageFlowTester] 자동 처치 켬: {_lastArea.Zone.name}");
    }

    private IEnumerator AutoKill(BattleZone zone)
    {
        var wait = new WaitForSeconds(_autoKillInterval);
        while (zone.IsInProgress)
        {
            KillAllEnemies();
            yield return wait;
        }

        _autoKillRoutine = null;
        Debug.Log("[StageFlowTester] 구역 클리어, 자동 처치 끝");
    }

    private void StopAutoKill()
    {
        if (_autoKillRoutine == null)
            return;

        StopCoroutine(_autoKillRoutine);
        _autoKillRoutine = null;
    }

    private void MovePlayerToRestartPoint()
    {
        StageZone zone = _lastArea != null ? _lastArea.Zone : null;
        if (zone == null && _waveStartAreas.Length > 0)
            zone = _waveStartAreas[0].Zone;

        if (zone == null)
            return;

        Transform restartPoint = zone.SpawnPoint;
        TeleportPlayer(restartPoint.position, restartPoint.rotation);
        Debug.Log($"[StageFlowTester] {zone.name} 재시작 위치로 이동", zone);
    }

    // 캐릭터 컨트롤러가 켜져 있으면 위치를 바꿔도 되돌아가므로, 잠깐 끄고 옮긴다
    private void TeleportPlayer(Vector3 position, Quaternion rotation)
    {
        if (_player == null)
            return;

        if (_playerController != null)
            _playerController.enabled = false;

        _player.SetPositionAndRotation(position, rotation);

        if (_playerController != null)
            _playerController.enabled = true;
    }

    private void ResetAreas()
    {
        StopAutoKill();
        foreach (WaveStartArea area in _waveStartAreas)
        {
            area.ResetArea();
            if (area.Zone != null)
                area.Zone.OpenGates();
        }

        _lastArea = null;
        Debug.Log("[StageFlowTester] 웨이브 시작 영역을 되돌리고 출입구를 열었습니다.");
    }

    private void OnGUI()
    {
        if (!_showKeyGuide)
            return;

        string autoKill = _autoKillRoutine != null ? "켜짐" : "꺼짐";
        string[] lines =
        {
            "[테스트] 5 플레이어 처치 / 6 다음 웨이브 시작 / 7 적 모두 처치",
            $"8 자동 처치 ({autoKill}) / 9 재시작 위치 / 0 초기화"
        };

        for (int i = 0; i < lines.Length; i++)
            GUI.Label(new Rect(GuideMargin, GuideMargin + i * GuideLineHeight, GuideWidth, GuideLineHeight), lines[i]);
    }
}
