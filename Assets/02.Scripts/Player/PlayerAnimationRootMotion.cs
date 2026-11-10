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

        if (IsAttackState())
        {
            _playerMovement.ApplyRootMotion(_animator.deltaPosition);
        }
    }

    private bool IsAttackState()
    {
        return _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).tagHash == AttackTagHash;
    }
}
