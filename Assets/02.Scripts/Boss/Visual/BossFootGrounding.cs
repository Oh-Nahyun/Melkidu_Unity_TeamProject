using UnityEngine;

// 보스 발이 바닥을 뚫지 않게 IK 로 발 높이·발목 각도·골반 높이를 맞춘다. 애니메이터와 같은 오브젝트(보스 루트)에 붙인다.
// 애니메이터 Base Layer 의 IK Pass 를 켜야 OnAnimatorIK 가 불린다.
// - 땅을 디딘 발 : 발밑 실제 바닥 높이로 옮기고 발바닥을 바닥 기울기에 맞춘다
// - 들어 올린 발 : 애니메이션의 들린 높이를 발밑 바닥 기준으로 유지하고, 바닥 아래로는 내려가지 않게 한다
// - 발끝이 바닥을 뚫으면 발목을 꺾어 발끝을 들어 올린다
// - 내리막 쪽 발이 바닥에 닿도록 골반을 내린다
// - 회피·낙하처럼 보스가 바닥에서 떠 있거나 쓰러져 있는(사망·가짜 사망) 동안은 꺼진다
[RequireComponent(typeof(Animator))]
public class BossFootGrounding : MonoBehaviour
{
    [Header("발목(IK 목표)에서 발끝까지 거리 (m)")]
    [SerializeField, Min(0.01f)] private float _footLength = 0.22f;

    [Header("발끝을 바닥 위로 남겨 둘 높이 (m)")]
    [SerializeField, Min(0f)] private float _toeClearance;

    [Header("애니메이션에서 발이 이 높이보다 낮으면 땅을 디딘 발로 본다 (m)")]
    [SerializeField, Min(0.01f)] private float _plantedHeight = 0.12f;

    [Header("발 위·아래로 바닥을 찾는 거리 (m)")]
    [SerializeField, Min(0f)] private float _groundCheckUp = 0.6f;

    [SerializeField, Min(0f)] private float _groundCheckDown = 1f;

    [Header("보스 발밑이 바닥에서 이만큼 뜨면 보정을 끈다 (m)")]
    [SerializeField, Min(0f)] private float _airborneHeight = 0.25f;

    [Header("골반을 내리는 최대 높이 (m)")]
    [SerializeField, Min(0f)] private float _maxPelvisDrop = 0.4f;

    [Header("골반 높이를 따라가는 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _pelvisSpeed = 2f;

    [Header("보정이 켜지는 속도와 꺼지는 속도 (초당 비율). 착지하자마자 발이 박히지 않게 켜질 때는 빠르게")]
    [SerializeField, Min(0f)] private float _blendInSpeed = 25f;

    [SerializeField, Min(0f)] private float _blendOutSpeed = 6f;

    /// <summary>
    /// 바닥으로 보는 레이어. 테스트 씬 바닥처럼 Default 레이어인 바닥도 포함한다 (BossMove 와 같다)
    /// </summary>
    private static readonly int GroundLayerMask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;

    /// <summary>
    /// 발끝을 들어 올릴 때 발목을 꺾는 최대 각도 (도)
    /// </summary>
    private const float MaxToeLiftAngle = 60f;

    private Animator _animator;
    private BossHealth _bossHealth;

    // 보정 세기(0 = 애니메이션 그대로, 1 = 완전히 보정)와 지금 내려 둔 골반 높이
    private float _weight;
    private float _pelvisOffset;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _bossHealth = GetComponent<BossHealth>();
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != 0) return;

        float targetWeight = ShouldGround() ? 1f : 0f;
        float blendSpeed = (targetWeight > _weight) ? _blendInSpeed : _blendOutSpeed;
        _weight = Mathf.MoveTowards(_weight, targetWeight, blendSpeed * Time.deltaTime);

        if (_weight <= 0f)
        {
            _pelvisOffset = 0f;
            ClearFootIK(AvatarIKGoal.LeftFoot);
            ClearFootIK(AvatarIKGoal.RightFoot);
            return;
        }

        float leftDrop = SolveFoot(AvatarIKGoal.LeftFoot, _animator.leftFeetBottomHeight);
        float rightDrop = SolveFoot(AvatarIKGoal.RightFoot, _animator.rightFeetBottomHeight);

        // 디딘 발 중 가장 낮은 바닥에 닿도록 골반을 내린다. 올리지는 않는다
        float targetPelvisOffset = Mathf.Max(-_maxPelvisDrop, Mathf.Min(0f, Mathf.Min(leftDrop, rightDrop)));
        _pelvisOffset = Mathf.MoveTowards(_pelvisOffset, targetPelvisOffset, _pelvisSpeed * Time.deltaTime);
        _animator.bodyPosition += Vector3.up * (_pelvisOffset * _weight);
    }

