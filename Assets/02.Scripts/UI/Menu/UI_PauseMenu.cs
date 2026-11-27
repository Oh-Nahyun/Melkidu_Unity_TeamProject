using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 게임 중 일시정지 메뉴. ESC로 열고 닫는다. 메뉴 · 조작법 · 종료 확인은 연출 없이 한 번에 나온다.
// - 계속하기: 메뉴를 닫고 카운트다운(UI_ResumeCountdown, 3초)을 띄운 뒤 게임을 다시 움직인다. 메뉴에서 ESC를 눌러도 같다
//   카운트다운 중에 ESC를 누르면 다시 메뉴로 돌아간다
// - 타이틀로: 확인 창. "타이틀로"면 멈춤을 풀고 로딩 씬을 거쳐(SceneLoader) 타이틀 씬을 불러오고, "계속하기"나 ESC면 메뉴로 돌아간다
// - 조작법: 조작법 화면. ESC · Space · Enter · 마우스 왼쪽 버튼으로 메뉴에 돌아간다
// - 설정: 타이틀과 같은 설정 화면(UI_SettingsPanel, 사운드). 키 입력은 설정 화면이 받고, ESC · "돌아가기"로 닫히면 메뉴로 돌아간다
// - 게임 종료: 종료 확인 창. "확인"이면 게임을 끄고, "계속하기"나 ESC면 메뉴로 돌아간다
// 이어하기 안내: 메뉴 제목 아래에 마지막 저장 지점을, 타이틀로 · 종료 확인 창에 어디부터 이어서 할 수 있는지를 보여 준다 (SaveSystem · SaveInfoText)
// 열려 있는 동안(카운트다운 포함) 게임을 멈추고(GameTimeController.Pause, 소리도 멈춘다), 플레이어 입력(Player 액션 맵)을 끄고,
// 마우스 커서를 보이게 한다. 다시 움직일 때 모두 되돌린다.
// 이럴 때는 열지 않는다: 다른 쪽이 게임을 멈춰 둔 동안(튜토리얼 팝업), 다른 연출이 플레이어 입력을 꺼 둔 동안(보스 · 엘리트 등장),
// 플레이어가 쓰러져 있거나 사망 화면이 재생 중일 때(부활한 뒤 화면이 걷히는 동안 포함), 씬 시작 화면 전환(UI_ScreenCoolIn)이 끝나기 전, _blockingCanvases 가운데 켜진 화면이 있을 때(엔딩 등). 막혔다가 풀린 바로 그 프레임에도 열지 않는다
// (튜토리얼 팝업을 닫은 ESC로 메뉴가 같이 열리지 않게).
public class UI_PauseMenu : MonoBehaviour
{
    private const string PlayerActionMapName = "Player";

    private enum PauseState
    {
        Closed,
        Menu,
        Controls,
        Settings,
        TitleConfirm,
        QuitConfirm,
        Countdown,
        Leaving
    }

    [Header("메뉴")]
    [SerializeField]
    private GameObject _menuPanel;

    [SerializeField]
    private UI_MenuList _menuList;

    [SerializeField]
    private UI_MenuItem _resumeItem;

    [SerializeField]
    private UI_MenuItem _titleItem;

    [SerializeField]
    private UI_MenuItem _controlsItem;

    [SerializeField]
    private UI_MenuItem _settingsItem;

    [SerializeField]
    private UI_MenuItem _quitItem;

    [Tooltip("메뉴 제목 아래 마지막 저장 지점 줄")]
    [SerializeField]
    private Text _lastSave;

    [Header("조작법")]
    [SerializeField]
    private GameObject _controlsPanel;

    [Tooltip("누르면 메뉴로 돌아가는 영역 (조작법 화면 전체)")]
    [SerializeField]
    private UI_PointerTarget _controlsBack;

    [Header("설정")]
    [SerializeField]
    private UI_SettingsPanel _settings;

    [Header("타이틀로 확인")]
    [SerializeField]
    private GameObject _titlePanel;

    [SerializeField]
    private UI_MenuList _titleList;

