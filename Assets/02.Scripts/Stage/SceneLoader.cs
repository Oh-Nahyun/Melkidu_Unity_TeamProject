using UnityEngine;
using UnityEngine.SceneManagement;

// 씬을 로딩 씬을 거쳐 불러온다.
public static class SceneLoader
{
    // 로딩 씬 이름.
    public const string LoadingSceneName = "Loading";

    // 로딩 씬이 불러올 다음 씬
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
