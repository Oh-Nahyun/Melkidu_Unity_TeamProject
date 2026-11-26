using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 연출을 총괄한다. 씬에 하나 둔다.
// - Request: 한 번에 하나만 재생한다. 다른 연출이 재생 중이면 줄을 세웠다가 끝나면 차례로 재생한다 (엘리트 등장 · 보스 처치 · 엔딩 등)
// - PlayImmediately: 줄을 서지 않고 바로 재생한다. 전투 중 그 순간에 나와야 하는 짧은 연출용이다 (엘리트 격노: EliteRageCinematic).
//   이것이 재생 중인 동안에는 줄 선 연출을 시작하지 않는다
// - 공통 처리: 연출마다 정한 대로 플레이어 조작을 막고(ICinematic.LocksPlayerInput) HUD 캔버스를 숨긴다(HidesHud).
//   여러 연출이 겹쳐도 마지막 연출이 끝날 때 한 번만 되돌린다
//   숨기는 것은 HUD 층(정렬 순서 10~29: HUD 10 · 튜토리얼 20)의 화면 캔버스뿐이다.
//   화면 효과(5) · 일시정지(30) · 사망(100) · 연출 레터박스(105 이상) 등은 그대로 둔다
// - 건너뛰기: 건너뛸 수 있는 연출(ICinematic.CanSkip) 중에 ESC를 누르면 화면 우하단에 "[ESC] 스킵하기" 안내(UI_CinematicSkipPrompt)를 띄우고,
//   안내가 떠 있는 동안(_skipPromptDuration) ESC를 한 번 더 누르면 그 연출을 건너뛴다(ICinematic.Skip)
// - 다른 기능(구역 밖 적 되돌리기 · 배경 음악 · 일시정지 메뉴 등)은 IsAnyPlaying 하나만 보고 연출 중인지 안다
// - 아직 이 관리자를 거치지 않는 연출은 재생 여부만 읽어 연출 중으로 친다. 담당자가 Request · PlayImmediately로 옮기면 뺀다
//   · 보스 첫 등장 연출(BossIntroCinematic): 보스 담당이 맞출 예정
public class CinematicManager : MonoBehaviour
{
    // Input System 프로젝트 액션 중 플레이어 조작 맵 이름
    private const string PlayerActionMapName = "Player";

    // 연출 중 숨기는 HUD 층의 캔버스 정렬 순서 범위
    private const int HudMinSortingOrder = 10;
    private const int HudMaxSortingOrder = 29;

    [Header("건너뛰기")]
    [Tooltip("ESC를 한 번 누르면 띄우는 안내. 비어 있으면 안내 없이 ESC 두 번으로 건너뛴다")]
    [SerializeField]
    private UI_CinematicSkipPrompt _skipPrompt;

    [Tooltip("안내가 떠 있는 시간 (초, 실제 시간). 이 안에 ESC를 한 번 더 누르면 건너뛴다")]
    [SerializeField, Min(0.5f)]
    private float _skipPromptDuration = 3f;

    private readonly Queue<ICinematic> _queue = new Queue<ICinematic>();
    private readonly List<ICinematic> _immediatePlaying = new List<ICinematic>();
    private readonly List<Func<bool>> _externalChecks = new List<Func<bool>>();
    private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
    private InputActionMap _playerActions;
    private ICinematic _current;
    private int _inputLockCount;
    private int _hudHideCount;
    private bool _hasDisabledInput;
    private ICinematic _skipTarget;
    private float _skipPromptEndTime;

    public static CinematicManager Instance { get; private set; }

    // 이 관리자의 연출이든 아직 관리자를 거치지 않는 연출이든, 지금 연출 중인지
    public static bool IsAnyPlaying => Instance != null ? Instance.IsBusy() : IsBossIntroPlaying();

    // 연출을 시작할 때 · 끝났을 때
    public event Action<ICinematic> Started;
    public event Action<ICinematic> Ended;

