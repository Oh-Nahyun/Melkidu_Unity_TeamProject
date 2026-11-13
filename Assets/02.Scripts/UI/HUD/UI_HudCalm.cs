using UnityEngine;

// 스테이지 클리어 때 HUD가 잠깐 잿빛으로 식는 연출. 값은 Timeline(TL_StageClear)이 움직인다.
// 잿빛: HUD 셰이더 3종이 읽는 전역값 _HudDesaturate. 투명도: HUD 캔버스의 CanvasGroup 알파(지금 연출은 1로 유지).
// 웨이브 표시: 클리어·보스 등장 때 StageClearSequence가 BurnOutWave()를 불러 불태워 없앤다.
public class UI_HudCalm : MonoBehaviour
{
    private static readonly int HudDesaturateId = Shader.PropertyToID("_HudDesaturate");

    [SerializeField]
    private Canvas _hudCanvas;

    [Range(0f, 1f)]
    [SerializeField]
    private float _alpha = 1f;

    [Range(0f, 1f)]
    [SerializeField]
    private float _desaturate;

    private CanvasGroup _canvasGroup;
    private UI_WaveIndicator _waveIndicator;

    private void Awake()
    {
        if (_hudCanvas == null)
            return;

        _waveIndicator = _hudCanvas.GetComponentInChildren<UI_WaveIndicator>(true);

        // HUD 프리팹은 그대로 두고, 실행 중에만 CanvasGroup을 붙인다
        _canvasGroup = _hudCanvas.GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
            _canvasGroup = _hudCanvas.gameObject.AddComponent<CanvasGroup>();
    }

    private void LateUpdate()
    {
        if (_canvasGroup != null)
            _canvasGroup.alpha = _alpha;

        Shader.SetGlobalFloat(HudDesaturateId, _desaturate);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(HudDesaturateId, 0f);
        if (_canvasGroup != null)
            _canvasGroup.alpha = 1f;
    }

    // 스테이지 클리어·보스 등장: 웨이브 표시를 불태워 없앤다
    public void BurnOutWave()
    {
        if (_waveIndicator != null)
            _waveIndicator.BurnOut();
    }

    // 다음 스테이지 시작: 없앤 웨이브 표시를 다시 보이게 한다
    public void RestoreWave()
    {
        if (_waveIndicator != null)
            _waveIndicator.Restore();
    }
}
