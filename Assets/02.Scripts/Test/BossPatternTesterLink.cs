using UnityEngine;

// 보스 패턴 테스트(BossPatternTester)를 보스가 나타난 뒤에 켠다 (보스가 구역에서 생성되는 씬용 테스트).
// 플레이어가 죽어 구역이 다시 시작되면 보스가 새로 생성되므로, 테스트를 새로 붙여 새 보스에 연결한다
public class BossPatternTesterLink : MonoBehaviour
{
    [SerializeField] private BossPatternTester _tester;

    private BattleZone[] _zones;
    private bool _hasLinkedBoss;

    private void Awake()
    {
        if (_tester == null)
            _tester = GetComponent<BossPatternTester>();

        if (_tester != null && FindAnyObjectByType<BossController>() == null)
            _tester.enabled = false;

        _zones = FindObjectsByType<BattleZone>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (BattleZone zone in _zones)
            zone.OnBossAppeared += HandleBossAppeared;
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _zones)
            zone.OnBossAppeared -= HandleBossAppeared;
    }

    private void HandleBossAppeared(GameObject boss)
    {
        if (_tester == null)
            return;

        // 테스트는 시작할 때 한 번만 보스를 찾으므로, 두 번째 보스부터는 새로 붙여 다시 찾게 한다
        if (_hasLinkedBoss)
        {
            Destroy(_tester);
            _tester = gameObject.AddComponent<BossPatternTester>();
        }

        _tester.enabled = true;
        _hasLinkedBoss = true;
    }
}
