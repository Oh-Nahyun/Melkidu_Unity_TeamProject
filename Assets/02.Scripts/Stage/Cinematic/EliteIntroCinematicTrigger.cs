using System;
using System.Collections.Generic;
using UnityEngine;

// 엘리트 등장 연출을 게임 흐름에 연결한다 (연출 본체는 엘리트 담당의 EliteIntroDirector).
// 구역(BattleZone)이 엘리트를 내보내면 CinematicManager에 연출을 요청한다. 엘리트는 웨이브의 잡몹을 모두 잡은 뒤 나온다
// (StageWaveData의 엘리트 등장 조건 = 남은 잡몹 0. 연출 연결 메뉴가 맞춘다). 밟힐 잡몹이 없으면 디렉터가 연출용으로 하나 꺼낸다.
// 엘리트 HP바는 연출 중 포효하는 순간에 띄우도록 EliteReadyForHud를 보낸다(연출을 못 하면 바로 보낸다).
// 엘리트 격노 연출(EliteRageCinematic)은 엘리트 코드가 직접 시작하므로, 엘리트가 나올 때부터 지켜보다가 재생이 시작되면
// CinematicManager.PlayImmediately로 대신 알린다(연출 중으로 치고 HUD를 숨긴다). 재생이 끝나면 함께 끝낸다.
// 엘리트가 쓰러지거나 구역이 되돌려지면 지켜보기를 멈춘다. 엘리트 담당이 PlayImmediately로 옮기면 이 부분은 지운다.
// 등장 · 격노 연출 모두 HUD를 숨긴다. 엘리트 HP바는 포효 때 연결해 두고, 연출이 끝나 HUD가 돌아올 때 함께 보인다.
// 웨이브 · 엘리트 코드는 고치지 않는다.
public class EliteIntroCinematicTrigger : MonoBehaviour
{
    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField] private EliteIntroDirector _director;

    [Tooltip("비워 두면 PlayerHealth로 찾는다")]
    [SerializeField] private Transform _player;

    private readonly Dictionary<GameObject, EliteRageWatch> _rageWatches = new Dictionary<GameObject, EliteRageWatch>();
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
        {
            zone.OnEliteAppeared += HandleEliteAppeared;
            zone.OnEliteDefeated += HandleEliteDefeated;
            zone.OnZoneReset += HandleZoneReset;
        }
    }

    private void OnDisable()
    {
        foreach (BattleZone zone in _battleZones)
        {
            if (zone != null)
            {
                zone.OnEliteAppeared -= HandleEliteAppeared;
                zone.OnEliteDefeated -= HandleEliteDefeated;
                zone.OnZoneReset -= HandleZoneReset;
            }
        }

        UnregisterAllRage();
    }

    private void Update()
    {
        foreach (EliteRageWatch watch in _rageWatches.Values)
            watch.Tick();
    }

    private void HandleEliteAppeared(GameObject instance)
    {
        EliteRig elite = instance.GetComponentInChildren<EliteRig>();
        if (elite == null)
            return;

        RegisterRage(instance, elite);
        if (_director == null || _player == null || CinematicManager.Instance == null)
        {
            EliteReadyForHud?.Invoke(elite);
            return;
        }

        CinematicManager.Instance.Request(new EliteIntroCinematic(this, elite));
    }

    private void HandleEliteDefeated(GameObject instance)
    {
        UnregisterRage(instance);
    }

    private void HandleZoneReset()
    {
        UnregisterAllRage();
    }

    // ---------------- 격노 연출 등록 ----------------

    private void RegisterRage(GameObject instance, EliteRig elite)
    {
        if (elite.RageCinematic == null || _rageWatches.ContainsKey(instance))
            return;

        _rageWatches.Add(instance, new EliteRageWatch(elite.RageCinematic));
    }

    private void UnregisterRage(GameObject instance)
    {
        if (instance == null || !_rageWatches.TryGetValue(instance, out EliteRageWatch watch))
            return;

        _rageWatches.Remove(instance);
        watch.Stop();
    }

    private void UnregisterAllRage()
    {
        foreach (EliteRageWatch watch in _rageWatches.Values)
            watch.Stop();

        _rageWatches.Clear();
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
        private readonly EliteIntroCinematicTrigger _owner;
        private readonly EliteRig _elite;
        private Action _onFinished;
        private bool _hasSentHud;

        public EliteIntroCinematic(EliteIntroCinematicTrigger owner, EliteRig elite)
        {
            _owner = owner;
            _elite = elite;
        }

        public string Name => "엘리트 등장";

        // 디렉터가 직접 조작을 막고 레터박스를 띄운다. HUD는 연출 동안 숨긴다
        public bool LocksPlayerInput => false;
        public bool HidesHud => true;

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

    // 엘리트 한 마리의 격노 연출을 지켜보다가, 재생되는 동안 연출 관리자에 바로 재생 연출로 알린다
    private sealed class EliteRageWatch : ICinematic
    {
        private readonly EliteRageCinematic _rage;
        private Action _onFinished;

        public EliteRageWatch(EliteRageCinematic rage)
        {
            _rage = rage;
        }

        public string Name => "엘리트 격노";

        // 엘리트 코드가 직접 레터박스를 띄운다. 조작은 막지 않고 HUD만 숨긴다
        public bool LocksPlayerInput => false;
        public bool HidesHud => true;

        private bool IsActive => _onFinished != null;

        public void Play(Action onFinished)
        {
            _onFinished = onFinished;
        }

        // 격노가 시작되면 연출 관리자에 알리고, 끝나면 함께 끝낸다
        public void Tick()
        {
            bool isRagePlaying = _rage != null && _rage.IsPlaying;
            if (!IsActive && isRagePlaying && CinematicManager.Instance != null)
                CinematicManager.Instance.PlayImmediately(this);
            else if (IsActive && !isRagePlaying)
                Stop();
        }

        public void Stop()
        {
            Action onFinished = _onFinished;
            _onFinished = null;
            onFinished?.Invoke();
        }
    }
}
