using UnityEngine;

// 엘리트 몬스터의 그로기 모션 처리와 세트4 격노(Rage) 전환·해제를 관리하는 클래스.
// 흐름: 그로기 종료 → 표효(무적, 색이 세트1 → 세트4 로 서서히 바뀜) → 격노 유지(땅 속성 오라) → 일정 시간 뒤 해제(오라가 꺼지고 색이 세트1 로 서서히 돌아감).
public class EliteRageController
{
    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");
    private static readonly int GroggyHash = Animator.StringToHash("Groggy");
    private static readonly int RageHash = Animator.StringToHash("Rage");

    // 표효 트리거를 넣은 뒤 이 시간 안에 Rage 상태로 들어가지 않으면 표효 없이 격노를 시작한다.
    private const float RoarEntryTimeout = 1f;

    private readonly EliteRig _rig;
    private readonly float _rageSpeedMultiplier;
    private readonly float _rageDuration;
    private readonly bool _canRageAgain;

    private bool _hasRaged;
    private bool _isRaging;
    private bool _isRoaring;
    private bool _roarStarted;
    private float _rageEnterTime;
    private float _rageEndTime;

    // 격노 중인지. 표효 중도 포함한다. 공격 풀과 예고 시간 배율을 고를 때 쓴다.
    public bool IsRaging => _isRaging;

    // 그로기가 끝났을 때 격노에 들어갈 수 있는지. 처음 한 번은 항상 가능하고, 그 뒤로는 _canRageAgain 일 때만 다시 들어간다.
    public bool CanEnterRage => !_isRaging && (!_hasRaged || _canRageAgain);

    public EliteRageController(EliteRig rig, float rageSpeedMultiplier, float rageDuration, bool canRageAgain)
    {
        _rig = rig;
        _rageSpeedMultiplier = rageSpeedMultiplier;
        _rageDuration = rageDuration;
        _canRageAgain = canRageAgain;
    }

    // 그로기 진입. 그로기가 끝날 때까지 Groggy 상태 모션을 유지한다.
    public void OnGroggyStart()
    {
        _rig.CancelEffects();
        _rig.Motor.StopMoving();

        if (_rig.Animator != null)
        {
            _rig.Animator.SetBool(GroggyHash, true);
        }
    }

    // 그로기 해제 또는 사망. Groggy 상태에서 빠져나오게 한다.
    public void OnGroggyEnd()
    {
        if (_rig.Animator != null)
        {
            _rig.Animator.SetBool(GroggyHash, false);
        }
    }

    // 격노 시작. 표효 모션을 재생하고, 표효가 끝날 때까지 무적이다.
    public void EnterRage()
    {
        _hasRaged = true;
        _isRaging = true;
        _isRoaring = true;
        _roarStarted = false;
        _rageEnterTime = Time.time;

        _rig.CancelEffects();
        _rig.Motor.StopMoving();
        _rig.Motor.SetSpeedMultiplier(_rageSpeedMultiplier);
        _rig.SetInvulnerable(true);

        // 색은 바로 바꾸지 않고, 표효 모션이 진행되는 동안 TickRoar 에서 세트1 → 세트4 로 서서히 바꾼다.
        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.BeginSet4Transition();
        }

        if (_rig.Sound != null)
        {
            _rig.Sound.StartRage();
        }

        // 오라는 표효 시작과 함께 보이지 않는 크기로 켜고, 표효 진행도에 맞춰 서서히 키운다.
        if (_rig.RageAura != null)
        {
            _rig.RageAura.Play(0f);
        }

        if (_rig.Animator != null)
        {
            _rig.Animator.ResetTrigger(RageHash);
            _rig.Animator.SetTrigger(RageHash);
        }
    }

    // 표효 중 매 프레임 호출한다. 표효가 끝나면 true 를 돌려준다.
    public bool TickRoar()
    {
        _rig.Motor.StopMoving();

        if (_rig.Animator == null)
        {
            FinishRoar();
            return true;
        }

        if (!_roarStarted)
        {
            AnimatorStateInfo stateInfo = _rig.Animator.GetCurrentAnimatorStateInfo(0);

            if (_rig.Animator.IsInTransition(0) || stateInfo.shortNameHash == RageHash)
            {
                _roarStarted = true;
            }
            else if (Time.time - _rageEnterTime > RoarEntryTimeout)
            {
                FinishRoar();
                return true;
            }

            return false;
        }

        UpdateRoarBlend();

        if (!_rig.Animator.IsInTransition(0) &&
            _rig.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionHash)
        {
            FinishRoar();
            return true;
        }

        return false;
    }

    // 상태와 관계없이 매 프레임 호출한다. 표효가 끝난 뒤 격노 지속 시간이 지나면 격노를 푼다.
    public void TickRageTimer()
    {
        if (_isRaging && !_isRoaring && Time.time >= _rageEndTime)
        {
            ExitRage();
        }
    }

    // 표효(Rage) 모션의 진행도(0~1)만큼 세트4 로 바꾸고 오라를 키운다. 모션 시작에서 끝까지 색과 오라가 서서히 바뀐다.
    // Rage 로 들어가는 전환 중이면 다음 상태, 그 뒤로는 현재 상태가 Rage 다.
    private void UpdateRoarBlend()
    {
        Animator animator = _rig.Animator;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);

        if (current.shortNameHash == RageHash)
        {
            SetRoarProgress(current.normalizedTime);
            return;
        }

        if (animator.IsInTransition(0))
        {
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
            if (next.shortNameHash == RageHash)
            {
                SetRoarProgress(next.normalizedTime);
            }
        }
    }

    // 표효 진행도(0~1)만큼 색을 세트4 로 바꾸고 오라를 키운다.
    private void SetRoarProgress(float progress)
    {
        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.SetSet4Blend(progress);
        }

        if (_rig.RageAura != null)
        {
            _rig.RageAura.SetAppear(progress);
        }
    }

    // 표효가 끝나면(또는 표효 모션을 못 찾으면) 무적을 풀고 세트4 로 마무리한 뒤 격노 지속 시간을 센다.
    private void FinishRoar()
    {
        _isRoaring = false;
        _rageEndTime = Time.time + _rageDuration;
        _rig.SetInvulnerable(false);

        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.CompleteSet4Transition();
        }

        // 표효 모션을 못 찾았을 때도 오라가 다 자란 모습으로 끝나게 한다.
        if (_rig.RageAura != null)
        {
            _rig.RageAura.SetAppear(1f);
        }
    }

    // 격노 해제. 이동 속도와 색을 원래대로 돌린다. 공격 풀과 예고 시간은 IsRaging 을 보고 일반 상태로 돌아간다.
    private void ExitRage()
    {
        _isRaging = false;
        _rig.Motor.SetSpeedMultiplier(1f);

        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.BeginSet1Transition();
        }

        if (_rig.Sound != null)
        {
            _rig.Sound.StopRage();
        }

        if (_rig.RageAura != null)
        {
            _rig.RageAura.Stop();
        }
    }
}
