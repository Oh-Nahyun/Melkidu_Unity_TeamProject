using UnityEngine;

// 타이틀 메뉴에서 고른 일을 실행한다.
// - START: 저장된 진행이 있으면 이어서 할지 묻는다(UI_ContinuePrompt). 이어서 하기면 SaveSystem.ContinueRequested를 켜고,
//   처음부터면 저장을 지운 뒤 게임을 시작한다. 저장이 없으면 바로 시작한다.
//   시작은 화면을 불태운 뒤(UI_ScreenBurn) 로딩 씬을 거쳐(SceneLoader) 게임 씬을 불러온다
// - SETTINGS: 설정 화면(UI_SettingsPanel)을 연다
// - QUIT: 게임을 끈다
// 창(이어서 하기 · 설정)이 열려 있는 동안 타이틀 메뉴 입력을 막고, 닫히면 다시 받는다.
// 타이틀에서는 마우스 커서를 풀고 보이게 둔다.
// 게임 씬은 빌드 설정(File > Build Profiles)의 씬 목록에 들어 있어야 불러올 수 있다.
public class TitleFlow : MonoBehaviour
{
    [SerializeField]
    private UI_TitleMenu _menu;

    // START를 고르면 불러올 씬 이름.
    // 지금은 테스트용으로 Real_Test_Map을 넣어 두었다. 실제 게임 씬이 정해지면 그 씬 이름으로 바꾼다(HUD_Title 프리팹의 인스펙터 값도 함께)
    [SerializeField]
    private string _gameSceneName = "Real_Test_Map";

    // 게임 씬으로 넘어가기 전에 화면을 태우는 불길 덮개. 비어 있으면 바로 넘어간다
    [SerializeField]
    private UI_ScreenBurn _screenBurn;

    // SETTINGS를 고르면 여는 설정 화면. 비어 있으면 로그만 남긴다
    [SerializeField]
    private UI_SettingsPanel _settings;

    // START를 골랐을 때 저장이 있으면 여는 이어서 하기 창. 비어 있으면 묻지 않고 처음부터 시작한다
    [SerializeField]
    private UI_ContinuePrompt _continuePrompt;

    private void OnEnable()
    {
        if (_menu != null)
            _menu.ItemChosen += HandleItemChosen;

        if (_settings != null)
            _settings.Closed += HandlePanelClosed;

        if (_continuePrompt != null)
        {
            _continuePrompt.ContinueChosen += HandleContinueChosen;
            _continuePrompt.NewGameChosen += HandleNewGameChosen;
            _continuePrompt.Closed += HandlePanelClosed;
        }
    }

    private void OnDisable()
    {
        if (_menu != null)
            _menu.ItemChosen -= HandleItemChosen;

        if (_settings != null)
            _settings.Closed -= HandlePanelClosed;

        if (_continuePrompt != null)
        {
            _continuePrompt.ContinueChosen -= HandleContinueChosen;
            _continuePrompt.NewGameChosen -= HandleNewGameChosen;
            _continuePrompt.Closed -= HandlePanelClosed;
        }
    }

    // 커서 잠금은 씬이 바뀌어도 남는다. 게임 씬(PlayerCamera가 잠그고 숨김)에서 엔딩 · 사망 등으로 돌아와도
    // 타이틀에서는 마우스로 고를 수 있게 풀고 보이게 한다
    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void HandleItemChosen(TitleMenuAction action)
    {
        switch (action)
        {
            case TitleMenuAction.Start:
                ChooseStart();
                break;
            case TitleMenuAction.Settings:
                OpenSettings();
                break;
            case TitleMenuAction.Quit:
                QuitGame();
                break;
        }
    }

    private void ChooseStart()
    {
        SetMenuInput(false);
        if (_continuePrompt != null && _continuePrompt.TryOpen())
            return;

        SaveSystem.ContinueRequested = false;
        StartGame();
    }

    private void HandleContinueChosen()
    {
        SaveSystem.ContinueRequested = true;
        StartGame();
    }

    private void HandleNewGameChosen()
    {
        SaveSystem.Delete();
        SaveSystem.ContinueRequested = false;
        StartGame();
    }

    private void StartGame()
    {
        if (!Application.CanStreamedLevelBeLoaded(_gameSceneName))
        {
            Debug.LogWarning($"[TitleFlow] '{_gameSceneName}' 씬이 빌드 설정의 씬 목록에 없어 불러올 수 없습니다.");
            SaveSystem.ContinueRequested = false;
            if (_continuePrompt != null)
                _continuePrompt.Close();
            else
                SetMenuInput(true);

            return;
        }

        SetMenuInput(false);
        if (_screenBurn != null)
            _screenBurn.Play(LoadGameScene);
        else
            LoadGameScene();
    }

    private void OpenSettings()
    {
        if (_settings == null)
        {
            Debug.Log("[TitleFlow] 설정 화면이 연결되지 않았습니다. Tools > HUD > 일시정지 · 설정 화면 생성을 실행하세요.");
            return;
        }

        SetMenuInput(false);
        _settings.Open();
    }

    private void HandlePanelClosed()
    {
        SetMenuInput(true);
    }

    private void SetMenuInput(bool isEnabled)
    {
        if (_menu != null)
            _menu.SetInputEnabled(isEnabled);
    }

    private void LoadGameScene()
    {
        SceneLoader.Load(_gameSceneName);
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