    [SerializeField]
    private UI_MenuItem _titleCancelItem;

    [SerializeField]
    private UI_MenuItem _titleConfirmItem;

    [SerializeField]
    private Text _titleBody;

    [Header("종료 확인")]
    [SerializeField]
    private GameObject _quitPanel;

    [SerializeField]
    private UI_MenuList _quitList;

    [SerializeField]
    private UI_MenuItem _quitCancelItem;

    [SerializeField]
    private UI_MenuItem _quitConfirmItem;

    [SerializeField]
    private Text _quitBody;

    [Header("계속하기")]
    [SerializeField]
    private UI_ResumeCountdown _countdown;

    [Header("흐름")]
    // "타이틀로"를 고르면 불러올 씬. Build Profiles의 씬 목록에 들어 있어야 한다.
    // 지금은 테스트용으로 Test_Title을 넣어 두었다. 정식 타이틀 씬이 정해지면 그 씬 이름으로 바꾼다(HUD_PauseMenu 프리팹 값도 함께)
    [SerializeField]
    private string _titleSceneName = "Test_Title";

    [Tooltip("이 화면이 켜져 있으면 일시정지를 열지 않는다 (엔딩 화면 등)")]
    [SerializeField]
    private Canvas[] _blockingCanvases;

    [Tooltip("비워 두면 씬에서 찾는다. 쓰러져 있으면 일시정지를 열지 않는다")]
    [SerializeField]
    private PlayerHealth _playerHealth;

    [Tooltip("비워 두면 씬에서 찾는다. 사망 화면이 재생 중이면(부활 뒤 화면이 걷히는 동안 포함) 일시정지를 열지 않는다")]
    [SerializeField]
    private UI_DeathScreen _deathScreen;

    [Tooltip("비워 두면 씬에서 찾는다. 씬 시작 화면 전환(그을린 화면이 식으며 드러남)이 끝나기 전에는 일시정지를 열지 않는다")]
    [SerializeField]
    private UI_ScreenCoolIn _sceneIntro;

    private PauseState _state = PauseState.Closed;
    private InputActionMap _playerActions;
    private bool _disabledPlayerActions;
    private bool _pausedWithTimeScale;
    private bool _isPausing;
    private bool _wasBlocked;
    private int _stateChangedFrame = -1;
    private CursorLockMode _savedLockState;
    private bool _savedCursorVisible;

    public bool IsOpen => _state != PauseState.Closed;

    private void Awake()
    {
        if (_playerHealth == null)
            _playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (_deathScreen == null)
            _deathScreen = FindAnyObjectByType<UI_DeathScreen>(FindObjectsInactive.Include);

        if (_sceneIntro == null)
            _sceneIntro = FindAnyObjectByType<UI_ScreenCoolIn>();

        _playerActions = InputSystem.actions != null ? InputSystem.actions.FindActionMap(PlayerActionMapName) : null;
        ShowOnly(null);
    }

    private void OnEnable()
    {
        if (_menuList != null)
            _menuList.Chosen += HandleMenuChosen;

        if (_titleList != null)
            _titleList.Chosen += HandleTitleChosen;

        if (_quitList != null)
            _quitList.Chosen += HandleQuitChosen;

        if (_controlsBack != null)
            _controlsBack.Clicked += HandleControlsBackClicked;

        if (_settings != null)
            _settings.Closed += HandleSettingsClosed;
    }

