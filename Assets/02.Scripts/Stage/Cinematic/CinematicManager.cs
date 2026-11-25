using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 연출을 총괄한다. 씬에 하나 둔다.
// - 한 번에 하나만 재생한다. 재생 중에 들어온 요청은 줄을 세웠다가 앞 연출이 끝나면 차례로 재생한다
// - 공통 처리: 연출마다 정한 대로 플레이어 조작을 막고(ICinematic.LocksPlayerInput) HUD 캔버스를 숨긴다(HidesHud). 끝나면 되돌린다
// - 다른 기능(구역 밖 적 되돌리기 · 배경 음악 · 일시정지 메뉴 등)은 IsAnyPlaying 하나만 보고 연출 중인지 안다
// - 아직 이 관리자를 거치지 않는 연출(보스 첫 등장 연출, 보스 담당이 나중에 맞춘다)도 재생 중이면 IsAnyPlaying에 포함하고,
//   그동안은 줄 선 연출을 시작하지 않는다
public class CinematicManager : MonoBehaviour
{
    // Input System 프로젝트 액션 중 플레이어 조작 맵 이름
    private const string PlayerActionMapName = "Player";

    private readonly Queue<ICinematic> _queue = new Queue<ICinematic>();
    private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
    private InputActionMap _playerActions;
    private ICinematic _current;
    private bool _hasLockedInput;

    public static CinematicManager Instance { get; private set; }

    // 이 관리자의 연출이든 아직 관리자를 거치지 않는 연출이든, 지금 연출 중인지
    public static bool IsAnyPlaying => (Instance != null && Instance._current != null) || IsExternalPlaying();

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
        RestoreCommon();
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (_current == null && _queue.Count > 0 && !IsExternalPlaying())
            PlayNext();
    }

    // 연출을 요청한다. 비어 있으면 바로, 아니면 앞 연출이 끝난 뒤 재생한다
    public void Request(ICinematic cinematic)
    {
        if (cinematic == null)
            return;

        _queue.Enqueue(cinematic);
        if (_current == null && !IsExternalPlaying())
            PlayNext();
    }

    // 아직 시작하지 않은 요청을 모두 버린다 (구역 재시작 등). 재생 중인 연출은 그대로 끝까지 간다
    public void ClearQueue()
    {
        _queue.Clear();
    }

    private void PlayNext()
    {
        ICinematic cinematic = _queue.Dequeue();
        _current = cinematic;
        ApplyCommon(cinematic);
        Started?.Invoke(cinematic);

        bool hasFinished = false;
        cinematic.Play(() =>
        {
            if (hasFinished)
                return;

            hasFinished = true;
            Finish(cinematic);
        });
    }

    private void Finish(ICinematic cinematic)
    {
        if (_current != cinematic)
            return;

        _current = null;
        RestoreCommon();
        Ended?.Invoke(cinematic);

        if (_queue.Count > 0 && !IsExternalPlaying())
            PlayNext();
    }

    // ---------------- 공통 처리 ----------------

    private void ApplyCommon(ICinematic cinematic)
    {
        if (cinematic.LocksPlayerInput && _playerActions != null && _playerActions.enabled)
        {
            _playerActions.Disable();
            _hasLockedInput = true;
        }

        if (cinematic.HidesHud)
            HideHud();
    }

    private void RestoreCommon()
    {
        if (_hasLockedInput && _playerActions != null)
            _playerActions.Enable();

        _hasLockedInput = false;

        foreach (Canvas canvas in _hiddenCanvases)
        {
            if (canvas != null)
                canvas.enabled = true;
        }

        _hiddenCanvases.Clear();
    }

    // 화면 위에 그리는 루트 캔버스 중 켜져 있는 것을 끄고 기억해 둔다
    private void HideHud()
    {
        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas || !canvas.enabled || canvas.renderMode == RenderMode.WorldSpace)
                continue;

            canvas.enabled = false;
            _hiddenCanvases.Add(canvas);
        }
    }

    // 보스 첫 등장 연출은 보스 코드가 직접 시작한다. 보스 담당이 이 관리자로 옮기기 전까지 재생 여부만 읽는다
    private static bool IsExternalPlaying()
    {
        return BossIntroCinematic.Instance != null && BossIntroCinematic.Instance.IsPlaying;
    }
}
