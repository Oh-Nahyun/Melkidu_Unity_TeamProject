using System.Collections.Generic;
using UnityEngine;

// 그로기 모션과 격노 전환. 그로기 종료 → 표효(무적, 색 전환) → 격노 유지 → 일정 시간 뒤 해제.
// 격노 컷신(카메라 이동 · 레터박스, EliteRageCinematic)은 연결을 끊어 나오지 않는다. 다시 쓰려면 EnterRage의 주석을 참고한다.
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
    private bool _isWaitingForCinematic;
    private Transform _target;
    private float _rageEnterTime;
    private float _rageEndTime;

    // 격노 컷신·표효 중에만 존재하는 화면 연출. 표효가 끝나면 페이드 아웃 뒤 스스로 사라진다.
    private EliteRageLetterbox _letterbox;

    // 표효 클립 전체 프레임 수. 처음 표효할 때 Animator에서 읽어 둔다(0 = 아직 모름).
    private readonly List<AnimatorClipInfo> _clipInfos = new List<AnimatorClipInfo>();
    private float _roarClipFrames;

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

    // target은 컷신 카메라 방향과 표효 전 바라볼 대상이다. null이어도 된다.
    public void EnterRage(Transform target)
    {
        _hasRaged = true;
        _isRaging = true;
        _isRoaring = true;
        _target = target;

        _rig.CancelEffects();
        _rig.Motor.StopMoving();
        _rig.Motor.SetSpeedMultiplier(_rageSpeedMultiplier);
        _rig.SetInvulnerable(true);

        // 격노 컷신은 쓰지 않는다 (연결 해제). 다시 쓰려면 표효 전에 아래를 되살린다:
        //   _letterbox = EliteRageLetterbox.Create(); _letterbox.Show();
        //   _rig.RageCinematic.Begin(target); _isWaitingForCinematic = true; return;
        StartRoar();
    }

    private void StartRoar()
    {
        _isWaitingForCinematic = false;
        _roarStarted = false;
        _rageEnterTime = Time.time;

        _rig.CancelEffects();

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

        // 플레이어가 격노 컷신을 건너뛰면 레터박스도 함께 걷는다 (표효는 그대로 이어서 한다)
        if (_letterbox != null && _rig.RageCinematic != null && _rig.RageCinematic.WasSkipped)
        {
            HideLetterbox();
        }

        // 컷신 카메라가 엘리트로 이동하는 동안 플레이어 쪽으로 돌아선다.
        if (_isWaitingForCinematic)
        {
            if (_target != null)
            {
                _rig.Motor.FacePosition(_target.position);
            }

            if (_rig.RageCinematic != null && _rig.RageCinematic.IsHoldingRoar)
                return false;

            StartRoar();
            return false;
        }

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
            UpdateRoarProgress(current.normalizedTime, false);
            return;
        }

        if (animator.IsInTransition(0))
        {
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
            if (next.shortNameHash == RageHash)
            {
                UpdateRoarProgress(next.normalizedTime, true);
            }
        }
    }

    private void UpdateRoarProgress(float progress, bool isNextState)
    {
        SetRoarProgress(progress);

        if (_rig.RoarPulse == null)
            return;

        float clipFrames = GetRoarClipFrames(isNextState);
        if (clipFrames > 0f)
        {
            _rig.RoarPulse.Tick(progress * clipFrames);
        }
    }

    private float GetRoarClipFrames(bool isNextState)
    {
        if (_roarClipFrames > 0f)
            return _roarClipFrames;

        if (isNextState)
        {
            _rig.Animator.GetNextAnimatorClipInfo(0, _clipInfos);
        }
        else
        {
            _rig.Animator.GetCurrentAnimatorClipInfo(0, _clipInfos);
        }

        if (_clipInfos.Count == 0 || _clipInfos[0].clip == null)
            return 0f;

        AnimationClip clip = _clipInfos[0].clip;
        _roarClipFrames = clip.length * clip.frameRate;
        return _roarClipFrames;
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

        HideLetterbox();

        if (_rig.RoarPulse != null)
        {
            _rig.RoarPulse.Stop();
        }

        if (_rig.RageCinematic != null)
        {
            _rig.RageCinematic.End();
        }
    }

    // 사망이나 비활성화로 표효가 중단되면 레터박스와 컷신을 바로 걷는다.
    public void CancelRoar()
    {
        _isWaitingForCinematic = false;
        HideLetterbox();

        if (_rig.RageCinematic != null)
        {
            _rig.RageCinematic.Cancel();
        }
    }

    private void HideLetterbox()
    {
        if (_letterbox == null)
            return;

        _letterbox.Hide();
        _letterbox = null;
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
