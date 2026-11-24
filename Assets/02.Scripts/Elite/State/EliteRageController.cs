using UnityEngine;

// 그로기 모션과 격노 전환. 그로기 종료 → 표효(무적, 색 전환) → 격노 유지 → 일정 시간 뒤 해제.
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

    public bool IsRaging => _isRaging;

    // 처음 한 번은 항상, 그 뒤로는 _canRageAgain 일 때만 다시 들어간다.
    public bool CanEnterRage => !_isRaging && (!_hasRaged || _canRageAgain);

    public EliteRageController(EliteRig rig, float rageSpeedMultiplier, float rageDuration, bool canRageAgain)
    {
        _rig = rig;
        _rageSpeedMultiplier = rageSpeedMultiplier;
        _rageDuration = rageDuration;
        _canRageAgain = canRageAgain;
    }

    public void OnGroggyStart()
    {
        _rig.CancelEffects();
        _rig.Motor.StopMoving();

        if (_rig.Animator != null)
        {
            _rig.Animator.SetBool(GroggyHash, true);
        }
    }

    public void OnGroggyEnd()
    {
        if (_rig.Animator != null)
        {
            _rig.Animator.SetBool(GroggyHash, false);
        }
    }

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

        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.BeginSet4Transition();
        }

        if (_rig.Sound != null)
        {
            _rig.Sound.StartRage();
        }

        if (_rig.RageAura != null)
        {
            _rig.RageAura.Play(0f);
        }

        if (_rig.RoarPulse != null)
        {
            _rig.RoarPulse.Play();
        }

        if (_rig.Animator != null)
        {
            _rig.Animator.ResetTrigger(RageHash);
            _rig.Animator.SetTrigger(RageHash);
        }
    }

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

    public void TickRageTimer()
    {
        if (_isRaging && !_isRoaring && Time.time >= _rageEndTime)
        {
            ExitRage();
        }
    }

    // Rage 로 가는 전환 중이면 다음 상태, 그 뒤로는 현재 상태에서 진행도를 읽는다.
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
