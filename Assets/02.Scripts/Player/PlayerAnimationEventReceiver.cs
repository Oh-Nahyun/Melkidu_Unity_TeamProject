using System;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimationEventReceiver : MonoBehaviour
{
    public event Action AttackEndEvent;
    public event Action AttackHitEvent;
    public event Action ParrySuccessEndEvent;
    public event Action<int> SlashEvent;
    public event Action WeaponRevealEvent;

    public void OnAttackEnd()
    {
        AttackEndEvent?.Invoke();
    }

    public void OnParrySuccessEnd()
    {
        ParrySuccessEndEvent?.Invoke();
    }

    public void OnAttackHit()
    {
        AttackHitEvent?.Invoke();
    }

    public void OnSlash(int slashIndex)
    {
        SlashEvent?.Invoke(slashIndex);
    }

    public void OnWeaponReveal()
    {
        WeaponRevealEvent?.Invoke();
    }
}