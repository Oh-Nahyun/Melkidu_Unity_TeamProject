// 타격 직전 무기 번쩍임 예약 (패링 전조). 번쩍임 길이만큼 앞서 시작해 공격이 플레이어에게 맞는 순간에 끝난다.
// 기획: 맞는 순간이 패링을 누른 뒤 0.2초 안이면 패링이므로, 번쩍이는 동안 누르면 패링된다.
// 맞는 순간은 다음 프레임에 판정되므로 번쩍임 길이(EliteWeaponGlow, 0.15초)는 0.2초보다 조금 짧게 둔다.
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

        if (!_timeline.TryGetPlayback(
                stateHash, out float[] hitTimes, out float[] offTimes, out float now, out float playbackSpeed))
        {
            return;
        }

        if (_nextHitIndex >= hitTimes.Length)
        {
            _isArmed = false;
            return;
        }

        // 투사체는 날아가다 닿기 직전에 투사체가 직접 번쩍이므로 낫은 번쩍이지 않는다.
        int hitIndex = _nextHitIndex;
        if (!attack.TryGetContactTime(hitIndex, hitTimes[hitIndex], offTimes[hitIndex], out float contactTime))
        {
            _nextHitIndex++;
            return;
        }

        float remaining = (contactTime - now) / playbackSpeed;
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
