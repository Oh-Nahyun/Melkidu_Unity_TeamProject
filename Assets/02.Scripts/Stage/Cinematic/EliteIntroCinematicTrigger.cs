using System;
using System.Collections.Generic;
using UnityEngine;

// 엘리트 등장 연출을 게임 흐름에 연결한다 (연출 본체는 엘리트 담당의 EliteIntroDirector).
// 구역(BattleZone)이 엘리트를 내보내면 CinematicManager에 연출을 요청한다. 엘리트는 웨이브의 잡몹을 모두 잡은 뒤 나온다
// (StageWaveData의 엘리트 등장 조건 = 남은 잡몹 0. 연출 연결 메뉴가 맞춘다). 밟힐 잡몹이 없으면 디렉터가 연출용으로 하나 꺼낸다.
// 엘리트 HP바는 연출 중 포효하는 순간에 띄우도록 EliteReadyForHud를 보낸다(연출을 못 하면 바로 보낸다).
// 엘리트 격노 연출(EliteRageCinematic)은 엘리트 코드가 직접 시작하므로, 엘리트가 나올 때 재생 여부만 CinematicManager에 등록해
// 연출 중으로 치게 한다. 엘리트가 쓰러지거나 구역이 되돌려지면 뺀다. 엘리트 담당이 PlayImmediately로 옮기면 이 등록은 지운다.
// 웨이브 · 엘리트 코드는 고치지 않는다.
public class EliteIntroCinematicTrigger : MonoBehaviour
{
    [Tooltip("비워 두면 씬에서 찾는다")]
    [SerializeField] private EliteIntroDirector _director;

    [Tooltip("비워 두면 PlayerHealth로 찾는다")]
    [SerializeField] private Transform _player;

    private readonly Dictionary<GameObject, Func<bool>> _rageChecks = new Dictionary<GameObject, Func<bool>>();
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
        EliteRageCinematic rage = elite.RageCinematic;
        if (rage == null || CinematicManager.Instance == null || _rageChecks.ContainsKey(instance))
            return;

        Func<bool> isPlaying = () => rage != null && rage.IsPlaying;
        _rageChecks.Add(instance, isPlaying);
        CinematicManager.Instance.RegisterExternal(isPlaying);
    }

    private void UnregisterRage(GameObject instance)
    {
        if (instance == null || !_rageChecks.TryGetValue(instance, out Func<bool> isPlaying))
            return;

        _rageChecks.Remove(instance);
        if (CinematicManager.Instance != null)
            CinematicManager.Instance.UnregisterExternal(isPlaying);
    }

    private void UnregisterAllRage()
    {
        if (CinematicManager.Instance != null)
        {
            foreach (Func<bool> isPlaying in _rageChecks.Values)
                CinematicManager.Instance.UnregisterExternal(isPlaying);
        }

        _rageChecks.Clear();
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

        // 디렉터가 직접 조작을 막고 레터박스를 띄운다. 엘리트 HP바는 포효 때 떠야 하므로 HUD는 숨기지 않는다
        public bool LocksPlayerInput => false;
        public bool HidesHud => false;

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
}
