using System;
using UnityEngine;

public class PlayerAnimation : MonoBehaviour
{
    private static readonly int MoveXHash = Animator.StringToHash("MoveX");
    private static readonly int MoveYHash = Animator.StringToHash("MoveY");
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int TurnTypeHash = Animator.StringToHash("TurnType");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int ComboIndexHash = Animator.StringToHash("ComboIndex");
    private static readonly int DashXHash = Animator.StringToHash("DashX");
    private static readonly int DashYHash = Animator.StringToHash("DashY");
    private static readonly int DashHash = Animator.StringToHash("Dash");

    [Header("설정값")]
    [SerializeField] private float _walkBlendValue = 0.5f;

    [SerializeField] private float _runBlendValue = 1f;
    [SerializeField] private float _animationDampTime = 0.1f;

    private Animator _animator;
    private const int BaseLayerIndex = 0;

    private void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
    }

    public void SetLocomotionAnimation(Vector2 input, bool isRunning, bool isMoving)
    {
        float blendValue = isRunning ? _runBlendValue : _walkBlendValue;
        Vector2 target = input * blendValue;

        _animator.SetFloat(MoveXHash, target.x, _animationDampTime, Time.deltaTime);
        _animator.SetFloat(MoveYHash, target.y, _animationDampTime, Time.deltaTime);
        _animator.SetBool(IsMovingHash, isMoving);
    }

    public void PlayTurnAnimation(TurnType turnType)
    {
        _animator.SetInteger(TurnTypeHash, (int)turnType);
    }

    public void PlayAttackAnimation(int attackComboIndex)
    {
        _animator.SetInteger(ComboIndexHash, attackComboIndex);
        _animator.SetTrigger(AttackHash);
    }

    public void PlayDashAnimation(Vector2 direction)
    {
        _animator.SetFloat(DashXHash, direction.x);
        _animator.SetFloat(DashYHash, direction.y);
        _animator.SetTrigger(DashHash);
    }

    public bool IsPlayingTag(int tagHash)
    {
        AnimatorStateInfo stateInfo = _animator.IsInTransition(BaseLayerIndex)
            ? _animator.GetNextAnimatorStateInfo(BaseLayerIndex)
            : _animator.GetCurrentAnimatorStateInfo(BaseLayerIndex);

        return stateInfo.tagHash == tagHash;
    }
}