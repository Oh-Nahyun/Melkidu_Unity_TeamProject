using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimationRootMotion : MonoBehaviour
{
    // 컴포넌트
    private PlayerAnimation _playerAnimation;
    private PlayerMovement _playerMovement;
    private PlayerDash _playerDash;
    private Transform _playerRoot;
    private Animator _animator;

    private static readonly int AttackTagHash = Animator.StringToHash("Attack");
    private static readonly int DashTagHash = Animator.StringToHash("Dash");
    private const int BaseLayerIndex = 0;

    private void Awake()
    {
        _playerAnimation = GetComponentInParent<PlayerAnimation>();
        _playerMovement = GetComponentInParent<PlayerMovement>();
        _playerDash = GetComponentInParent<PlayerDash>();
        _playerRoot = _playerAnimation.transform;
        _animator = GetComponent<Animator>();
    }

    private void OnAnimatorMove()
    {
        _playerRoot.rotation *= _animator.deltaRotation;

        if (IsRootMotionState())
        {
            Vector3 deltaPosition = _animator.deltaPosition;

            if (_animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).tagHash == DashTagHash)
            {
                deltaPosition = _playerDash.RedirectRootMotion(deltaPosition);
            }

            _playerMovement.ApplyRootMotion(deltaPosition);
        }
    }

    private bool IsRootMotionState()
    {
        int tagHash = _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex).tagHash;

        return tagHash == AttackTagHash || tagHash == DashTagHash;
    }
}
