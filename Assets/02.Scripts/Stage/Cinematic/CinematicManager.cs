using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 연출을 총괄한다. 씬에 하나 둔다.
// - Request: 한 번에 하나만 재생한다. 다른 연출이 재생 중이면 줄을 세웠다가 끝나면 차례로 재생한다
//   (엘리트 등장 · 보스 첫 등장 · 보스 페이즈 전환 · 보스 사망: BossCinematicRequest, 엔딩 크레딧: EndingCreditsCinematic)
// - PlayImmediately: 줄을 서지 않고 바로 재생한다. 전투 중 그 순간에 나와야 하는 짧은 연출용이다 (엘리트 격노: EliteRageCinematic).
//   이것이 재생 중인 동안에는 줄 선 연출을 시작하지 않는다
// - 공통 처리: 연출마다 정한 대로 플레이어 조작을 막고(ICinematic.LocksPlayerInput) HUD 캔버스를 숨긴다(HidesHud).
//   여러 연출이 겹쳐도 마지막 연출이 끝날 때 한 번만 되돌린다
//   조작 막기는 플레이어 입력 읽기 잠금(PlayerInputReader.DisableInputReading)을 쓴다. 액션 맵을 끄면 누르고 있던 공격 키가
//   떼진 것으로 처리돼 차지 공격이 나가므로 쓰지 않는다. 잠금은 횟수를 세므로 다른 코드의 잠금과 겹쳐도 된다
//   숨기는 것은 HUD 층(정렬 순서 10~29: HUD 10 · 튜토리얼 20)의 화면 캔버스뿐이다.
//   화면 효과(5) · 일시정지(30) · 사망(100) · 연출 레터박스(105 이상) 등은 그대로 둔다
// - 건너뛰기: 건너뛸 수 있는 연출(ICinematic.CanSkip) 중에 ESC를 누르면 화면 우하단에 "[ESC] 스킵하기" 안내(UI_CinematicSkipPrompt)를 띄우고,
//   안내가 떠 있는 동안(_skipPromptDuration) ESC를 한 번 더 누르면 그 연출을 건너뛴다(ICinematic.Skip).
//   건너뛸 때는 화면을 검게 덮은 뒤(페이드 아웃) 건너뛰고, 연출이 정리되면 페이드 인으로 게임을 다시 보여 준다.
//   페이드 인 동안은 시간은 그대로 흐르되 모두 제자리에서 기다린다: 플레이어 조작을 막고, 엘리트는 AI를 잠시 꺼 이동 · 공격 없이
//   대기 자세로 두고, 잡몹은 공격을 막는다. 다 밝아지면 되돌린다
// - 화면 전환(FadeScreen · HoldActors): 연출 앞뒤를 검은 화면으로 잇는 데 쓴다 (엘리트 단독 웨이브: EliteIntroCinematicTrigger).
//   HoldActors는 건너뛰기 페이드 인과 같은 방식으로 모두를 제자리에 세운다(플레이어 조작 막기 · 엘리트 AI 끄기). 부른 횟수만큼 ReleaseActors를 부르면 풀린다
// - 다른 기능(구역 밖 적 되돌리기 · 배경 음악 · 일시정지 메뉴 등)은 IsAnyPlaying 하나만 보고 연출 중인지 안다
// - 아직 이 관리자를 거치지 않는 연출은 RegisterExternal로 재생 여부만 알려 연출 중으로 친다. 담당자가 Request · PlayImmediately로 옮기면 뺀다
public class CinematicManager : MonoBehaviour
{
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

