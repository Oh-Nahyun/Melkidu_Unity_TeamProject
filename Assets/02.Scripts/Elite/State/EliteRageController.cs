using UnityEngine;

// 엘리트 몬스터의 피격 반응 판정, 패링 누적 그로기 처리 및 첫 그로기 후 세트4 격노(Rage) 전환을 관리하는 클래스.
public class EliteRageController
{
    private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");
    private static readonly int GroggyHash = Animator.StringToHash("Groggy");
    private static readonly int RageHash = Animator.StringToHash("Rage");

    private readonly EliteRig _rig;
    private readonly float _rageSpeedMultiplier;

    private bool _hasRaged;
    private bool _rageStarted;
    private float _rageEnterTime;

    public bool HasRaged => _hasRaged;

    public EliteRageController(EliteRig rig, float rageSpeedMultiplier)
    {
        _rig = rig;
        _rageSpeedMultiplier = rageSpeedMultiplier;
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
        _rageStarted = false;
        _rageEnterTime = Time.time;

        _rig.CancelEffects();
        _rig.Motor.StopMoving();
        _rig.Motor.SetSpeedMultiplier(_rageSpeedMultiplier);
        _rig.SetInvulnerable(true);

        // 색은 바로 바꾸지 않고, 표효 모션이 진행되는 동안 TickRage 에서 세트1 → 세트4 로 서서히 바꾼다.
        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.BeginSet4Transition();
        }

        if (_rig.Sound != null)
        {
            _rig.Sound.StartRage();
        }

        if (_rig.Animator != null)
        {
            _rig.Animator.ResetTrigger(RageHash);
            _rig.Animator.SetTrigger(RageHash);
        }
    }

    public bool TickRage()
    {
        _rig.Motor.StopMoving();

        if (_rig.Animator == null)
        {
            FinishRageVisual();
            return true;
        }

        if (!_rageStarted)
        {
            AnimatorStateInfo stateInfo = _rig.Animator.GetCurrentAnimatorStateInfo(0);

            if (_rig.Animator.IsInTransition(0) || stateInfo.shortNameHash == RageHash)
            {
                _rageStarted = true;
            }
            else if (Time.time - _rageEnterTime > 1f)
            {
                FinishRageVisual();
                return true;
            }

            return false;
        }

        UpdateRageBlend();

        if (!_rig.Animator.IsInTransition(0) &&
            _rig.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionHash)
        {
            FinishRageVisual();
            return true;
        }

        return false;
    }

    // 표효(Rage) 모션의 진행도(0~1)만큼 세트4 로 바꾼다. 모션 시작에서 끝까지 색이 서서히 바뀐다.
    // Rage 로 들어가는 전환 중이면 다음 상태, 그 뒤로는 현재 상태가 Rage 다.
    private void UpdateRageBlend()
    {
        if (_rig.MaterialSwapper == null)
        {
            return;
        }

        Animator animator = _rig.Animator;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);

        if (current.shortNameHash == RageHash)
        {
            _rig.MaterialSwapper.SetSet4Blend(current.normalizedTime);
            return;
        }

        if (animator.IsInTransition(0))
        {
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
            if (next.shortNameHash == RageHash)
            {
                _rig.MaterialSwapper.SetSet4Blend(next.normalizedTime);
            }
        }
    }

    // 표효가 끝나면(또는 표효 모션을 못 찾으면) 무적을 풀고 세트4 머티리얼로 마무리한다.
    private void FinishRageVisual()
    {
        _rig.SetInvulnerable(false);

        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.CompleteSet4Transition();
        }
    }
}
