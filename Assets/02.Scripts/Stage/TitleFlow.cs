using UnityEngine;
using UnityEngine.SceneManagement;

// 타이틀 메뉴에서 고른 일을 실행한다. START는 화면을 불태운 뒤(UI_ScreenBurn) 게임 씬을 불러오고, QUIT는 게임을 끈다.
// SETTINGS는 설정 화면이 생기기 전까지 로그만 남긴다.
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

    private void OnEnable()
    {
        if (_menu != null)
            _menu.ItemChosen += HandleItemChosen;
    }

    private void OnDisable()
    {
        if (_menu != null)
            _menu.ItemChosen -= HandleItemChosen;
    }

    private void HandleItemChosen(TitleMenuAction action)
    {
        switch (action)
        {
            case TitleMenuAction.Start:
                StartGame();
                break;
            case TitleMenuAction.Settings:
                Debug.Log("[TitleFlow] 설정 화면은 아직 없습니다.");
                break;
            case TitleMenuAction.Quit:
                QuitGame();
                break;
        }
    }

    private void StartGame()
    {
        if (!Application.CanStreamedLevelBeLoaded(_gameSceneName))
        {
            Debug.LogWarning($"[TitleFlow] '{_gameSceneName}' 씬이 빌드 설정의 씬 목록에 없어 불러올 수 없습니다.");
            return;
        }

        if (_screenBurn != null)
            _screenBurn.Play(LoadGameScene);
        else
            LoadGameScene();
    }

    private void LoadGameScene()
    {
        SceneManager.LoadScene(_gameSceneName);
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
