using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 로딩 씬의 흐름
public class LoadingFlow : MonoBehaviour
{
    // allowSceneActivation을 끄면 진행도가 이 값에서 멈춘다
    private const float ActivationReadyProgress = 0.9f;

    // 불러오기를 시작하기 전에 로딩 화면을 그리는 프레임 수
    private const int WarmUpFrames = 3;

    // 로딩 화면을 보여 주는 최소 시간 (초)
    [SerializeField] private float _minimumDuration = 1.5f;

    // 맡은 씬이 없을 때 불러올 씬 이름
    [SerializeField] private string _fallbackSceneName = "Test_Title";

    private ThreadPriority _previousLoadingPriority;

    private void Awake()
    {
        _previousLoadingPriority = Application.backgroundLoadingPriority;
    }

    private void OnDestroy()
    {
        Application.backgroundLoadingPriority = _previousLoadingPriority;
    }

    private IEnumerator Start()
    {
        string sceneName = string.IsNullOrEmpty(SceneLoader.PendingSceneName) ? _fallbackSceneName : SceneLoader.PendingSceneName;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"[LoadingFlow] '{sceneName}' 씬이 빌드 설정의 씬 목록에 없어 불러올 수 없습니다.");
            yield break;
        }

        // 앞 씬에서 느려진 게임 속도가 남아 있으면 되돌린다
        Time.timeScale = 1f;
        float startTime = Time.unscaledTime;
        for (int i = 0; i < WarmUpFrames; i++)
            yield return null;

        Application.backgroundLoadingPriority = ThreadPriority.Low;
        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        operation.allowSceneActivation = false;

        while (operation.progress < ActivationReadyProgress || Time.unscaledTime - startTime < _minimumDuration)
            yield return null;

        operation.allowSceneActivation = true;
    }
}
