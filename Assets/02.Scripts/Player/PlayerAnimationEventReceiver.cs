using System;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimationEventReceiver : MonoBehaviour
{
    public event Action AttackEndEvent;
    public event Action ParrySuccessEndEvent;

    public void OnAttackEnd()
    {
        AttackEndEvent?.Invoke();
    }

    public void OnParrySuccessEnd()
    {
        ParrySuccessEndEvent?.Invoke();
    }
}