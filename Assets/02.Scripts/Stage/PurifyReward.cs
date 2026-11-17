using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 구역을 정화(모든 적 처치)하면 보상을 준다. 정화 연출이 끝날 즈음 체력을 전부 회복하고(회색 체력 포함),
// 정화 보상 화면이 띄울 수 있게 RewardGiven(구역별 스토리 문구 중 무작위 한 줄)을 보낸다. 기술 해금은 무기 고유 기술이 생기면 여기에 더한다.
// 보스 구역은 넣지 않는다(보스 처치는 게임 클리어).
public class PurifyReward : MonoBehaviour
{
    // 보상을 주는 구역과, 그 구역을 정화한 뒤 보여 줄 스토리 문구 후보
    [Serializable]
    private class ZoneReward
    {
        // 보상을 주는 구역
        [SerializeField] private BattleZone _zone;

        // 정화 화면 제목 아래에 띄울 스토리 문구 후보. 정화할 때마다 하나를 무작위로 고른다
        [SerializeField] private string[] _storyLines;

        public BattleZone Zone => _zone;
        // 후보 중 하나를 무작위로 고른다. 후보가 없으면 빈 문자열
        public string PickStoryLine()
        {
            if (_storyLines == null || _storyLines.Length == 0)
                return string.Empty;

            return _storyLines[UnityEngine.Random.Range(0, _storyLines.Length)];
        }
    }

    // 회복시킬 플레이어. 비어 있으면 씬에서 찾는다
    [SerializeField] private PlayerHealth _playerHealth;

    [SerializeField] private ZoneReward[] _zoneRewards;

    // 정화한 뒤 보상을 줄 때까지 기다리는 시간 (초, 실제 시간). 정화 연출(약 2초)이 끝난 뒤에 주기 위해서다
    [SerializeField] private float _rewardDelay = 2.5f;

    private readonly HashSet<BattleZone> _rewardedZones = new HashSet<BattleZone>();
    private Coroutine _rewardRoutine;

    // 보상을 준 뒤 보낸다. 그 구역의 스토리 한 줄을 함께 보낸다
    public event Action<string> RewardGiven;

    private void Awake()
    {
        if (_playerHealth == null)
            _playerHealth = FindAnyObjectByType<PlayerHealth>();
    }

    private void OnEnable()
    {
        foreach (ZoneReward reward in _zoneRewards)
        {
            if (reward.Zone != null)
                reward.Zone.OnZoneCleared += HandleZoneCleared;
        }
    }

    private void OnDisable()
    {
        foreach (ZoneReward reward in _zoneRewards)
        {
            if (reward.Zone != null)
                reward.Zone.OnZoneCleared -= HandleZoneCleared;
        }

        if (_rewardRoutine != null)
        {
            StopCoroutine(_rewardRoutine);
            _rewardRoutine = null;
        }
    }

    // 어느 구역이 정화됐는지는 이벤트가 알려 주지 않으므로, 클리어된 구역 중 아직 보상하지 않은 것을 찾는다
    private void HandleZoneCleared()
    {
        if (_rewardRoutine != null)
            return;

        _rewardRoutine = StartCoroutine(GiveRewardAfterDelay(FindClearedStoryLine()));
    }

    private string FindClearedStoryLine()
    {
        foreach (ZoneReward reward in _zoneRewards)
        {
            if (reward.Zone == null || !reward.Zone.IsCleared || _rewardedZones.Contains(reward.Zone))
                continue;

            _rewardedZones.Add(reward.Zone);
            return reward.PickStoryLine();
        }

        return string.Empty;
    }

    // 정화 연출이 게임 속도를 늦추므로 실제 시간으로 기다린다
    private IEnumerator GiveRewardAfterDelay(string storyLine)
    {
        yield return new WaitForSecondsRealtime(_rewardDelay);

        _rewardRoutine = null;
        if (_playerHealth == null || _playerHealth.IsDead)
            yield break;

        RestoreHealth();
        RewardGiven?.Invoke(storyLine);
    }

    // 체력을 최대로 채우고 회색 체력을 비운다.
    // 전용 회복 함수가 생기기 전까지는 같은 일을 하는 PlayerHealth.Revive를 쓴다(짧은 무적이 함께 붙는다)
    private void RestoreHealth()
    {
        _playerHealth.Revive();
    }
}