    private void OnDisable()
    {
        if (_menuList != null)
            _menuList.Chosen -= HandleMenuChosen;

        if (_titleList != null)
            _titleList.Chosen -= HandleTitleChosen;

        if (_quitList != null)
            _quitList.Chosen -= HandleQuitChosen;

        if (_controlsBack != null)
            _controlsBack.Clicked -= HandleControlsBackClicked;

        if (_settings != null)
            _settings.Closed -= HandleSettingsClosed;

        // 씬이 바뀌거나 꺼지면 멈춤 · 입력 · 커서를 되돌린다
        ReleaseGame(true);
        _state = PauseState.Closed;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        bool isBlocked = IsBlockedByOthers();
        bool wasBlocked = _wasBlocked;
        _wasBlocked = isBlocked;

        if (keyboard == null || Time.frameCount == _stateChangedFrame)
            return;

        switch (_state)
        {
            case PauseState.Closed:
                if (MenuInput.BackPressed(keyboard) && !isBlocked && !wasBlocked)
                {
                    MenuSound.PlayMove();
                    OpenMenu();
                }

                break;
            case PauseState.Menu:
                if (MenuInput.BackPressed(keyboard))
                {
                    MenuSound.PlayCancel();
                    StartCountdown();
                }

                break;
            case PauseState.Controls:
                if (MenuInput.BackPressed(keyboard) || MenuInput.ConfirmPressed(keyboard))
                {
                    MenuSound.PlayCancel();
                    ShowMenu();
                }

                break;
            case PauseState.TitleConfirm:
            case PauseState.QuitConfirm:
            case PauseState.Countdown:
                if (MenuInput.BackPressed(keyboard))
                {
                    MenuSound.PlayCancel();
                    ShowMenu();
                }

                break;
        }
    }

    // ---------------- 화면 ----------------

    private void OpenMenu()
    {
        PauseGame();
        RefreshSaveInfo();
        ShowMenu();
    }

    // 저장 파일은 구역을 정화할 때만 바뀌므로 메뉴를 열 때 한 번 읽는다
    private void RefreshSaveInfo()
    {
        SaveSystem.TryLoad(out SaveData data);
        SetText(_lastSave, SaveInfoText.LastSaveLine(data));
        SetText(_titleBody, SaveInfoText.ReturnToTitleNote(data));
        SetText(_quitBody, SaveInfoText.QuitNote(data));
    }

    private static void SetText(Text target, string text)
    {
        if (target != null)
            target.text = text;
    }

    private void ShowMenu()
    {
        if (_countdown != null)
            _countdown.Cancel();

        SetState(PauseState.Menu);
        ShowOnly(_menuPanel);
    }

    private void ShowControls()
    {
        SetState(PauseState.Controls);
        ShowOnly(_controlsPanel);
    }

    // 설정 화면은 키 입력을 스스로 받는다. 닫히면 HandleSettingsClosed가 메뉴로 돌린다
    private void ShowSettings()
    {
        if (_settings == null)
            return;

        SetState(PauseState.Settings);
        ShowOnly(null);
        _settings.Open();
    }

    private void ShowTitleConfirm()
    {
        SetState(PauseState.TitleConfirm);
        ShowOnly(_titlePanel);
    }

    private void ShowQuitConfirm()
    {
        SetState(PauseState.QuitConfirm);
        ShowOnly(_quitPanel);
    }

    private void StartCountdown()
    {
        SetState(PauseState.Countdown);
        ShowOnly(null);

        if (_countdown != null)
            _countdown.Play(HandleCountdownFinished);
        else
            HandleCountdownFinished();
    }

    // 다 세면 게임을 다시 움직인다. 카운트다운은 이어서 혼자 흐려지며 사라진다
    private void HandleCountdownFinished()
    {
        SetState(PauseState.Closed);
        ReleaseGame(true);
    }

