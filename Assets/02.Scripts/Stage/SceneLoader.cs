using UnityEngine;
using UnityEngine.SceneManagement;

// 씬을 로딩 씬을 거쳐 불러온다.
// 로딩 씬(그을린 화면에 불씨·불똥이 떠오르는 화면, LoadingFlow)이 뒤에서 다음 씬을 비동기로 불러오고, 준비가 끝나면 넘어간다.
// 로딩 씬이 빌드 씬 목록에 없으면 다음 씬을 바로 불러온다.
public static class SceneLoader
{
    // 로딩 씬 이름.
    // 지금은 테스트용으로 Loading(01.Scenes/Test/SJY/Loading)을 쓴다. 정식 로딩 씬이 정해지면 그 씬 이름으로 바꾼다
    public const string LoadingSceneName = "Loading";

    // 로딩 씬이 불러올 다음 씬. 로딩 씬을 바로 실행했다면 비어 있다
    public static string PendingSceneName { get; private set; }

    // 로딩 씬을 거쳐 sceneName 씬을 불러온다
    public static void Load(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(LoadingSceneName))
        {
            SceneManager.LoadScene(sceneName);
            return;
        }

        PendingSceneName = sceneName;
        SceneManager.LoadScene(LoadingSceneName);
    }
}
