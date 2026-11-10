using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerTurnRootMotion : MonoBehaviour
{
    private Animator _animator;
    private PlayerAnimation _playerAnimation;
    private Transform _playerRoot;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _playerAnimation = GetComponentInParent<PlayerAnimation>();
        _playerRoot = _playerAnimation.transform;
    }

    private void OnAnimatorMove()
    {
        _playerRoot.rotation *= _animator.deltaRotation;
    }
}