    private void ReturnToTitle()
    {
        if (!Application.CanStreamedLevelBeLoaded(_titleSceneName))
        {
            Debug.LogWarning($"[UI_PauseMenu] '{_titleSceneName}' 씬이 빌드 설정의 씬 목록에 없어 불러올 수 없습니다.", this);
            return;
        }

        SetState(PauseState.Leaving);
        ReleaseGame(false);

        // 타이틀 화면은 마우스로도 고르므로 커서를 풀어 둔다
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneLoader.Load(_titleSceneName);
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetState(PauseState state)
    {
        _state = state;
        _stateChangedFrame = Time.frameCount;
    }

    // panel 하나만 켠다 (null이면 모두 끈다)
    private void ShowOnly(GameObject panel)
    {
        SetPanelActive(_menuPanel, panel);
        SetPanelActive(_controlsPanel, panel);
        SetPanelActive(_titlePanel, panel);
        SetPanelActive(_quitPanel, panel);

        // 설정 화면은 ShowSettings에서만 연다. 다른 화면으로 넘어가면 닫는다
        if (_settings != null && _state != PauseState.Settings)
            _settings.Close();
    }

    private static void SetPanelActive(GameObject target, GameObject activePanel)
    {
        if (target != null)
            target.SetActive(target == activePanel);
    }

    // ---------------- 메뉴 선택 ----------------

    private void HandleMenuChosen(UI_MenuItem item)
    {
        if (_state != PauseState.Menu)
            return;

        if (item == _resumeItem)
            StartCountdown();
        else if (item == _titleItem)
            ShowTitleConfirm();
        else if (item == _controlsItem)
            ShowControls();
        else if (item == _settingsItem)
            ShowSettings();
        else if (item == _quitItem)
            ShowQuitConfirm();
    }

    private void HandleTitleChosen(UI_MenuItem item)
    {
        if (_state != PauseState.TitleConfirm)
            return;

        if (item == _titleConfirmItem)
            ReturnToTitle();
        else if (item == _titleCancelItem)
            ShowMenu();
    }

    private void HandleQuitChosen(UI_MenuItem item)
    {
        if (_state != PauseState.QuitConfirm)
            return;

        if (item == _quitConfirmItem)
        {
            SetState(PauseState.Leaving);
            QuitGame();
        }
        else if (item == _quitCancelItem)
        {
            ShowMenu();
        }
    }

    private void HandleControlsBackClicked(UI_PointerTarget target)
    {
        if (_state == PauseState.Controls && Time.frameCount != _stateChangedFrame)
        {
            MenuSound.PlayCancel();
            ShowMenu();
        }
    }

    // 설정 화면이 ESC · "돌아가기"로 닫혔을 때 (취소음은 설정 화면이 낸다)
    private void HandleSettingsClosed()
    {
        if (_state == PauseState.Settings)
            ShowMenu();
    }

    // ---------------- 멈춤 · 입력 · 커서 ----------------

    private bool IsBlockedByOthers()
    {
        if (_state != PauseState.Closed)
            return false;

        if (GameTimeController.Instance != null && GameTimeController.Instance.IsPaused)
            return true;

        // 연출 중에는 일시정지 메뉴를 열지 않는다
        if (CinematicManager.IsAnyPlaying)
            return true;

        if (_playerActions != null && !_playerActions.enabled)
            return true;

        if (_playerHealth != null && _playerHealth.IsDead)
            return true;

        if (_deathScreen != null && _deathScreen.IsPlaying)
            return true;

        if (_sceneIntro != null && _sceneIntro.IsPlaying)
            return true;

        if (_blockingCanvases == null)
            return false;

        foreach (Canvas canvas in _blockingCanvases)
        {
            if (canvas != null && canvas.enabled && canvas.gameObject.activeInHierarchy)
                return true;
        }

        return false;
    }

    private void PauseGame()
    {
        if (_isPausing)
            return;

        _isPausing = true;
        if (GameTimeController.Instance != null)
        {
            GameTimeController.Instance.Pause(this);
        }
        else
        {
            _pausedWithTimeScale = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        if (_playerActions != null && _playerActions.enabled)
        {
            _playerActions.Disable();
            _disabledPlayerActions = true;
        }

        _savedLockState = Cursor.lockState;
        _savedCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // 멈춤을 풀고 플레이어 입력을 되돌린다. restoreCursor면 커서도 열기 전 상태로 되돌린다
    private void ReleaseGame(bool restoreCursor)
    {
        if (!_isPausing)
            return;

        _isPausing = false;
        if (GameTimeController.Instance != null)
            GameTimeController.Instance.Resume(this);

        if (_pausedWithTimeScale)
        {
            _pausedWithTimeScale = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        if (_disabledPlayerActions)
        {
            _disabledPlayerActions = false;
            if (_playerActions != null)
                _playerActions.Enable();
        }

        if (restoreCursor)
        {
            Cursor.lockState = _savedLockState;
            Cursor.visible = _savedCursorVisible;
        }
    }
}