    // 쓰러져 있거나 공중에 떠 있으면 보정하지 않는다
    private bool ShouldGround()
    {
        if (_bossHealth != null && _bossHealth.IsDead) return false;
        if (!TryGetGround(transform.position, out RaycastHit hit)) return false;

        return transform.position.y - hit.point.y <= _airborneHeight;
    }

    // 발 하나를 바닥에 맞춘다. 디딘 발이 실제 바닥에 닿으려면 내려가야 하는 높이(음수)를 돌려준다
    private float SolveFoot(AvatarIKGoal goal, float footBottomHeight)
    {
        Vector3 footPosition = _animator.GetIKPosition(goal);
        Quaternion footRotation = _animator.GetIKRotation(goal);

        Vector3 probe = footPosition;
        probe.y = transform.position.y;

        if (!TryGetGround(probe, out RaycastHit hit))
        {
            ClearFootIK(goal);
            return 0f;
        }

        // 애니메이션에서 발바닥이 보스 발밑 평면보다 얼마나 들려 있는지. 평면 아래로 파고든 만큼은 버린다
        float animatedLift = footPosition.y - transform.position.y - footBottomHeight;
        float lift = Mathf.Max(0f, animatedLift);

        Vector3 targetPosition = footPosition;
        targetPosition.y = hit.point.y + footBottomHeight + lift;

        // 디딘 정도만큼 발바닥을 바닥 기울기에 맞춘다
        float plantedRatio = 1f - Mathf.Clamp01(lift / _plantedHeight);
        Quaternion slopeRotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * footRotation;
        var targetRotation = Quaternion.Slerp(footRotation, slopeRotation, plantedRatio);

        targetRotation = LiftToeAboveGround(targetPosition, targetRotation, footBottomHeight);

        _animator.SetIKPositionWeight(goal, _weight);
        _animator.SetIKRotationWeight(goal, _weight);
        _animator.SetIKPosition(goal, targetPosition);
        _animator.SetIKRotation(goal, targetRotation);

        // 디딘 발만 골반 높이에 반영한다 (들어 올린 발 때문에 골반이 내려가지 않게)
        return (plantedRatio > 0f) ? (targetPosition.y - footPosition.y) * plantedRatio : 0f;
    }

    // 발끝이 바닥을 뚫으면 발목을 위로 꺾어 발끝을 바닥 위로 들어 올린다
    private Quaternion LiftToeAboveGround(Vector3 anklePosition, Quaternion footRotation, float footBottomHeight)
    {
        // 발목에서 발 앞쪽으로 발 길이만큼, 발바닥 높이만큼 아래가 발끝 밑면이다
        Vector3 toePosition = anklePosition
                              + footRotation * (Vector3.forward * _footLength + Vector3.down * footBottomHeight);

        if (!TryGetGround(toePosition, out RaycastHit toeHit)) return footRotation;

        float minToeY = toeHit.point.y + _toeClearance;

        if (toePosition.y >= minToeY) return footRotation;

        float sin = Mathf.Clamp01((minToeY - toePosition.y) / _footLength);
        float angle = Mathf.Min(Mathf.Asin(sin) * Mathf.Rad2Deg, MaxToeLiftAngle);

        // 발의 오른쪽 축으로 돌려 발끝을 들어 올린다 (발목 꺾기)
        return Quaternion.AngleAxis(-angle, footRotation * Vector3.right) * footRotation;
    }

    private void ClearFootIK(AvatarIKGoal goal)
    {
        _animator.SetIKPositionWeight(goal, 0f);
        _animator.SetIKRotationWeight(goal, 0f);
    }

    private bool TryGetGround(Vector3 position, out RaycastHit hit)
    {
        Vector3 origin = position + Vector3.up * _groundCheckUp;

        return Physics.Raycast(origin, Vector3.down, out hit, _groundCheckUp + _groundCheckDown, GroundLayerMask,
            QueryTriggerInteraction.Ignore);
    }
}
