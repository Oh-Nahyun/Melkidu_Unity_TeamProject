using UnityEngine;

// 웨이브 표시는 시작할 때 숨겨 두고, BattleZone(잡몹 담당)의 웨이브가 시작될 때마다 그 웨이브로 넘긴다.
public class UI_WaveHudBinder : MonoBehaviour
{
    [SerializeField]
    private UI_WaveIndicator _waveIndicator;

    [SerializeField]
    private BattleZone[] _battleZones;

    private void OnEnable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnWaveStarted += HandleWaveStarted;
            zone.OnWaveCleared += HandleWaveCleared;
            zone.OnZoneReset += HandleZoneReset;
        }
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnWaveStarted -= HandleWaveStarted;
            zone.OnWaveCleared -= HandleWaveCleared;
            zone.OnZoneReset -= HandleZoneReset;
        }
    }

    // 웨이브가 시작되기 전에는 점도, 웨이브 숫자도 보이지 않게 한다
    private void Start()
    {
        HideIndicator();
    }

    // waveNumber: 지금 웨이브(1부터), waveCount: 전체 웨이브 수
    private void HandleWaveStarted(int waveNumber, int waveCount)
    {
        if (_waveIndicator != null)
            _waveIndicator.SetWave(waveNumber - 1, waveCount);
    }

    private void HandleWaveCleared(int clearedNumber)
    {
        if (_waveIndicator != null)
            _waveIndicator.BurnDownCurrent();
    }

    private void HandleZoneReset()
    {
        HideIndicator();
    }

    private void HideIndicator()
    {
        if (_waveIndicator != null)
            _waveIndicator.Hide();
    }
}
