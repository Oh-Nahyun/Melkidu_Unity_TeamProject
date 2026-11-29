using System.Collections.Generic;
using UnityEngine;

// 게임 씬의 진행을 저장하고, 이어하기로 들어오면 저장된 진행을 되살린다 (SaveSystem).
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
