using UnityEngine;

// 웨이브 표시는 시작할 때 숨겨 두고, 웨이브 시작 영역(WaveStartArea)에 닿으면 첫 웨이브로 나타낸다.
// 다음 웨이브로 넘어가는 시점은 웨이브 스포너가 정하므로, 스포너가 생기면 ShowWave를 부른다.
public class UI_WaveHudBinder : MonoBehaviour
{
    [SerializeField]
    private UI_WaveIndicator _waveIndicator;

    [SerializeField]
    private WaveStartArea[] _waveStartAreas;

    [Tooltip("구역 하나의 웨이브 수 (기획: 스테이지마다 2)")]
    [SerializeField, Min(1)]
    private int _waveCount = 2;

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

    // 웨이브가 시작되기 전에는 점도, 웨이브 숫자도 보이지 않게 한다
    private void Start()
    {
        if (_waveIndicator != null)
            _waveIndicator.Hide();
    }

    // index: 지금 웨이브(0부터)
    public void ShowWave(int index)
    {
        if (_waveIndicator != null)
            _waveIndicator.SetWave(index, _waveCount);
    }

    private void HandleWaveStartRequested(WaveStartArea area)
    {
        ShowWave(0);
    }
}
