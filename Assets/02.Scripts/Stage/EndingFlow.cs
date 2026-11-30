using System.Collections;
using UnityEngine;

// 게임 클리어 흐름
public class EndingFlow : MonoBehaviour
{
    // 마지막 보스 구역
    [SerializeField] private BattleZone _finalZone;

    // 엔딩 화면
    [SerializeField] private UI_EndingScreen _endingScreen;

    // 플레이 기록
    [SerializeField] private PlayRecord _playRecord;

    // 보스를 처치하고 엔딩 화면을 띄울 때까지 기다리는 시간 (초, 실제 시간)
    [SerializeField] private float _showDelay = 5f;

    // 돌아갈 타이틀 씬 이름
    [SerializeField] private string _titleSceneName = "Test_Title";

    // 엔딩 화면 다음에 띄울 엔딩 크레딧 프리팹(HUD_EndingCredits). 비어 있으면 엔딩 화면에서 바로 타이틀로 돌아간다
    [SerializeField] private GameObject _creditsPrefab;

    // 엔딩 크레딧 캔버스의 정렬 순서. 엔딩 화면(110)보다 위에 그린다
    [SerializeField] private int _creditsSortingOrder = 120;

    // 엔딩 크레딧이 나올 때 트는 음악
    [SerializeField] private SoundCue _creditsMusic;

    // 엔딩 크레딧 음악으로 바뀌는 시간 (초)
    [SerializeField] private float _creditsMusicFadeTime = 1.5f;

    // 엔딩 크레딧 음악 타이밍 (초). +면 크레딧 시작보다 그만큼 늦게 틀고, -면 곡 앞부분을 그만큼 건너뛰고 튼다
    [SerializeField] private float _creditsMusicOffset;

    private BattleZone[] _watchedZones;
    private Coroutine _showRoutine;
    private Coroutine _creditsMusicRoutine;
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

        if (_creditsMusicRoutine != null)
        {
            StopCoroutine(_creditsMusicRoutine);
            _creditsMusicRoutine = null;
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
        PlayCreditsMusic();
        var credits = new EndingCreditsCinematic(_creditsPrefab, _creditsSortingOrder);

        if (CinematicManager.Instance != null)
            CinematicManager.Instance.Request(credits);
        else
            credits.Play(null);
    }

    // 타이밍이 +면 그만큼 기다렸다 틀고, -면 곡 앞부분을 건너뛰고 바로 튼다
    private void PlayCreditsMusic()
    {
        if (_creditsMusicOffset > 0f)
        {
            _creditsMusicRoutine = StartCoroutine(PlayCreditsMusicAfterDelay());
            return;
        }

        UiSound.PlayMusicFrom(_creditsMusic, _creditsMusicFadeTime, -_creditsMusicOffset);
    }

    private IEnumerator PlayCreditsMusicAfterDelay()
    {
        yield return new WaitForSecondsRealtime(_creditsMusicOffset);

        _creditsMusicRoutine = null;
        UiSound.PlayMusic(_creditsMusic, _creditsMusicFadeTime);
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
