using System.Collections.Generic;
using UnityEngine;

// 게임 속도(Time.timeScale)를 한곳에서 관리한다. 멈춤(히트 스톱)·느린 연출·일시정지는 모두 여기에 요청한다.
// - 시간 요청 (Freeze · SlowMotion): 정해진 시간(실제 시간) 뒤 저절로 풀린다. 여러 요청이 겹치면 가장 느린 값을 쓴다
// - 일시정지 (Pause · Resume): 시간 제한 없이 Resume할 때까지 멈춘다. 소울류 방식 튜토리얼(새 시스템이 나오기 전에 화면을 멈추고
//   가운데에 그림·글을 띄움)이나 메뉴에 쓴다. 요청한 쪽(owner)마다 따로 세어, 모두 Resume해야 풀린다
// 일시정지가 하나라도 있으면 시간 요청과 상관없이 멈춰 있다. 모든 요청이 끝나면 원래 속도(1)로 돌아온다.
// 일시정지 중에는 소리도 멈춘다 (AudioListener.pause). 팝업 소리처럼 들려야 하는 소리는 SoundManager.PlayUI로 낸다.
// 플레이어 입력을 막는 것은 플레이어 쪽에서 한다 (IsPaused를 보고 입력을 받지 않는다, 11/18 플레이어 담당과 맞출 것).
// 아직 StageClearSequence는 Time.timeScale을 직접 바꾼다. 둘이 겹치지 않도록 나중에 이쪽으로 옮긴다.
public class GameTimeController : MonoBehaviour
{
    private const float NormalScale = 1f;

    private struct Request
    {
        public float Scale;
        public float EndTime;
    }

    private readonly List<Request> _requests = new List<Request>();
    private readonly HashSet<object> _pauseOwners = new HashSet<object>();
    private bool _isOverriding;

    public static GameTimeController Instance { get; private set; }

    // 지금 이 스크립트가 게임 속도를 바꾸고 있는지
    public bool IsOverriding => _isOverriding;

    // 일시정지 중인지 (튜토리얼 · 메뉴)
    public bool IsPaused => _pauseOwners.Count > 0;

    // Domain Reload를 꺼도 이전 플레이의 인스턴스 참조가 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        Instance = null;
        if (_isOverriding)
            Time.timeScale = NormalScale;
    }

    private void OnDisable()
    {
        _requests.Clear();
        _pauseOwners.Clear();
        ApplyAudioPause();
        Restore();
    }

    // duration초(실제 시간) 동안 게임을 멈춘다 (화면 전체 멈춤)
    public void Freeze(float duration)
    {
        SlowMotion(0f, duration);
    }

    // duration초(실제 시간) 동안 게임 속도를 scale로 늦춘다 (0이면 멈춤)
    public void SlowMotion(float scale, float duration)
    {
        if (duration <= 0f)
            return;

        _requests.Add(new Request
        {
            Scale = Mathf.Clamp01(scale),
            EndTime = Time.unscaledTime + duration
        });
        Apply();
    }

    // owner가 Resume할 때까지 게임을 멈춘다. 같은 owner가 여러 번 불러도 한 번으로 센다
    public void Pause(object owner)
    {
        if (owner == null || !_pauseOwners.Add(owner))
            return;

        Apply();
        ApplyAudioPause();
    }

    public void Resume(object owner)
    {
        if (owner == null || !_pauseOwners.Remove(owner))
            return;

        Apply();
        ApplyAudioPause();
    }

    // 걸려 있는 멈춤·느린 연출을 모두 풀고 원래 속도로 돌린다 (사망·씬 전환 등). 일시정지는 남겨 둔다
    public void ClearAll()
    {
        _requests.Clear();
        Apply();
    }

    private void Update()
    {
        if (_requests.Count == 0)
            return;

        // 일시정지 중에도 시간 요청은 실제 시간으로 흘러 끝난다 (튜토리얼이 끝난 뒤 멈춤이 이어지지 않게)
        float now = Time.unscaledTime;
        _requests.RemoveAll(request => request.EndTime <= now);
        Apply();
    }

    private void Apply()
    {
        if (IsPaused)
        {
            Time.timeScale = 0f;
            _isOverriding = true;
            return;
        }

        if (_requests.Count == 0)
        {
            Restore();
            return;
        }

        float scale = NormalScale;
        foreach (Request request in _requests)
            scale = Mathf.Min(scale, request.Scale);

        Time.timeScale = scale;
        _isOverriding = true;
    }

    private void ApplyAudioPause()
    {
        AudioListener.pause = IsPaused;
    }

    private void Restore()
    {
        if (!_isOverriding)
            return;

        Time.timeScale = NormalScale;
        _isOverriding = false;
    }
}
