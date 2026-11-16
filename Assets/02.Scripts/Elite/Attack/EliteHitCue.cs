// 타격 직전 무기 번쩍임 예약. 번쩍임 길이만큼 앞서 시작해 번쩍임이 끝나는 순간 판정이 열린다.
public class EliteHitCue
{
    private readonly EliteRig _rig;
    private readonly EliteAttackStates _states;
    private readonly EliteHitTimeline _timeline;
    private readonly EliteAttackEffects _effects;

    private bool _isArmed;

    // 트리거만 넣은 프레임과 공격이 끝난 뒤를 구분한다.
    private bool _hasEnteredState;

    private int _nextHitIndex;

    public EliteHitCue(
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
    }

    public void Disarm()
    {
        _isArmed = false;
    }

    public void Tick()
    {
        if (!_isArmed)
        {
            return;
        }

        EliteWeaponGlow glow = _rig.WeaponGlow;
        if (glow == null || _rig.IsDead)
        {
            _isArmed = false;
            return;
        }

        EliteAttackData attack = _states.Resolve(out int stateHash);
        if (attack == null)
        {
            // 공격 상태에 들어갔다가 나왔으면 끝난 공격이다. 아직 들어가기 전이면 기다린다.
            if (_hasEnteredState)
            {
                _isArmed = false;
            }

            return;
        }

        _hasEnteredState = true;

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
        if (remaining > glow.FlashDuration)
        {
            return;
        }

        _nextHitIndex++;

        if (remaining > 0f)
        {
            glow.Flash(attack.UsesDangerWarning, _effects.GetAnchor(attack.VfxSource));
        }
    }
}
