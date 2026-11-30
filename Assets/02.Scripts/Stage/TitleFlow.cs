using UnityEngine;

// 타이틀 메뉴에서 고른 일을 실행한다.
public class TitleFlow : MonoBehaviour
{
    [SerializeField]
    private UI_TitleMenu _menu;

    // START를 고르면 불러올 게임 씬 이름
    [SerializeField]
    private string _gameSceneName = "Stage_Melkidu";

    // 게임 씬으로 넘어가기 전에 화면을 태우는 불길 덮개
    [SerializeField]
    private UI_ScreenBurn _screenBurn;

    // SETTINGS를 고르면 여는 설정 화면
    [SerializeField]
    private UI_SettingsPanel _settings;

    // START를 골랐을 때 저장이 있으면 여는 이어서 하기 창
    [SerializeField]
    private UI_ContinuePrompt _continuePrompt;

    // 타이틀에서 반복되는 배경 음악
    [SerializeField]
    private SoundCue _titleMusic;

    // 타이틀 음악이 커지는 시간 (초)
    [SerializeField]
    private float _musicFadeInTime = 2f;

    // 게임을 시작할 때 타이틀 음악이 줄어드는 시간 (초). 화면이 불타는 시간에 맞춘다
    [SerializeField]
    private float _musicFadeOutTime = 2.5f;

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

    // 커서 잠금은 씬이 바뀌어도 남는다
    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        UiSound.PlayMusic(_titleMusic, _musicFadeInTime);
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
        UiSound.StopMusic(_musicFadeOutTime);
        if (_screenBurn != null)
            _screenBurn.Play(LoadGameScene);
        else
            LoadGameScene();
    }

    private void OpenSettings()
    {
        if (_settings == null)
            return;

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
