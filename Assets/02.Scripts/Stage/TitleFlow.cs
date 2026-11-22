using UnityEngine;
using UnityEngine.SceneManagement;

// 타이틀 메뉴에서 고른 일을 실행한다. START는 게임 씬을 불러오고, QUIT는 게임을 끈다.
// SETTINGS는 설정 화면이 생기기 전까지 로그만 남긴다.
// 게임 씬은 빌드 설정(File > Build Profiles)의 씬 목록에 들어 있어야 불러올 수 있다.
public class TitleFlow : MonoBehaviour
{
    [SerializeField]
    private UI_TitleMenu _menu;

    // START를 고르면 불러올 씬 이름
    [SerializeField]
    private string _gameSceneName = "MainScene";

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
