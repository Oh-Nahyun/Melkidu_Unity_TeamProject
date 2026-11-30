using System.Collections.Generic;
using UnityEngine;

public class BossPatternSelector
{
    /// <summary>
    /// 페이즈별 사용할 수 있는 1페이즈 패턴 목록
    /// </summary>
    private BossPatternDataSO[] _phase1Patterns;

    /// <summary>
    /// 페이즈별 사용할 수 있는 2페이즈 패턴 목록
    /// </summary>
    private BossPatternDataSO[] _phase2Patterns;

    /// <summary>
    /// 패턴별 다시 쓸 수 있는 시각
    /// </summary>
    private Dictionary<BossPatternDataSO, float> _readyTimes = new Dictionary<BossPatternDataSO, float>();

    /// <summary>
    /// 이번 선택의 후보 목록
    /// </summary>
    private List<BossPatternDataSO> _candidates = new List<BossPatternDataSO>();

    /// <summary>
    /// 마지막으로 사용한 패턴
    /// </summary>
    private BossPatternDataSO _lastPattern;

    public BossPatternSelector(BossPatternDataSO[] phase1Patterns, BossPatternDataSO[] phase2Patterns)
    {
        _phase1Patterns = (phase1Patterns != null) ? phase1Patterns : new BossPatternDataSO[0];
        _phase2Patterns = (phase2Patterns != null) ? phase2Patterns : new BossPatternDataSO[0];
    }

    // canStart 가 false 를 돌려주는 패턴 (예: 회피 대기 시간 중인 회피로 시작하는 패턴)은 후보에서 뺀다
    public BossPatternDataSO SelectPattern(BossPhase phase, float distanceToPlayer, System.Predicate<BossPatternDataSO> canStart)
    {
        _candidates.Clear();

        BossPatternDataSO[] patterns = (phase == BossPhase.Phase1) ? _phase1Patterns : _phase2Patterns;

        foreach (BossPatternDataSO pattern in patterns)
        {
            if (IsAvailable(pattern, distanceToPlayer) && (canStart == null || canStart(pattern)))
            {
                _candidates.Add(pattern);
            }
        }

        if (_candidates.Count > 1)
        {
            _candidates.Remove(_lastPattern);
        }

        return ChoosePatternByWeight();
    }

    public BossPatternDataSO SelectApproachPattern(BossPatternDataSO[] approachPatterns)
    {
        _candidates.Clear();

        if (approachPatterns == null) return null;

        foreach (BossPatternDataSO pattern in approachPatterns)
        {
            if (pattern != null && pattern.Weight > 0 && IsReady(pattern))
            {
                _candidates.Add(pattern);
            }
        }

        if (_candidates.Count == 0)
        {
            foreach (BossPatternDataSO pattern in approachPatterns)
            {
                if (pattern != null && pattern.Weight > 0)
                {
                    _candidates.Add(pattern);
                }
            }
        }

        if (_candidates.Count > 1)
        {
            _candidates.Remove(_lastPattern);
        }

        return ChoosePatternByWeight();
    }

    public bool IsReady(BossPatternDataSO pattern)
    {
        if (pattern == null) return false;

        return !_readyTimes.TryGetValue(pattern, out float readyTime) || Time.time >= readyTime;
    }

    public void SetPatternUsed(BossPatternDataSO pattern)
    {
        if (pattern == null) return;

        _readyTimes[pattern] = Time.time + pattern.Cooldown;
        _lastPattern = pattern;
    }

    public void ResetPatternData()
    {
        _readyTimes.Clear();
        _lastPattern = null;
    }

    private bool IsAvailable(BossPatternDataSO pattern, float distanceToPlayer)
    {
        if (pattern == null) return false;
        if (pattern.Weight <= 0) return false;
        if (distanceToPlayer < pattern.MinDistance || distanceToPlayer > pattern.MaxDistance) return false;
        if (_readyTimes.TryGetValue(pattern, out float readyTime) && Time.time < readyTime) return false;

        return true;
    }

    private BossPatternDataSO ChoosePatternByWeight()
    {
        int totalWeight = 0;

        foreach (BossPatternDataSO candidate in _candidates)
        {
            totalWeight += candidate.Weight;
        }

        if (totalWeight <= 0) return null;

        int roll = Random.Range(0, totalWeight);

        foreach (BossPatternDataSO candidate in _candidates)
        {
            roll -= candidate.Weight;

            if (roll < 0) return candidate;
        }

        return null;
    }
}