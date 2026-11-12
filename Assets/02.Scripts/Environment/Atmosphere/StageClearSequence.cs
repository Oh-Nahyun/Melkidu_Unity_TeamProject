using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

// 스테이지 클리어 연출(Timeline TL_StageClear)을 재생한다.
// 실제 연결 때는 스테이지 코드가 마지막 적을 처치했을 때 PlayClear()를 부른다.
// 처치 순간 잠깐 느려지는 연출: Timeline이 _timeScale을 움직이고 이 스크립트가 Time.timeScale에 넣는다.
// Timeline은 실제 시간(Unscaled)으로 흐르므로 느려지는 동안에도 연출 길이는 그대로다.
// 테스트 키(테스트 씬 전용): C = 클리어 연출 재생, X = 전투 상태로 되돌리기
public class StageClearSequence : MonoBehaviour
{
    [SerializeField]
    private PlayableDirector _director;

    [SerializeField]
    private bool _useTestKeys = true;

    [Tooltip("Timeline이 움직이는 게임 속도. 재생 중에만 Time.timeScale에 넣는다")]
    [Range(0.05f, 1f)]
    [SerializeField]
    private float _timeScale = 1f;

    private bool _isDrivingTimeScale;

    public bool IsCleared { get; private set; }

    private void Awake()
    {
        if (_director == null)
            return;

        _director.playOnAwake = false;
        _director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
        _director.extrapolationMode = DirectorWrapMode.Hold;
    }

    private void Update()
    {
        if (_useTestKeys)
            HandleTestKeys();

        if (_isDrivingTimeScale)
            Time.timeScale = _timeScale;
    }

    private void OnDisable()
    {
        StopDrivingTimeScale();
    }

    public void PlayClear()
    {
        if (_director == null || IsCleared)
            return;

        IsCleared = true;
        _isDrivingTimeScale = true;
        _director.time = 0d;
        _director.Play();
    }

    public void ResetToCombat()
    {
        if (_director == null)
            return;

        IsCleared = false;
        StopDrivingTimeScale();

        // 0초 값(전투 상태)을 한 번 적용하고 멈춰 둔다
        _director.time = 0d;
        _director.Play();
        _director.Evaluate();
        _director.Pause();
    }

    private void HandleTestKeys()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.cKey.wasPressedThisFrame)
            PlayClear();

        if (keyboard.xKey.wasPressedThisFrame)
            ResetToCombat();
    }

    private void StopDrivingTimeScale()
    {
        if (!_isDrivingTimeScale)
            return;

        _isDrivingTimeScale = false;
        Time.timeScale = 1f;
    }
}
