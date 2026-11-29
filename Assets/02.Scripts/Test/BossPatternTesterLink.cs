using UnityEngine;

// 보스 패턴 테스트(BossPatternTester)를 보스가 나타난 뒤에 켠다 (보스가 구역에서 생성되는 씬용 테스트)
public class BossPatternTesterLink : MonoBehaviour
{
    [SerializeField] private BossPatternTester _tester;

    private BattleZone[] _zones;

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
        if (_tester != null)
            _tester.enabled = true;
    }
}
