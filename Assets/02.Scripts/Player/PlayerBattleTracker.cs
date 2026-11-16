using UnityEngine;

[RequireComponent(typeof(PlayerStamina))]
public class PlayerBattleTracker : MonoBehaviour
{
    [Header("테스트 설정값")]
    [SerializeField] private bool _isAlwaysInBattle;

    private PlayerStamina _playerStamina;
    private BattleZone[] _battleZones;

    private void Awake()
    {
        _playerStamina = GetComponent<PlayerStamina>();
        _battleZones = FindObjectsByType<BattleZone>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (BattleZone battleZone in _battleZones)
        {
            battleZone.OnWaveStarted += OnWaveStarted;
            battleZone.OnWaveCleared += OnWaveCleared;
            battleZone.OnBossAppeared += OnBossAppeared;
            battleZone.OnBossDefeated += OnBossDefeated;
            battleZone.OnZoneReset += OnZoneReset;
        }

        SetInBattle(false);
    }

    private void OnDisable()
    {
        foreach (BattleZone battleZone in _battleZones)
        {
            if (battleZone == null) continue;

            battleZone.OnWaveStarted -= OnWaveStarted;
            battleZone.OnWaveCleared -= OnWaveCleared;
            battleZone.OnBossAppeared -= OnBossAppeared;
            battleZone.OnBossDefeated -= OnBossDefeated;
            battleZone.OnZoneReset -= OnZoneReset;
        }
    }

    private void OnWaveStarted(int waveNumber, int waveCount)
    {
        SetInBattle(true);
    }

    private void OnWaveCleared(int waveNumber)
    {
        SetInBattle(false);
    }

    private void OnBossAppeared(GameObject boss)
    {
        SetInBattle(true);
    }

    private void OnBossDefeated(GameObject boss)
    {
        SetInBattle(false);
    }

    private void OnZoneReset()
    {
        SetInBattle(false);
    }

    private void SetInBattle(bool isInBattle)
    {
        _playerStamina.SetInBattle(_isAlwaysInBattle || isInBattle);
    }
}
