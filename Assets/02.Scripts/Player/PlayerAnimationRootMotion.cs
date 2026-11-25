using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimationRootMotion : MonoBehaviour
{
    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerMovement _playerMovement;
    private Transform _playerRoot;
    private Animator _animator;

    private static readonly int AttackTagHash = Animator.StringToHash("Attack");
    private static readonly int DashTagHash = Animator.StringToHash("Dash");
    private static readonly int ReviveTagHash = Animator.StringToHash("Revive");
    private static readonly int SkillTagHash = Animator.StringToHash("Skill");
    private static readonly int HitTagHash = Animator.StringToHash("Hit");
    private const int BaseLayerIndex = 0;

    private void Awake()
    {
        _playerAnimation = GetComponentInParent<PlayerAnimation>();
        _playerMovement = GetComponentInParent<PlayerMovement>();
        _playerRoot = _playerAnimation.transform;
        _animator = GetComponent<Animator>();
    }

    private void OnAnimatorMove()
    {
        _playerRoot.rotation *= _animator.deltaRotation;

        // 대시 이동은 코드가 정한 거리로 처리한다. 대시로 넘어가는 중에도 이전 스테이트(공격 등)의 루트모션을 더하지 않는다
        bool isEnteringDash = _animator.IsInTransition(BaseLayerIndex)
            && _animator.GetNextAnimatorStateInfo(BaseLayerIndex).tagHash == DashTagHash;
        if (isEnteringDash) return;

        int tagHash = _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).tagHash;

        // 스킬도 공격처럼 전진하되 적 앞에서 멈춘다
        if (tagHash == AttackTagHash || tagHash == SkillTagHash)
        {
            _playerMovement.ApplyAttackRootMotion(_animator.deltaPosition);
        }
        // 일어나며 움직인 만큼 실제 위치도 옮겨야 끝난 뒤 몸이 원래 자리로 튕기지 않는다
        else if (tagHash == ReviveTagHash)
        {
            _playerMovement.ApplyRootMotion(_animator.deltaPosition);
        }
        else if (tagHash == HitTagHash)
        {
            _playerMovement.ApplyRootMotion(_animator.deltaPosition);
        }
    }
}
