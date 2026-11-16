using UnityEngine;

// 정지 상태에서 큰 각도로 돌 때 턴 애니메이션을 재생하고 루트 회전량만큼 몸을 돌린다. 루트 모션(OnAnimatorMove)은 이 스크립트가 처리한다.
[RequireComponent(typeof(EliteRig))]
public class EliteTurn : MonoBehaviour
{
    private static readonly int TurnLeftHash = Animator.StringToHash("TurnLeft");
    private static readonly int TurnRightHash = Animator.StringToHash("TurnRight");

    private static readonly int TurnTagHash = Animator.StringToHash("Turn");

    // 턴 클립 한 번이 회전시키는 최대 각도(도).
    private const float MaxTurnAngle = 90f;

    // 남은 회전량이 이 값(도) 이하면 목표 방향에 도달한 것으로 본다.
    private const float ArriveAngle = 0.5f;

    [Header("턴 설정")]
    [Tooltip("이 각도(도) 이상 벌어지면 제자리 턴 애니메이션을 재생한다.")]
    [SerializeField] private float _turnThreshold = 45f;

    [Tooltip("턴 상태 한 번이 실제로 회전시키는 각도(도). 전이 블렌드를 포함해 Play Mode에서 측정한 값이다. 요청 각도와의 비율로 회전량을 조절한다.")]
    [SerializeField] private float _clipTurnAngle = 83f;

    [Tooltip("애니메이션이 끝나지 않아도 턴을 강제로 끝내는 시간(초).")]
    [SerializeField] private float _turnTimeout = 2f;

    [Tooltip("턴 연속 발동 방지 쿨다운(초).")]
    [SerializeField] private float _turnCooldown = 0.2f;

    private EliteRig _rig;
    private Animator _animator;

    private bool _isTurning;
    private bool _hasEnteredTurnState;
    private float _turnStartTime;
    private float _turnScale;
    private float _remainingAngle;
    private float _nextTurnTime;

    public bool IsTurning => _isTurning;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _animator = _rig.Animator;
    }

    // 루트 모션을 직접 처리한다. 턴 중에만 애니메이션의 회전량을 몸에 적용하고, 그 외에는 버린다.
    private void OnAnimatorMove()
    {
        if (!_isTurning)
        {
            return;
        }

        bool isInTurnState = _animator.GetCurrentAnimatorStateInfo(0).tagHash == TurnTagHash
            || _animator.GetNextAnimatorStateInfo(0).tagHash == TurnTagHash;

        if (isInTurnState)
        {
            _hasEnteredTurnState = true;
            ApplyTurnRotation(_animator.deltaRotation.eulerAngles.y);
        }

        bool hasLeftTurnState = _hasEnteredTurnState && !isInTurnState;
        bool hasArrived = Mathf.Abs(_remainingAngle) <= ArriveAngle;
        bool hasTimedOut = Time.time - _turnStartTime >= _turnTimeout;

        if (hasLeftTurnState || hasArrived || hasTimedOut)
        {
            EndTurn();
        }
    }

    private void ApplyTurnRotation(float deltaYaw)
    {
        float yaw = Mathf.DeltaAngle(0f, deltaYaw) * _turnScale;

        if (Mathf.Sign(yaw) != Mathf.Sign(_remainingAngle))
            return;

        if (Mathf.Abs(yaw) > Mathf.Abs(_remainingAngle))
        {
            yaw = _remainingAngle;
        }

        _remainingAngle -= yaw;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f) * transform.rotation;
    }

    // 턴이 시작됐거나 이미 턴 중이면 true.
    public bool TryTurn(Vector3 targetPosition)
    {
        if (_isTurning)
        {
            return true;
        }

        if (_animator == null || Time.time < _nextTurnTime)
        {
            return false;
        }

        Vector3 toTarget = targetPosition - transform.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        float signedAngle = Vector3.SignedAngle(transform.forward, toTarget, Vector3.up);
        float absAngle = Mathf.Abs(signedAngle);

        if (absAngle < _turnThreshold)
        {
            return false;
        }

        float turnAngle = Mathf.Min(absAngle, MaxTurnAngle);

        _isTurning = true;
        _hasEnteredTurnState = false;
        _turnStartTime = Time.time;
        _remainingAngle = turnAngle * Mathf.Sign(signedAngle);
        _turnScale = turnAngle / Mathf.Max(1f, _clipTurnAngle);

        if (signedAngle < 0f)
        {
            _animator.ResetTrigger(TurnRightHash);
            _animator.SetTrigger(TurnLeftHash);
        }
        else
        {
            _animator.ResetTrigger(TurnLeftHash);
            _animator.SetTrigger(TurnRightHash);
        }

        return true;
    }

    // 아직 소비되지 않은 턴 트리거도 지운다.
    public void CancelTurn()
    {
        ClearTurnTriggers();
        _isTurning = false;
        _remainingAngle = 0f;
    }

    // 시간 초과로 끝나도 남은 트리거가 나중에 턴을 재생하지 않게 지운다.
    private void EndTurn()
    {
        ClearTurnTriggers();
        _isTurning = false;
        _remainingAngle = 0f;
        _nextTurnTime = Time.time + _turnCooldown;
    }

    private void ClearTurnTriggers()
    {
        if (_animator == null)
            return;

        _animator.ResetTrigger(TurnLeftHash);
        _animator.ResetTrigger(TurnRightHash);
    }
}
