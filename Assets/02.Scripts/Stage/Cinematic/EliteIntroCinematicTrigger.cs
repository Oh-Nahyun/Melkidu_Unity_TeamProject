using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

// 엘리트 등장 연출을 게임 흐름에 연결한다
public class EliteIntroCinematicTrigger : MonoBehaviour
{
    // 건너뛴 뒤 남은 검은 막을 걷는 시간 (초). 화면은 건너뛰기 페이드 인이 밝히므로 바로 걷는다
    private const float SkipClearFadeDuration = 0.01f;
    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField] private EliteIntroDirector _director;

    [Tooltip("비워 두면 PlayerHealth로 찾는다")]
    [SerializeField] private Transform _player;

    [Header("엘리트 단독 웨이브")]
    [Tooltip("구역별 웨이브 설정. 다음 웨이브가 엘리트만 나오는 웨이브인지 알려고 쓴다 (연출 연결 메뉴가 채운다)")]
    [SerializeField] private ZoneWaves[] _zoneWaves;

    [Tooltip("앞 웨이브를 다 잡은 뒤 화면이 어두워지기 시작할 때까지 (초, 실제 시간). 이 동안도 모두 대기한다")]
    [SerializeField, Min(0f)] private float _leadInDelay = 1f;

    [Tooltip("등장 연출 앞에서 화면이 검게 덮이는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0.01f)] private float _leadInFadeOutDuration = 0.6f;

    [Tooltip("검은 화면에서 등장 연출이 밝아지는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0.01f)] private float _introFadeInDuration = 0.6f;

    [Tooltip("등장 연출 끝 무렵 화면이 검게 덮이는 시간 (초, 실제 시간)")]
    [SerializeField, Min(0.01f)] private float _introEndFadeOutDuration = 0.4f;

    [Tooltip("게임 화면이 다시 밝아지는 시간 (초, 실제 시간). 다 밝아지면 플레이어와 엘리트가 움직인다")]
    [SerializeField, Min(0.01f)] private float _resumeFadeInDuration = 0.8f;

    [Tooltip("검은 화면에서 엘리트가 나오기를 기다리는 최대 시간 (초, 실제 시간). 넘으면 그냥 밝힌다")]
    [SerializeField, Min(0.1f)] private float _leadInMaxWait = 8f;

    private BattleZone[] _battleZones;
    private readonly List<Action<int>> _waveClearedHandlers = new List<Action<int>>();
    private Coroutine _leadInRoutine;
    private bool _isLeadingIn;
    private bool _isWaitingForIntro;
    private Action _startIntroWhenBlack;
    private EliteIntroCinematic _activeIntro;

    // 엘리트 HP바를 띄울 때가 됐다
    public event Action<EliteRig> EliteReadyForHud;

    private void Awake()
    {
        if (_director == null)
            _director = FindAnyObjectByType<EliteIntroDirector>();

        if (_player == null)
        {
            PlayerHealth health = FindAnyObjectByType<PlayerHealth>();
            if (health != null)
                _player = health.transform;
        }

        var zones = new List<BattleZone>();
        foreach (WaveStartArea area in FindObjectsByType<WaveStartArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            BattleZone zone = area.GetComponent<BattleZone>();
            if (zone != null)
                zones.Add(zone);
        }

        _battleZones = zones.ToArray();
    }

    private void OnEnable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            zone.OnEliteAppeared += HandleEliteAppeared;
            zone.OnZoneReset += CancelLeadIn;
        }

        _waveClearedHandlers.Clear();
        if (_zoneWaves == null)
            return;

        foreach (ZoneWaves entry in _zoneWaves)
        {
            if (entry.Zone == null || entry.WaveData == null)
            {
                _waveClearedHandlers.Add(null);
                continue;
            }

            StageWaveData waveData = entry.WaveData;
            Action<int> handler = clearedNumber => HandleWaveCleared(waveData, clearedNumber);
            entry.Zone.OnWaveCleared += handler;
            _waveClearedHandlers.Add(handler);
        }
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            if (zone == null)
                continue;

            zone.OnEliteAppeared -= HandleEliteAppeared;
            zone.OnZoneReset -= CancelLeadIn;
        }

        for (int i = 0; i < _waveClearedHandlers.Count; i++)
        {
            Action<int> handler = _waveClearedHandlers[i];
            if (handler != null && i < _zoneWaves.Length && _zoneWaves[i].Zone != null)
                _zoneWaves[i].Zone.OnWaveCleared -= handler;
        }

        _waveClearedHandlers.Clear();
        CancelLeadIn();
    }

    private void Update()
    {
        _activeIntro?.Tick();
    }

    // 끝난 웨이브 다음이 엘리트 단독 웨이브면, 지금부터 모두 대기시키고 화면을 검게 덮는다
    private void HandleWaveCleared(StageWaveData waveData, int clearedNumber)
    {
        if (!IsSoloEliteWave(waveData, clearedNumber) || CinematicManager.Instance == null || _isLeadingIn)
            return;

        _leadInRoutine = StartCoroutine(LeadIn());
    }

    // 웨이브 번호(1부터) clearedNumber 다음 웨이브가 잡몹 없이 엘리트만 나오는지
    private static bool IsSoloEliteWave(StageWaveData waveData, int clearedNumber)
    {
        if (clearedNumber < 1 || clearedNumber >= waveData.WaveCount)
            return false;

        WaveSettings next = waveData.Waves[clearedNumber];
        return next != null && next.TotalMobs == 0 && next.Elite.Enabled;
    }

    // 대기 → 페이드 아웃 → 검은 화면에서 등장 연출을 기다린다
    private IEnumerator LeadIn()
    {
        CinematicManager manager = CinematicManager.Instance;
        _isLeadingIn = true;
        manager.HoldActors();

        yield return new WaitForSecondsRealtime(_leadInDelay);

        manager.FadeScreen(1f, _leadInFadeOutDuration);
        while (!manager.IsScreenBlack)
            yield return null;

        _isWaitingForIntro = true;
        Action startIntro = _startIntroWhenBlack;
        _startIntroWhenBlack = null;
        startIntro?.Invoke();

        float giveUpTime = Time.unscaledTime + _leadInMaxWait;
        while (_isWaitingForIntro && Time.unscaledTime < giveUpTime)
            yield return null;

        _leadInRoutine = null;
        if (_isWaitingForIntro)
            Resume();
    }

    // 등장 연출이 앞 화면 전환을 이어받는다
    private void TakeOverLeadIn(Action startIntro)
    {
        if (_isWaitingForIntro)
        {
            _isWaitingForIntro = false;
            startIntro();
        }
        else
        {
            // 화면이 다 덮이기 전에 엘리트가 나왔으면 그동안 제자리에 세워 둔다
            CinematicManager.Instance.ReapplyHold();
            _startIntroWhenBlack = () =>
            {
                _isWaitingForIntro = false;
                startIntro();
            };
        }
    }

    // 게임 화면으로 밝힌다
    private void Resume()
    {
        _isWaitingForIntro = false;
        CinematicManager manager = CinematicManager.Instance;
        if (manager == null)
        {
            _isLeadingIn = false;
            return;
        }

        manager.ReapplyHold();
        manager.FadeScreen(0f, _resumeFadeInDuration, () =>
        {
            _isLeadingIn = false;
            manager.ReleaseActors();
        });
    }

    // 등장 연출이 끝났다: 검은 막이 다 덮이기를 기다렸다가(끝 무렵 덮기 시작한다) 게임 화면으로 밝힌다
    private void ResumeWhenBlack(float fadeOutDuration)
    {
        CinematicManager manager = CinematicManager.Instance;
        if (manager == null || manager.IsScreenBlack)
        {
            Resume();
            return;
        }

        manager.ReapplyHold();
        manager.FadeScreen(1f, fadeOutDuration, Resume);
    }

    // 등장 연출을 건너뛰었다: 건너뛰기 페이드 인이 화면을 밝히고 모두를 잠시 세워 두므로 붙잡은 것만 놓는다
    private void FinishTransitionAfterSkip()
    {
        _isLeadingIn = false;
        CinematicManager manager = CinematicManager.Instance;
        if (manager == null)
            return;

        // 끝 무렵 검게 덮기(Tick)가 시작된 뒤에 건너뛰면 검은 막이 그대로 남아 화면이 돌아오지 않으므로 걷는다
        manager.FadeScreen(0f, SkipClearFadeDuration);
        manager.ReleaseActors();
    }

    // 구역 재시작 · 비활성: 붙잡은 것을 풀고 화면을 밝힌다
    private void CancelLeadIn()
    {
        if (_leadInRoutine != null)
        {
            StopCoroutine(_leadInRoutine);
            _leadInRoutine = null;
        }

        _startIntroWhenBlack = null;
        _isWaitingForIntro = false;
        if (!_isLeadingIn)
            return;

        _isLeadingIn = false;
        CinematicManager manager = CinematicManager.Instance;
        if (manager == null)
            return;

        manager.FadeScreen(0f, _resumeFadeInDuration);
        manager.ReleaseActors();
    }

    private void HandleEliteAppeared(GameObject instance)
    {
        EliteRig elite = instance.GetComponentInChildren<EliteRig>();
        if (elite == null)
            return;

        if (_director == null || _player == null || CinematicManager.Instance == null)
        {
            EliteReadyForHud?.Invoke(elite);
            return;
        }

        CinematicManager.Instance.Request(new EliteIntroCinematic(this, elite));
    }

    // 지금 살아 있는 잡몹 (밟힐 잡몹 후보)
    private static List<NormalMonster> CollectAliveMobs()
    {
        var mobs = new List<NormalMonster>();
        foreach (NormalMonster mob in FindObjectsByType<NormalMonster>(FindObjectsSortMode.None))
        {
            if (!mob.IsDead)
                mobs.Add(mob);
        }

        return mobs;
    }

    // 엘리트 한 마리의 등장 연출
    private sealed class EliteIntroCinematic : ICinematic
    {
        // 건너뛸 때 Timeline을 끝에서 이만큼(초) 앞으로 넘긴다
        private const double SkipEndMargin = 0.05;

        private readonly EliteIntroCinematicTrigger _owner;
        private readonly EliteRig _elite;
        private Action _onFinished;
        private bool _hasSentHud;
        private bool _hasSkipped;
        private bool _usesTransition;
        private bool _hasStartedEndFade;
        private PlayableDirector _timeline;

        public EliteIntroCinematic(EliteIntroCinematicTrigger owner, EliteRig elite)
        {
            _owner = owner;
            _elite = elite;
        }

        public string Name => "엘리트 등장";

        // 디렉터가 직접 조작을 막고 레터박스를 띄운다
        public bool LocksPlayerInput => false;
        public bool HidesHud => true;

        // 디렉터가 리그를 재생하는 동안만 건너뛸 수 있다
        public bool CanSkip => !_hasSkipped && _onFinished != null && _owner._director != null && _owner._director.IsPlaying;

        public void Play(Action onFinished)
        {
            _onFinished = onFinished;

            // 엘리트 단독 웨이브면 앞 화면 전환이 검게 덮은 뒤에 시작한다
            _usesTransition = _owner._isLeadingIn;
            if (_usesTransition)
                _owner.TakeOverLeadIn(StartDirector);
            else
                StartDirector();
        }

        // 화면 전환을 쓰면 연출 끝 무렵 다시 검게 덮는다
        public void Tick()
        {
            if (!_usesTransition || _hasStartedEndFade || _hasSkipped || _timeline == null)
                return;

            // 리그가 Timeline을 실제로 틀기 전(에셋이 아직 없거나 멈춰 있음)에는 남은 시간을 믿을 수 없다
            if (_timeline.playableAsset == null || _timeline.state != PlayState.Playing)
                return;

            if (_timeline.duration - _timeline.time > _owner._introEndFadeOutDuration)
                return;

            _hasStartedEndFade = true;
            CinematicManager manager = CinematicManager.Instance;
            if (manager != null)
                manager.FadeScreen(1f, _owner._introEndFadeOutDuration);
        }

        private void StartDirector()
        {
            EliteIntroDirector director = _owner._director;

            // 줄을 서는 동안 엘리트가 죽었거나 구역이 되돌려져 사라졌으면 건너뛴다
            if (_elite == null || _elite.IsDead || director == null)
            {
                Complete();
                return;
            }

            director.RoarStarted += HandleRoarStarted;
            director.Finished += HandleFinished;
            director.Play(_elite, CollectAliveMobs(), _owner._player);

            // 디렉터가 재생하지 못했으면(Timeline · 리그 없음 등) 바로 끝낸다
            if (!director.IsPlaying)
            {
                Complete();
                return;
            }

            _owner._activeIntro = this;
            if (!_usesTransition)
                return;

            EliteIntroRig rig = FindAnyObjectByType<EliteIntroRig>();
            if (rig != null)
                rig.TryGetComponent(out _timeline);

            CinematicManager manager = CinematicManager.Instance;
            if (manager != null)
                manager.FadeScreen(0f, _owner._introFadeInDuration);
        }

        // 연출 리그의 Timeline을 끝 직전으로 넘긴다
        public void Skip()
        {
            EliteIntroRig rig = FindAnyObjectByType<EliteIntroRig>();
            if (_hasSkipped || rig == null || !rig.TryGetComponent(out PlayableDirector timeline))
                return;

            _hasSkipped = true;
            timeline.time = Math.Max(timeline.time, timeline.duration - SkipEndMargin);
        }

        private void HandleRoarStarted(EliteRig elite)
        {
            if (elite == _elite)
                SendHud();
        }

        private void HandleFinished(EliteRig elite)
        {
            if (elite == _elite)
                Complete();
        }

        private void SendHud()
        {
            if (_hasSentHud || _elite == null)
                return;

            _hasSentHud = true;
            _owner.EliteReadyForHud?.Invoke(_elite);
        }

        private void Complete()
        {
            EliteIntroDirector director = _owner._director;
            if (director != null)
            {
                director.RoarStarted -= HandleRoarStarted;
                director.Finished -= HandleFinished;
            }

            if (_owner._activeIntro == this)
                _owner._activeIntro = null;

            SendHud();
            Action onFinished = _onFinished;
            _onFinished = null;
            onFinished?.Invoke();

            // 화면 전환: 검은 화면이 다 덮이면 게임 화면으로 밝히고, 다 밝아지면 모두 풀어 준다.
            if (!_usesTransition)
                return;

            if (_hasSkipped)
            {
                _owner.FinishTransitionAfterSkip();
                return;
            }

            _owner.ResumeWhenBlack(_owner._introEndFadeOutDuration);
        }
    }

    // 구역과 그 구역이 쓰는 웨이브 설정
    [Serializable]
    private struct ZoneWaves
    {
        public BattleZone Zone;
        public StageWaveData WaveData;

        public ZoneWaves(BattleZone zone, StageWaveData waveData)
        {
            Zone = zone;
            WaveData = waveData;
        }
    }
}
