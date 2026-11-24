using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimationRootMotion : MonoBehaviour
{
    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerMovement _playerMovement;
    private PlayerDash _playerDash;
    private PlayerHit _playerHit;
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
        _playerDash = GetComponentInParent<PlayerDash>();
        _playerHit = GetComponentInParent<PlayerHit>();
        _playerRoot = _playerAnimation.transform;
        _animator = GetComponent<Animator>();
    }

    private void OnAnimatorMove()
    {
        _playerRoot.rotation *= _animator.deltaRotation;

        int tagHash = _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).tagHash;

        // 스킬도 공격처럼 전진하되 적 앞에서 멈춘다
        if (tagHash == AttackTagHash || tagHash == SkillTagHash)
        {
            _playerMovement.ApplyAttackRootMotion(_animator.deltaPosition);
        }
        else if (tagHash == DashTagHash)
        {
            _playerMovement.ApplyRootMotion(_playerDash.RedirectRootMotion(_animator.deltaPosition));
        }
        // 일어나며 움직인 만큼 실제 위치도 옮겨야 끝난 뒤 몸이 원래 자리로 튕기지 않는다
        else if (tagHash == ReviveTagHash)
        {
            _playerMovement.ApplyRootMotion(_animator.deltaPosition);
        }
        // 가드 브레이크도 피격 애니메이션을 쓰지만, 밀려나는 거리는 코드 넉백이 정하므로 루트모션은 쓰지 않는다
        else if (tagHash == HitTagHash && !_playerHit.IsGuardBreaking)
        {
            _playerMovement.ApplyRootMotion(_animator.deltaPosition);
        }
    }
}
