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
    public event Action<int> WeaponDrawEvent;
    public event Action DeathKneeImpactEvent;
    public event Action DeathFullImpactEvent;
    public event Action<int> SkillSlashEvent;
    public event Action<int> SkillHitEvent;
    public event Action SkillImpactEvent;
    public event Action SkillCameraWideEvent;
    public event Action<float> FootstepEvent;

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

    // 쌍검 각성 애니메이션에서 칼을 하나씩 뽑을 때 (0: 첫 번째, 1: 두 번째)
    public void OnWeaponDraw(int drawIndex)
    {
        WeaponDrawEvent?.Invoke(drawIndex);
    }

    // 사망 애니메이션: 무릎이 바닥에 닿는 프레임
    public void OnDeathKneeImpact()
    {
        DeathKneeImpactEvent?.Invoke();
    }

    // 사망 애니메이션: 몸이 바닥에 엎드려지는 프레임
    public void OnDeathFullImpact()
    {
        DeathFullImpactEvent?.Invoke();
    }

    // 걷기·달리기 애니메이션: 발이 땅에 닿는 프레임. 블렌드 트리에서 이 클립이 섞인 비율(weight)을 함께 넘긴다
    public void OnFootstep(AnimationEvent animationEvent)
    {
        FootstepEvent?.Invoke(animationEvent.animatorClipInfo.weight);
    }

    public void OnSkillSlash(int slashIndex)
    {
        SkillSlashEvent?.Invoke(slashIndex);
    }

    public void OnSkillHit(int hitIndex)
    {
        SkillHitEvent?.Invoke(hitIndex);
    }

    public void OnSkillImpact()
    {
        SkillImpactEvent?.Invoke();
    }

    public void OnSkillCameraWide()
    {
        SkillCameraWideEvent?.Invoke();
    }
}