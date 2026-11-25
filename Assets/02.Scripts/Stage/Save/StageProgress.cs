using System.Collections.Generic;
using UnityEngine;

// 게임 씬의 진행을 저장하고, 이어하기로 들어오면 저장된 진행을 되살린다 (SaveSystem).
// 저장 시점:
// - 튜토리얼을 마치고 훈련장을 나갈 때 (훈련장 StageZone.PlayerExited)
// - 구역을 정화할 때마다 (WaveStartArea.ZoneCleared, 스테이지 1 · 2)
// - 보스를 처치하면 게임이 끝난 것이므로 저장을 지운다 (BattleZone.OnBossDefeated를 구독만 한다)
// 이어하기 (타이틀에서 "이어서 하기"를 골라 SaveSystem.ContinueRequested가 켜져 있으면, 씬이 시작될 때):
// - 튜토리얼을 건너뛴다 (TrainingTutorial.End)
// - 정화한 구역은 웨이브가 다시 시작되지 않게 끄고(WaveStartArea.RestoreCleared), 부활 기준에도 넣는다(StageRespawn.RestoreCleared)
// - 마지막으로 정화한 구역 입구에서 시작한다. 하늘은 고요한 밤으로 맞추고(StageClearSequence.SetCalmImmediate),
//   빛무리가 그 구역 출구에서 다음 구역으로 안내한다(LightSwarmGuide.GuideFromCleared)
// - 플레이 기록(시간 · 패링 · 그로기 · 사망)을 이어서 센다 (PlayRecord.Restore)
// 체력 · 쌍검 게이지는 저장하지 않는다 (씬이 처음 시작할 때처럼 가득 찬 체력으로 시작한다).
// 연결 칸은 비워 두면 씬에서 찾는다. 씬에 하나만 둔다.
public class StageProgress : MonoBehaviour
{
    [SerializeField]
    private StageRespawn _respawn;

    [SerializeField]
    private PlayRecord _playRecord;

    [SerializeField]
    private TrainingTutorial _tutorial;

    [SerializeField]
    private LightSwarmGuide _guide;

    [SerializeField]
    private StageClearSequence _clearSequence;

    private readonly List<WaveStartArea> _areas = new List<WaveStartArea>();
    private BattleZone[] _battleZones;
    private StageZone _trainingZone;
    private SaveData _data = new SaveData();
    private bool _isGameCleared;

    private void Awake()
    {
        if (_respawn == null)
            _respawn = FindAnyObjectByType<StageRespawn>();

        if (_playRecord == null)
            _playRecord = FindAnyObjectByType<PlayRecord>();

        if (_tutorial == null)
            _tutorial = FindAnyObjectByType<TrainingTutorial>();

        if (_guide == null)
            _guide = FindAnyObjectByType<LightSwarmGuide>();

        if (_clearSequence == null)
            _clearSequence = FindAnyObjectByType<StageClearSequence>();

        _areas.AddRange(FindObjectsByType<WaveStartArea>(FindObjectsSortMode.None));
        _battleZones = FindObjectsByType<BattleZone>(FindObjectsSortMode.None);

        foreach (StageZone zone in FindObjectsByType<StageZone>(FindObjectsSortMode.None))
        {
            if (zone.ZoneId == StageZoneId.Tutorial)
            {
                _trainingZone = zone;
                break;
            }
        }
    }

    private void OnEnable()
    {
        foreach (WaveStartArea area in _areas)
            area.ZoneCleared += HandleZoneCleared;

        foreach (BattleZone zone in _battleZones)
            zone.OnBossDefeated += HandleBossDefeated;

        if (_trainingZone != null)
            _trainingZone.PlayerExited += HandleTrainingZoneExited;
    }

    private void OnDisable()
    {
        foreach (WaveStartArea area in _areas)
        {
            if (area != null)
                area.ZoneCleared -= HandleZoneCleared;
        }

        foreach (BattleZone zone in _battleZones)
        {
            if (zone != null)
                zone.OnBossDefeated -= HandleBossDefeated;
        }

        if (_trainingZone != null)
            _trainingZone.PlayerExited -= HandleTrainingZoneExited;
    }

    private void Start()
    {
        if (!SaveSystem.ContinueRequested)
            return;

        SaveSystem.ContinueRequested = false;
        if (SaveSystem.TryLoad(out SaveData saved))
            Continue(saved);
    }

    // ---------------- 이어하기 ----------------

    private void Continue(SaveData saved)
    {
        _data = saved;

        if (_tutorial != null)
            _tutorial.End();

        WaveStartArea lastArea = null;
        foreach (WaveStartArea area in _areas)
        {
            if (area.Zone == null || !saved.HasCleared(area.Zone.ZoneId))
                continue;

            area.RestoreCleared();
            if (lastArea == null || area.Zone.ZoneId > lastArea.Zone.ZoneId)
                lastArea = area;
        }

        // 마지막 구역을 맨 나중에 넣어 죽으면 그 구역 입구에서 되살아나게 한다
        if (_respawn != null)
        {
            foreach (WaveStartArea area in _areas)
            {
                if (area != lastArea && area.Zone != null && saved.HasCleared(area.Zone.ZoneId))
                    _respawn.RestoreCleared(area);
            }

            _respawn.RestoreCleared(lastArea);
            _respawn.PlaceAtEntrance(lastArea);
        }

        if (lastArea != null)
        {
            if (_clearSequence != null)
                _clearSequence.SetCalmImmediate();

            if (_guide != null)
                _guide.GuideFromCleared(lastArea);
        }

        if (_playRecord != null)
            _playRecord.Restore(new PlayResult(saved.PlaySeconds, saved.ParryCount, saved.GroggyCount, saved.DeathCount));
    }

    // ---------------- 저장 ----------------

    private void HandleTrainingZoneExited(StageZone zone)
    {
        if (_data.IsTutorialDone)
            return;

        _data.IsTutorialDone = true;
        Save();
    }

    private void HandleZoneCleared(WaveStartArea area)
    {
        if (area.Zone == null || area.Zone.ZoneId == StageZoneId.Boss)
            return;

        _data.IsTutorialDone = true;
        _data.AddCleared(area.Zone.ZoneId);
        Save();
    }

    private void HandleBossDefeated(GameObject boss)
    {
        _isGameCleared = true;
        SaveSystem.Delete();
    }

    private void Save()
    {
        if (_isGameCleared)
            return;

        if (_playRecord != null)
        {
            PlayResult record = _playRecord.Snapshot();
            _data.PlaySeconds = record.ClearSeconds;
            _data.ParryCount = record.ParryCount;
            _data.GroggyCount = record.GroggyCount;
            _data.DeathCount = record.DeathCount;
        }

        SaveSystem.Save(_data);
    }
}
