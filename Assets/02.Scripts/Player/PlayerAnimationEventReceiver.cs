using System;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimationEventReceiver : MonoBehaviour
{
    public event Action AttackEndEvent;

    public void OnAttackEnd()
    {
        AttackEndEvent?.Invoke();
    }
}
