// 판정보다 먼저 재생해야 하는 땅 속성 효과(돌이 모이는 시전 효과 등) 예약.
// 효과의 선행 시간(VfxLeadTime)만큼 앞서 재생하고, 판정이 열릴 때 같은 효과를 한 번 더 띄우지 않게 알려 준다.
public class EliteVfxLeadCue
{
    private readonly EliteRig _rig;
    private readonly EliteAttackStates _states;
    private readonly EliteHitTimeline _timeline;
    private readonly EliteAttackEffects _effects;

    private bool _isArmed;

    // 트리거만 넣은 프레임과 공격이 끝난 뒤를 구분한다.
    private bool _hasEnteredState;

    private int _nextHitIndex;

    // 다음 판정의 효과를 미리 재생했는지. 판정이 열릴 때 한 번 읽고 지운다.
    private bool _hasPlayedEarly;

    public EliteVfxLeadCue(
        EliteRig rig,
        EliteAttackStates states,
        EliteHitTimeline timeline,
        EliteAttackEffects effects
    )
    {
        _rig = rig;
        _states = states;
        _timeline = timeline;
        _effects = effects;
    }

    public void Arm()
    {
        _isArmed = true;
        _hasEnteredState = false;
        _nextHitIndex = 0;
        _hasPlayedEarly = false;
    }

    public void Disarm()
    {
        _isArmed = false;
        _hasPlayedEarly = false;
    }

    // 이번 판정의 효과를 미리 재생했으면 true 를 돌려주고 표시를 지운다.
    public bool ConsumePlayedEarly()
    {
        bool played = _hasPlayedEarly;
        _hasPlayedEarly = false;
        return played;
    }

    public void Tick()
    {
        if (!_isArmed)
        {
            return;
        }

        if (_rig.IsDead)
        {
            Disarm();
            return;
        }

        EliteAttackData attack = _states.Resolve(out int stateHash);
        if (attack == null)
        {
            // 공격 상태에 들어갔다가 나왔으면 끝난 공격이다. 아직 들어가기 전이면 기다린다.
            if (_hasEnteredState)
            {
                Disarm();
            }

            return;
        }

        _hasEnteredState = true;

        if (attack.ElementVfx == null || attack.VfxLeadTime <= 0f)
        {
            _isArmed = false;
            return;
        }

        if (!_timeline.TryGetPlayback(stateHash, out float[] hitTimes, out float now, out float playbackSpeed))
        {
            return;
        }

        if (_nextHitIndex >= hitTimes.Length)
        {
            _isArmed = false;
            return;
        }

        float remaining = (hitTimes[_nextHitIndex] - now) / playbackSpeed;
        if (remaining > attack.VfxLeadTime)
        {
            return;
        }

        _nextHitIndex++;

        // 이미 판정 시각이 지났으면 판정이 열릴 때 재생하도록 둔다.
        if (remaining > 0f)
        {
            _effects.PlayElementVfx(attack);
            _hasPlayedEarly = true;
        }
    }
}
