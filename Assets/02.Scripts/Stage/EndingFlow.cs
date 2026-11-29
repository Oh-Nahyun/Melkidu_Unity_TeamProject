using System.Collections;
using UnityEngine;

// 게임 클리어 흐름. 마지막 보스 구역의 보스를 처치하면, 클리어 연출(StageClearSequence)을 보여 줄 시간만큼 기다렸다가 엔딩 화면을 띄운다.
// 보스를 처치한 순간 플레이 기록(PlayRecord)을 멈추고, 엔딩 화면에 그 기록을 넘긴다.
// 엔딩 화면에서 아무 키를 누르면 엔딩 크레딧을 연출 매니저(CinematicManager)에 맡기고(EndingCreditsCinematic),
// 크레딧이 끝나면 크레딧이 로딩 씬을 거쳐 타이틀 씬을 불러온다. 크레딧이 비어 있으면 바로 타이틀 씬을 불러온다(SceneLoader).
// 보스 처치는 BattleZone.OnBossDefeated를 구독만 해서 받는다(BattleZone 코드는 수정하지 않는다).
// 씬에 하나만 둔다.
public class EndingFlow : MonoBehaviour
{
    // 마지막 보스 구역. 비어 있으면 씬의 모든 구역을 지켜보고, 어느 구역이든 보스를 처치하면 클리어로 본다(지금은 보스가 하나뿐이다)
    [SerializeField] private BattleZone _finalZone;

    // 엔딩 화면. 비어 있으면 씬에서 찾는다
    [SerializeField] private UI_EndingScreen _endingScreen;

    // 플레이 기록. 비어 있으면 씬에서 찾는다. 씬에도 없으면 기록을 0으로 보여 준다
    [SerializeField] private PlayRecord _playRecord;

    // 보스를 처치하고 엔딩 화면을 띄울 때까지 기다리는 시간 (초, 실제 시간). 보스 쓰러짐과 클리어 연출을 보여 주는 시간이다
    [SerializeField] private float _showDelay = 5f;

    // 돌아갈 타이틀 씬 이름. Build Profiles의 씬 목록에 들어 있어야 불러올 수 있다.
    // 지금은 테스트용으로 Test_Title을 넣어 두었다. 정식 타이틀 씬이 정해지면 그 씬 이름으로 바꾼다(HUD_EndingScreen 프리팹의 인스펙터 값도 함께)
    [SerializeField] private string _titleSceneName = "Test_Title";

    // 엔딩 화면 다음에 띄울 엔딩 크레딧 프리팹(HUD_EndingCredits). 비어 있으면 엔딩 화면에서 바로 타이틀로 돌아간다
    [SerializeField] private GameObject _creditsPrefab;

    // 엔딩 크레딧 캔버스의 정렬 순서. 엔딩 화면(110)보다 위에 그린다
    [SerializeField] private int _creditsSortingOrder = 120;

    private BattleZone[] _watchedZones;
    private Coroutine _showRoutine;
    private PlayResult _result;
    private bool _isCleared;
    private bool _hasRequestedCredits;

    private void Awake()
    {
        if (_endingScreen == null)
            _endingScreen = FindAnyObjectByType<UI_EndingScreen>();

        if (_playRecord == null)
            _playRecord = FindAnyObjectByType<PlayRecord>();

        _watchedZones = _finalZone != null
            ? new[] { _finalZone }
            : FindObjectsByType<BattleZone>(FindObjectsSortMode.None);
    }

    private void OnEnable()
    {
        foreach (BattleZone zone in _watchedZones)
            zone.OnBossDefeated += HandleBossDefeated;

        if (_endingScreen != null)
            _endingScreen.ReturnRequested += HandleReturnRequested;
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _watchedZones)
        {
            if (zone != null)
                zone.OnBossDefeated -= HandleBossDefeated;
        }

        if (_endingScreen != null)
            _endingScreen.ReturnRequested -= HandleReturnRequested;

        if (_showRoutine != null)
        {
            StopCoroutine(_showRoutine);
            _showRoutine = null;
        }
    }

    [ContextMenu("테스트: 보스 처치로 클리어")]
    private void ClearForTest()
    {
        if (Application.isPlaying)
            HandleBossDefeated(null);
    }

    private void HandleBossDefeated(GameObject boss)
    {
        if (_isCleared || _endingScreen == null)
            return;

        _isCleared = true;
        _result = _playRecord != null ? _playRecord.Finish() : default;
        _showRoutine = StartCoroutine(ShowAfterDelay());
    }

    private IEnumerator ShowAfterDelay()
    {
        yield return new WaitForSecondsRealtime(_showDelay);

        _showRoutine = null;
        _endingScreen.Show(_result);
    }

    // 엔딩 화면이 다 타면 엔딩 크레딧을 연출 매니저에 맡긴다. 매니저가 없으면 바로 띄운다
    private void HandleReturnRequested()
    {
        if (_creditsPrefab == null)
        {
            ReturnToTitle();
            return;
        }

        if (_hasRequestedCredits)
            return;

        _hasRequestedCredits = true;
        var credits = new EndingCreditsCinematic(_creditsPrefab, _creditsSortingOrder);

        if (CinematicManager.Instance != null)
            CinematicManager.Instance.Request(credits);
        else
            credits.Play(null);
    }

    private void ReturnToTitle()
    {
        if (!Application.CanStreamedLevelBeLoaded(_titleSceneName))
        {
            Debug.LogWarning($"[EndingFlow] '{_titleSceneName}' 씬을 불러올 수 없습니다. Build Profiles의 씬 목록에 넣어 주세요.");
            return;
        }

        // 클리어 연출이 바꾼 게임 속도를 되돌리고 불러온다
        Time.timeScale = 1f;
        SceneLoader.Load(_titleSceneName);
    }
}
