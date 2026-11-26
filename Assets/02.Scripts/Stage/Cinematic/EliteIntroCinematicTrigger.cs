using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

// 엘리트 등장 연출을 게임 흐름에 연결한다 (연출 본체는 엘리트 담당의 EliteIntroDirector).
// 구역(BattleZone)이 엘리트를 내보내면 CinematicManager에 연출을 요청한다. 엘리트는 웨이브의 잡몹을 모두 잡은 뒤 나온다
// (StageWaveData의 엘리트 등장 조건 = 남은 잡몹 0. 연출 연결 메뉴가 맞춘다). 밟힐 잡몹이 없으면 디렉터가 연출용으로 하나 꺼낸다.
// 엘리트 HP바는 연출 중 포효하는 순간에 띄우도록 EliteReadyForHud를 보낸다(연출을 못 하면 바로 보낸다).
// 엘리트 격노 연출은 EliteRageCinematic이 직접 CinematicManager.PlayImmediately로 알린다(여기서는 다루지 않는다).
// 등장 연출은 ESC 두 번으로 건너뛸 수 있다(연출 리그의 Timeline을 끝 직전으로 넘겨 엘리트 담당 코드가 평소처럼 정리하게 한다).
// 등장 연출은 HUD를 숨긴다. 엘리트 HP바는 포효 때 연결해 두고, 연출이 끝나 HUD가 돌아올 때 함께 보인다.
// 웨이브 · 엘리트 코드는 고치지 않는다.
public class EliteIntroCinematicTrigger : MonoBehaviour
{
    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField] private EliteIntroDirector _director;

    [Tooltip("비워 두면 PlayerHealth로 찾는다")]
    [SerializeField] private Transform _player;

    private BattleZone[] _battleZones;

    // 엘리트 HP바를 띄울 때가 됐다 (연출 중 포효하는 순간, 연출을 못 하면 바로)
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
            zone.OnEliteAppeared += HandleEliteAppeared;
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            if (zone != null)
                zone.OnEliteAppeared -= HandleEliteAppeared;
        }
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

    // ---------------- 등장 연출 ----------------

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
        // 건너뛸 때 Timeline을 끝에서 이만큼(초) 앞으로 넘긴다. 마지막 자세를 몇 프레임 보여 준 뒤 스스로 끝나게 한다
        private const double SkipEndMargin = 0.05;

        private readonly EliteIntroCinematicTrigger _owner;
        private readonly EliteRig _elite;
        private Action _onFinished;
        private bool _hasSentHud;
        private bool _hasSkipped;

        public EliteIntroCinematic(EliteIntroCinematicTrigger owner, EliteRig elite)
        {
            _owner = owner;
            _elite = elite;
        }

        public string Name => "엘리트 등장";

        // 디렉터가 직접 조작을 막고 레터박스를 띄운다. HUD는 연출 동안 숨긴다
        public bool LocksPlayerInput => false;
        public bool HidesHud => true;

        // 디렉터가 리그를 재생하는 동안만 건너뛸 수 있다
        public bool CanSkip => !_hasSkipped && _onFinished != null && _owner._director != null && _owner._director.IsPlaying;

        public void Play(Action onFinished)
        {
            _onFinished = onFinished;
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
                Complete();
        }

        // 연출 리그의 Timeline을 끝 직전으로 넘긴다. 몇 프레임 뒤 Timeline이 끝나면 리그 · 디렉터가 평소처럼 정리하고 Finished를 보낸다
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

            SendHud();
            Action onFinished = _onFinished;
            _onFinished = null;
            onFinished?.Invoke();
        }
    }
}