    [Tooltip("건너뛸 때 화면이 검게 덮이는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0.01f)]
    private float _skipFadeOutDuration = 0.25f;

    [Tooltip("건너뛴 뒤 화면이 다시 밝아지는 시간 (초, 실제 시간). 이 동안 모두 제자리에서 기다린다")]
    [SerializeField, Min(0.01f)]
    private float _skipFadeInDuration = 0.6f;

    [Tooltip("검은 화면에서 연출이 정리되기를 기다리는 최대 시간 (초, 실제 시간). 넘으면 그냥 밝힌다")]
    [SerializeField, Min(0.1f)]
    private float _skipMaxWait = 3f;

    private readonly Queue<ICinematic> _queue = new Queue<ICinematic>();
    private readonly List<ICinematic> _immediatePlaying = new List<ICinematic>();
    private readonly List<Func<bool>> _externalChecks = new List<Func<bool>>();
    private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
    private readonly List<EliteMonsterAI> _heldElites = new List<EliteMonsterAI>();
    // 조작을 막아 둔 플레이어 입력 (풀 때 같은 대상에 되돌린다)
    private PlayerInputReader _lockedInputReader;
    private ICinematic _current;
    private int _inputLockCount;
    private int _hudHideCount;
    private ICinematic _skipTarget;
    private float _skipPromptEndTime;
    private bool _isWaitingForSkipKeyRelease;
    private SkipPhase _skipPhase;
    private ICinematic _skipping;
    private bool _hasSkippingEnded;
    private float _skipPhaseStartTime;
    private float _skipFade;
    private float _screenFade;
    private float _screenFadeFrom;
    private float _screenFadeTo;
    private float _screenFadeStartTime;
    private float _screenFadeDuration;
    private bool _isScreenFading;
    private Action _screenFadeDone;
    private int _holdCount;

    // 건너뛰기 화면 전환 단계
    private enum SkipPhase
    {
        None,
        FadingOut,
        WaitingForEnd,
        FadingIn
    }

    public static CinematicManager Instance { get; private set; }

    // 이 관리자의 연출이든 아직 관리자를 거치지 않는 연출이든, 지금 연출 중인지.
    // 씬에 관리자가 없으면 보스 연출이 직접 재생되므로(BossCinematicRequest) 보스 첫 등장 연출만 따로 본다
    public static bool IsAnyPlaying => Instance != null ? Instance.IsBusy() : IsBossIntroPlaying();

    // 화면 전환의 검은 막이 화면을 다 덮었는지
    public bool IsScreenBlack => !_isScreenFading && _screenFade >= 1f;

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
    }

    private void OnDestroy()
    {
        _inputLockCount = 0;
        _hudHideCount = 0;
        _holdCount = 0;
        RestoreInput();
        ShowHud();
        _screenFade = 0f;
        SetSkipFade(0f);
        ReleaseEnemies();
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (_queue.Count > 0 && !IsBusy())
            PlayNext();

        UpdateSkipFade();
        UpdateScreenFade();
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
        return _current != null || _immediatePlaying.Count > 0 || _skipPhase != SkipPhase.None || IsExternalPlaying();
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

    // 첫 ESC는 안내를 띄우고, 안내가 떠 있는 동안 두 번째 ESC는 연출을 건너뛴다.
    // 두 번째 ESC는 첫 ESC를 뗀 뒤에 새로 누른 것만 친다 (한 번 누른 것이 두 프레임에 걸쳐 잡혀 바로 건너뛰지 않게)
    private void UpdateSkip()
    {
        if (_skipPhase != SkipPhase.None)
            return;

        ICinematic skippable = FindSkippable();
        if (_skipTarget != null && (_skipTarget != skippable || Time.unscaledTime > _skipPromptEndTime))
            CancelSkipPrompt();

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (_isWaitingForSkipKeyRelease && !keyboard.escapeKey.isPressed)
            _isWaitingForSkipKeyRelease = false;

        if (skippable == null || !MenuInput.BackPressed(keyboard))
            return;

        if (_skipTarget == null)
        {
            _skipTarget = skippable;
            _skipPromptEndTime = Time.unscaledTime + _skipPromptDuration;
            _isWaitingForSkipKeyRelease = true;
            MenuSound.PlayMove();
            if (_skipPrompt != null)
                _skipPrompt.Show();

            return;
        }

        if (_isWaitingForSkipKeyRelease)
            return;

        CancelSkipPrompt();
        BeginSkip(skippable);
    }

    // 화면을 검게 덮기 시작한다. 다 덮이면 연출을 건너뛴다
    private void BeginSkip(ICinematic cinematic)
    {
        _skipping = cinematic;
        _hasSkippingEnded = false;
        SetSkipPhase(SkipPhase.FadingOut);
    }

    // 페이드 아웃 → (검은 화면에서) 건너뛰고 정리 기다리기 → 페이드 인 (게임 멈춤)
    private void UpdateSkipFade()
    {
        if (_skipPhase == SkipPhase.None)
            return;

        float elapsed = Time.unscaledTime - _skipPhaseStartTime;
        switch (_skipPhase)
        {
            case SkipPhase.FadingOut:
                SetSkipFade(Mathf.Clamp01(elapsed / _skipFadeOutDuration));
                if (elapsed < _skipFadeOutDuration)
                    break;

                SetSkipPhase(SkipPhase.WaitingForEnd);
                if (!_hasSkippingEnded)
                    _skipping.Skip();

                break;
            case SkipPhase.WaitingForEnd:
                if (_hasSkippingEnded || elapsed >= _skipMaxWait)
                    BeginSkipFadeIn();

                break;
            case SkipPhase.FadingIn:
                SetSkipFade(1f - Mathf.Clamp01(elapsed / _skipFadeInDuration));
                if (elapsed < _skipFadeInDuration)
                    break;

                SetSkipPhase(SkipPhase.None);
                _skipping = null;
                if (_holdCount == 0)
                    ReleaseEnemies();

                UnlockInput();
                break;
        }
    }

    // 조작을 막고 적을 제자리에 세운 채 화면을 밝힌다 (시간은 그대로 흘러 대기 동작은 계속 움직인다)
    private void BeginSkipFadeIn()
    {
        SetSkipPhase(SkipPhase.FadingIn);
        LockInput();
        HoldEnemies();
    }

    // 엘리트는 제자리에 세우고, 잡몹은 페이드 인 동안 공격을 막는다
    private void HoldEnemies()
    {
        HoldElites();
        foreach (NormalMonsterAI mob in FindObjectsByType<NormalMonsterAI>(FindObjectsSortMode.None))
            mob.BlockAttackFor(_skipFadeInDuration);
    }

    // 엘리트: AI를 끄고 이동을 멈춘다 (등장 연출 리그와 같은 방식). 대기 자세로 서 있는다
    private void HoldElites()
    {
        foreach (EliteMonsterAI elite in FindObjectsByType<EliteMonsterAI>(FindObjectsSortMode.None))
        {
            if (!elite.enabled)
                continue;

            elite.enabled = false;
            _heldElites.Add(elite);
            if (elite.TryGetComponent(out EliteMotor motor))
                motor.StopMoving();
        }
    }

    private void ReleaseEnemies()
    {
        foreach (EliteMonsterAI elite in _heldElites)
        {
            if (elite != null)
                elite.enabled = true;
        }

        _heldElites.Clear();
    }

    private void SetSkipPhase(SkipPhase phase)
    {
        _skipPhase = phase;
        _skipPhaseStartTime = Time.unscaledTime;
    }

    private void SetSkipFade(float alpha)
    {
        _skipFade = alpha;
        ApplyFade();
    }

    // 건너뛰기와 화면 전환이 같은 검은 막을 쓴다. 더 어두운 쪽을 따른다
    private void ApplyFade()
    {
        if (_skipPrompt != null)
            _skipPrompt.SetFade(Mathf.Max(_skipFade, _screenFade));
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

    // ---------------- 화면 전환 ----------------

    // 검은 막을 target(0 = 걷힘, 1 = 다 덮음)까지 duration초(실제 시간) 동안 바꾼다. 다 바뀌면 onDone을 부른다.
    // 이전 전환이 끝나기 전에 다시 부르면 지금 값에서 새로 시작하고, 이전 onDone은 부르지 않는다
    public void FadeScreen(float target, float duration, Action onDone = null)
    {
        _screenFadeFrom = _screenFade;
        _screenFadeTo = Mathf.Clamp01(target);
        _screenFadeStartTime = Time.unscaledTime;
        _screenFadeDuration = Mathf.Max(0.01f, duration);
        _screenFadeDone = onDone;
        _isScreenFading = true;
    }

    // 플레이어 조작을 막고 엘리트를 제자리 대기 자세로 세운다. 부른 횟수만큼 ReleaseActors를 부르면 풀린다
    public void HoldActors()
    {
        _holdCount++;
        LockInput();
        HoldElites();
    }

    public void ReleaseActors()
    {
        if (_holdCount == 0)
            return;

        _holdCount--;
        UnlockInput();
        if (_holdCount == 0 && _skipPhase == SkipPhase.None)
            ReleaseEnemies();
    }

    // 붙잡고 있는 동안 엘리트가 새로 움직이기 시작했으면 다시 붙잡는다
    // (조작 막기는 입력 읽기 잠금이라 다른 코드가 액션 맵을 다시 켜도 풀리지 않는다)
    public void ReapplyHold()
    {
        if (_holdCount == 0)
            return;

        if (_lockedInputReader == null)
            LockInputReader();

        HoldElites();
    }

    private void UpdateScreenFade()
    {
        if (!_isScreenFading)
            return;

        float t = Mathf.Clamp01((Time.unscaledTime - _screenFadeStartTime) / _screenFadeDuration);
        _screenFade = Mathf.Lerp(_screenFadeFrom, _screenFadeTo, t);
        ApplyFade();
        if (t < 1f)
            return;

        _isScreenFading = false;
        Action done = _screenFadeDone;
        _screenFadeDone = null;
        done?.Invoke();
    }

    // ---------------- 공통 처리 ----------------

    private void Begin(ICinematic cinematic)
    {
        if (cinematic.LocksPlayerInput)
            LockInput();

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
            UnlockInput();

        if (cinematic.HidesHud)
        {
            _hudHideCount = Mathf.Max(0, _hudHideCount - 1);
            if (_hudHideCount == 0)
                ShowHud();
        }

        if (_skipTarget == cinematic)
            CancelSkipPrompt();

        if (_skipping == cinematic)
            _hasSkippingEnded = true;

        Ended?.Invoke(cinematic);
    }

    // 여러 곳(연출 · 건너뛰기 페이드 인)이 겹쳐 막아도 마지막이 풀 때 한 번만 되돌린다
    private void LockInput()
    {
        _inputLockCount++;
        if (_inputLockCount == 1)
            LockInputReader();
    }

    // 플레이어 입력 읽기를 한 번 잠근다. 플레이어가 아직 없으면 넘긴다 (ReapplyHold에서 다시 시도)
    private void LockInputReader()
    {
        if (_lockedInputReader != null)
            return;

        _lockedInputReader = FindAnyObjectByType<PlayerInputReader>();
        if (_lockedInputReader != null)
            _lockedInputReader.DisableInputReading();
    }

    private void UnlockInput()
    {
        _inputLockCount = Mathf.Max(0, _inputLockCount - 1);
        if (_inputLockCount == 0)
            RestoreInput();
    }

    private void RestoreInput()
    {
        if (_lockedInputReader != null)
            _lockedInputReader.EnableInputReading();

        _lockedInputReader = null;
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
        foreach (Func<bool> isPlaying in _externalChecks)
        {
            if (isPlaying())
                return true;
        }

        return false;
    }

    // 관리자가 없는 씬에서 보스 첫 등장 연출이 재생 중인지
    private static bool IsBossIntroPlaying()
    {
        return BossIntroCinematic.Instance != null && BossIntroCinematic.Instance.IsPlaying;
    }
}