    // Domain Reload를 꺼도 이전 플레이의 참조가 남지 않게 한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        _playerActions = InputSystem.actions != null ? InputSystem.actions.FindActionMap(PlayerActionMapName) : null;
    }

    private void OnDestroy()
    {
        _inputLockCount = 0;
        _hudHideCount = 0;
        RestoreInput();
        ShowHud();
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (_queue.Count > 0 && !IsBusy())
            PlayNext();

        UpdateSkip();
    }

    // 연출을 요청한다. 비어 있으면 바로, 아니면 앞 연출이 끝난 뒤 재생한다
    public void Request(ICinematic cinematic)
    {
        if (cinematic == null)
            return;

        _queue.Enqueue(cinematic);
        if (!IsBusy())
            PlayNext();
    }

    // 줄을 서지 않고 바로 재생한다 (전투 중 그 순간에 나와야 하는 짧은 연출)
    public void PlayImmediately(ICinematic cinematic)
    {
        if (cinematic == null)
            return;

        _immediatePlaying.Add(cinematic);
        Begin(cinematic);
        cinematic.Play(CreateFinishCallback(() =>
        {
            if (_immediatePlaying.Remove(cinematic))
                End(cinematic);
        }));
    }

    // 아직 시작하지 않은 요청을 모두 버린다 (구역 재시작 등). 재생 중인 연출은 그대로 끝까지 간다
    public void ClearQueue()
    {
        _queue.Clear();
    }

    // 이 관리자를 거치지 않는 연출의 재생 여부를 연출 중에 포함한다. 같은 함수로 UnregisterExternal하면 뺀다
    public void RegisterExternal(Func<bool> isPlaying)
    {
        if (isPlaying != null && !_externalChecks.Contains(isPlaying))
            _externalChecks.Add(isPlaying);
    }

    public void UnregisterExternal(Func<bool> isPlaying)
    {
        _externalChecks.Remove(isPlaying);
    }

    private bool IsBusy()
    {
        return _current != null || _immediatePlaying.Count > 0 || IsExternalPlaying();
    }

    private void PlayNext()
    {
        ICinematic cinematic = _queue.Dequeue();
        _current = cinematic;
        Begin(cinematic);
        cinematic.Play(CreateFinishCallback(() =>
        {
            if (_current != cinematic)
                return;

            _current = null;
            End(cinematic);
            if (_queue.Count > 0 && !IsBusy())
                PlayNext();
        }));
    }

    // onFinished가 여러 번 불려도 한 번만 처리한다
    private static Action CreateFinishCallback(Action finish)
    {
        bool hasFinished = false;
        return () =>
        {
            if (hasFinished)
                return;

            hasFinished = true;
            finish();
        };
    }

    // ---------------- 건너뛰기 ----------------

    // 첫 ESC는 안내를 띄우고, 안내가 떠 있는 동안 두 번째 ESC는 연출을 건너뛴다
    private void UpdateSkip()
    {
        ICinematic skippable = FindSkippable();
        if (_skipTarget != null && (_skipTarget != skippable || Time.unscaledTime > _skipPromptEndTime))
            CancelSkipPrompt();

        Keyboard keyboard = Keyboard.current;
        if (skippable == null || keyboard == null || !MenuInput.BackPressed(keyboard))
            return;

        if (_skipTarget == null)
        {
            _skipTarget = skippable;
            _skipPromptEndTime = Time.unscaledTime + _skipPromptDuration;
            MenuSound.PlayMove();
            if (_skipPrompt != null)
                _skipPrompt.Show();

            return;
        }

        CancelSkipPrompt();
        skippable.Skip();
    }

    // 지금 건너뛸 수 있는 연출. 줄 선 연출을 먼저 본다
    private ICinematic FindSkippable()
    {
        if (_current != null && _current.CanSkip)
            return _current;

        foreach (ICinematic cinematic in _immediatePlaying)
        {
            if (cinematic.CanSkip)
                return cinematic;
        }

        return null;
    }

    private void CancelSkipPrompt()
    {
        _skipTarget = null;
        if (_skipPrompt != null)
            _skipPrompt.Hide();
    }

    // ---------------- 공통 처리 ----------------

    private void Begin(ICinematic cinematic)
    {
        if (cinematic.LocksPlayerInput)
        {
            _inputLockCount++;
            if (_inputLockCount == 1 && _playerActions != null && _playerActions.enabled)
            {
                _playerActions.Disable();
                _hasDisabledInput = true;
            }
        }

        if (cinematic.HidesHud)
        {
            _hudHideCount++;
            if (_hudHideCount == 1)
                HideHud();
        }

        Started?.Invoke(cinematic);
    }

    private void End(ICinematic cinematic)
    {
        if (cinematic.LocksPlayerInput)
        {
            _inputLockCount = Mathf.Max(0, _inputLockCount - 1);
            if (_inputLockCount == 0)
                RestoreInput();
        }

        if (cinematic.HidesHud)
        {
            _hudHideCount = Mathf.Max(0, _hudHideCount - 1);
            if (_hudHideCount == 0)
                ShowHud();
        }

        if (_skipTarget == cinematic)
            CancelSkipPrompt();

        Ended?.Invoke(cinematic);
    }

    private void RestoreInput()
    {
        if (_hasDisabledInput && _playerActions != null)
            _playerActions.Enable();

        _hasDisabledInput = false;
    }

    // 화면 위에 그리는 HUD 층 루트 캔버스 중 켜져 있는 것을 끄고 기억해 둔다
    private void HideHud()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas || !canvas.enabled || canvas.renderMode == RenderMode.WorldSpace)
                continue;

            if (canvas.sortingOrder < HudMinSortingOrder || canvas.sortingOrder > HudMaxSortingOrder)
                continue;

            canvas.enabled = false;
            _hiddenCanvases.Add(canvas);
        }
    }

    private void ShowHud()
    {
        foreach (Canvas canvas in _hiddenCanvases)
        {
            if (canvas != null)
                canvas.enabled = true;
        }

        _hiddenCanvases.Clear();
    }

    // ---------------- 관리자를 거치지 않는 연출 ----------------

    private bool IsExternalPlaying()
    {
        if (IsBossIntroPlaying())
            return true;

        foreach (Func<bool> isPlaying in _externalChecks)
        {
            if (isPlaying())
                return true;
        }

        return false;
    }

    // 보스 첫 등장 연출은 보스 코드가 직접 시작한다. 보스 담당이 이 관리자로 옮기기 전까지 재생 여부만 읽는다
    private static bool IsBossIntroPlaying()
    {
        return BossIntroCinematic.Instance != null && BossIntroCinematic.Instance.IsPlaying;
    }
}
