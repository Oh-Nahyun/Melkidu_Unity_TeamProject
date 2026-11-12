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

    public void EnterRage()
    {
        _hasRaged = true;
        _rageStarted = false;
        _rageEnterTime = Time.time;

        _rig.CancelEffects();
        _rig.Motor.StopMoving();
        _rig.Motor.SetSpeedMultiplier(_rageSpeedMultiplier);

        if (_rig.MaterialSwapper != null)
        {
            _rig.MaterialSwapper.ApplySet4();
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
                return true;
            }

            return false;
        }

        if (!_rig.Animator.IsInTransition(0) &&
            _rig.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash == LocomotionHash)
        {
            return true;
        }

        return false;
    }
}
