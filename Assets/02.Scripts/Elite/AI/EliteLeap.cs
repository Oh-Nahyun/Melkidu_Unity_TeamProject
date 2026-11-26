using UnityEngine;

// 엘리트 도약(뒤로 회피 · 도약 접근). 점프 모션(anim_sword_Jump)은 제자리 모션이라, 공중 구간(이륙 ~ 착지)에만 수평으로 옮기고
// NavMeshAgent 의 높이 오프셋으로 몸을 포물선으로 띄운다. 길 찾기 위치는 NavMesh 위에 그대로 남는다.
public class EliteLeap
{
    // 도약 상태로 들어가지 못하면 이 시간(초) 뒤에 포기한다.
    private const float EntryTimeout = 1f;

    // 이보다 짧은 방향은 무시한다 (제곱 길이).
    private const float MinDirectionSqr = 0.0001f;

    private readonly EliteRig _rig;
    private readonly float _takeoffNormalizedTime;
    private readonly float _landNormalizedTime;
    private readonly float _exitNormalizedTime;
    private readonly float _baseOffset;

    private int _stateHash;
    private Vector3 _start;
    private Vector3 _landing;
    private float _arcHeight;
    private Transform _faceTarget;
    private float _beginTime;
    private bool _hasEntered;
    private bool _hasTakenOff;
    private bool _hasLanded;

    // 뒤로 회피인지. 이륙·착지 연출(EliteLeapFeedback)을 고를 때 쓴다.
    private bool _isDodge;

    public bool IsLeaping { get; private set; }

    // 이번 도약이 착지했는지. 착지 순간부터 true 다.
    public bool HasLanded => _hasLanded;

    public EliteLeap(EliteRig rig, float takeoffNormalizedTime, float landNormalizedTime, float exitNormalizedTime)
    {
        _rig = rig;
        _takeoffNormalizedTime = takeoffNormalizedTime;
        _landNormalizedTime = Mathf.Max(takeoffNormalizedTime + Mathf.Epsilon, landNormalizedTime);
        _exitNormalizedTime = exitNormalizedTime;
        _baseOffset = rig.Agent.baseOffset;
    }

    // stateHash: 도약 상태이자 트리거 이름(Leap / Dodge). faceTarget 을 넘기면 도약하는 동안 그쪽을 바라본다.
    public void Begin(int stateHash, Vector3 landing, float arcHeight, Transform faceTarget, bool isDodge)
    {
        _stateHash = stateHash;
        _isDodge = isDodge;
        _hasTakenOff = false;
        _start = _rig.transform.position;
        _landing = landing;
        _arcHeight = arcHeight;
        _faceTarget = faceTarget;
        _beginTime = Time.time;
        _hasEntered = false;
        _hasLanded = false;
        IsLeaping = true;

        _rig.Motor.StopMoving();
        _rig.Animator.ResetTrigger(stateHash);
        _rig.Animator.SetTrigger(stateHash);
    }

    // 공중에 있는 동안 착지 지점을 고친다(움직이는 대상 앞에 내려앉기).
    public void SetLanding(Vector3 landing)
    {
        if (!_hasLanded)
        {
            _landing = landing;
        }
    }

    // 도약 모션이 끝났으면(또는 들어가지 못했으면) true.
    public bool Tick()
    {
        if (!IsLeaping)
            return true;

        if (!TryGetNormalizedTime(out float normalizedTime))
        {
            // 들어간 뒤에 상태를 벗어났으면 끝난 것이다. 아직 들어가기 전이면 기다린다.
            if (_hasEntered || Time.time - _beginTime >= EntryTimeout)
            {
                Finish();
                return true;
            }

            return false;
        }

        _hasEntered = true;
        Face();

        if (!_hasLanded)
        {
            if (!_hasTakenOff && normalizedTime >= _takeoffNormalizedTime)
            {
                _hasTakenOff = true;
                _rig.LeapFeedback?.PlayTakeoff(_isDodge);
            }

            float progress = Mathf.InverseLerp(_takeoffNormalizedTime, _landNormalizedTime, normalizedTime);
            MoveAlong(progress);

            if (normalizedTime >= _landNormalizedTime)
            {
                _hasLanded = true;
                _rig.Agent.baseOffset = _baseOffset;
                _rig.LeapFeedback?.PlayLanding(_isDodge);
            }
        }

        if (normalizedTime >= _exitNormalizedTime)
        {
            Finish();
            return true;
        }

        return false;
    }

    // 그로기·사망 등으로 끊길 때 부른다. 몸 높이를 바로 되돌린다.
    public void Cancel()
    {
        if (!IsLeaping)
            return;

        _rig.Animator.ResetTrigger(_stateHash);
        Finish();
    }

    private void Finish()
    {
        IsLeaping = false;
        _rig.Agent.baseOffset = _baseOffset;
    }

    // 수평은 일정한 속도로, 높이는 포물선으로 옮긴다.
    private void MoveAlong(float progress)
    {
        var target = Vector3.Lerp(_start, _landing, progress);
        Vector3 delta = target - _rig.transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude >= MinDirectionSqr && _rig.Agent.isOnNavMesh)
        {
            _rig.Agent.Move(delta);
        }

        _rig.Agent.baseOffset = _baseOffset + _arcHeight * 4f * progress * (1f - progress);
    }

    private void Face()
    {
        if (_faceTarget == null)
            return;

        Vector3 direction = _faceTarget.position - _rig.transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude >= MinDirectionSqr)
        {
            _rig.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }
    }

    // 전환 중이면 다음 상태도 본다.
    private bool TryGetNormalizedTime(out float normalizedTime)
    {
        Animator animator = _rig.Animator;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        if (current.shortNameHash == _stateHash)
        {
            normalizedTime = current.normalizedTime;
            return true;
        }

        if (animator.IsInTransition(0))
        {
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
            if (next.shortNameHash == _stateHash)
            {
                normalizedTime = next.normalizedTime;
                return true;
            }
        }

        normalizedTime = 0f;
        return false;
    }
}
