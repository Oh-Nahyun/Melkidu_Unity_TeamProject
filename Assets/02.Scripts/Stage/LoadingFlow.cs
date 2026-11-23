using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 로딩 씬의 흐름. SceneLoader가 맡긴 다음 씬을 뒤에서 비동기로 불러오고, 최소 표시 시간이 지나고 준비가 끝나면 넘어간다.
// 화면은 그을린 화면에 불씨·불똥이 떠오르는 모습(HUD/Screen Cool 셰이더의 _Cool = 0 상태) 그대로라,
// 앞 씬의 불타는 연출(UI_ScreenBurn)과 다음 씬의 식는 연출(UI_TitleBackground · UI_ScreenCoolIn)과 이어진다.
// 불러오는 동안에도 불씨·불똥이 끊기지 않고 움직이도록, 화면을 먼저 몇 프레임 그린 뒤 불러오기를 시작하고
// 한 프레임에 불러오기에 쓰는 시간을 가장 짧게(ThreadPriority.Low) 줄인다. 로딩 씬을 벗어나면 원래 값으로 되돌린다.
// 다 불러온 씬을 켜는 마지막 순간(씬 안의 오브젝트 초기화)은 한 번에 처리되어 잠깐 멈출 수 있다. 다음 씬도 같은 그을린 화면으로 시작하므로 이어져 보인다.
// 로딩 씬을 바로 실행해서 맡은 씬이 없으면 _fallbackSceneName을 불러온다.
public class LoadingFlow : MonoBehaviour
{
    // allowSceneActivation을 끄면 진행도가 이 값에서 멈춘다. 여기까지 오면 다 불러온 것이다
    private const float ActivationReadyProgress = 0.9f;

    // 불러오기를 시작하기 전에 로딩 화면을 그리는 프레임 수
    private const int WarmUpFrames = 3;

    // 로딩 화면을 보여 주는 최소 시간 (초). 너무 빨리 넘어가 깜빡이지 않게 한다
    [SerializeField] private float _minimumDuration = 1.5f;

    // 맡은 씬이 없을 때 불러올 씬 이름. 지금은 테스트용 타이틀 씬이다(정식 타이틀 씬이 정해지면 바꾼다)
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

        // 앞 씬에서 느려진 게임 속도가 남아 있으면 되돌린다(불씨·불똥은 게임 시간으로 움직인다)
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
