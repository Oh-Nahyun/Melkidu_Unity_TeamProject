using UnityEngine;

// 일반 몬스터의 피격 경직 시간과 무한 경직 방지를 관리한다. NormalMonsterAI가 하나씩 갖는다.
// - 경직 한 번은 NormalMonsterStat.HitStaggerDuration 동안이다. 경직 중에 또 맞으면 그때부터 다시 센다.
// - 경직이 풀린 뒤 StaggerChainGracePeriod 안에 다시 경직되면 이어진 경직으로 본다.
// - 이어진 경직이 MaxContinuousStaggerDuration에 닿으면 거기서 경직을 끝내고, StaggerImmunityDuration 동안 경직되지 않는다.
// 경직 면역은 피해 면역이 아니다. 피해는 그대로 들어가고 경직만 걸리지 않는다. 넉백·그로기는 이 규칙과 상관없다.
// 시각은 호출하는 쪽이 Time.time으로 넘긴다.
public class NormalMonsterStagger
{
    private readonly NormalMonsterStat _stat;

    // 지금 경직 중이면 true.
    private bool _isStaggered;

    // 이어진 경직이 시작된 시각.
    private float _chainStartTime;

    // 지금 경직이 끝나는 시각. _isStaggered가 true일 때만 의미가 있다.
    private float _staggerEndTime;

    // 마지막 경직이 실제로 끝난 시각. 이어진 경직인지 판단하는 데 쓴다.
    private float _lastStaggerEndTime;

    // 이 시각 전까지는 경직되지 않는다.
    private float _immuneUntil;

    public NormalMonsterStagger(NormalMonsterStat stat)
    {
        _stat = stat;
        Reset();
    }

    // 지금 경직이 끝나는 시각. Hit 상태가 경직을 풀 때를 판단하는 데 쓴다.
    public float StaggerEndTime => _staggerEndTime;

    // 풀에서 다시 꺼낼 때처럼 처음 상태로 되돌린다. 이전 경직 기록과 면역이 남지 않는다.
    public void Reset()
    {
        _isStaggered = false;
        _chainStartTime = 0f;
        _staggerEndTime = 0f;
        _lastStaggerEndTime = float.NegativeInfinity;
        _immuneUntil = float.NegativeInfinity;
    }

    // 경직을 시작한다. 경직 면역 중이면 시작하지 않고 false를 돌려준다.
    // 경직 중에 다시 호출하면 지금부터 경직 시간을 다시 센다. 단, 이어진 경직 한도를 넘지 않는다.
    public bool TryBegin(float now)
    {
        if (now < _immuneUntil)
            return false;

        // 1. 경직 중이거나, 풀린 지 유예 시간 안이면 이어진 경직이다. 아니면 새로 센다.
        bool isChained = _isStaggered || now - _lastStaggerEndTime <= _stat.StaggerChainGracePeriod;
        if (!isChained)
        {
            _chainStartTime = now;
        }

        // 2. 이어진 경직이 이미 한도에 닿았으면 경직하지 않고 면역을 시작한다.
        float chainLimitTime = _chainStartTime + _stat.MaxContinuousStaggerDuration;
        if (now >= chainLimitTime)
        {
            _isStaggered = false;
            StartImmunity(now);
            return false;
        }

        // 3. 경직 시간을 정한다. 한도를 넘는 부분은 잘라 낸다.
        _isStaggered = true;
        _staggerEndTime = Mathf.Min(now + _stat.HitStaggerDuration, chainLimitTime);
        return true;
    }

    // 경직이 끝났다고 알린다. 시간이 다 되었을 때뿐 아니라 넉백·그로기·사망으로 중간에 끊겼을 때도 Hit 상태가 호출한다.
    // 이어진 경직이 한도까지 갔으면 여기서 경직 면역을 시작한다.
    public void End(float now)
    {
        if (!_isStaggered)
            return;

        _isStaggered = false;
        _lastStaggerEndTime = Mathf.Min(now, _staggerEndTime);

        float chainLimitTime = _chainStartTime + _stat.MaxContinuousStaggerDuration;
        if (_lastStaggerEndTime >= chainLimitTime)
        {
            StartImmunity(_lastStaggerEndTime);
        }
    }

    // 경직 면역을 시작하고, 다음 경직은 새로 세도록 이어진 기록을 지운다.
    private void StartImmunity(float startTime)
    {
        _immuneUntil = startTime + _stat.StaggerImmunityDuration;
        _lastStaggerEndTime = float.NegativeInfinity;
    }
}
