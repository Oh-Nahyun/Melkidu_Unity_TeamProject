using System;
using UnityEngine;

// 보스 연출의 플레이어 대역(스크립트를 모두 떼어 낸 플레이어 모델 복제본)에 붙여, 플레이어 클립의 애니메이션 이벤트를 대신 받아 알린다.
// 이벤트 이름은 PlayerAnimationEventReceiver 와 같다. 연출이 진짜 플레이어의 PlayerSound 로 인게임과 같은 소리를 낸다
public class BossCinematicStandInEvents : MonoBehaviour
{
    // 발이 땅에 닿을 때 (그 클립이 섞인 비율 0~1)
    public event Action<float> Stepped;

    // 쌍검 전환 중 검을 뽑을 때 (몇 번째 뽑기인지)
    public event Action<int> WeaponDrawn;

    public void OnFootstep(AnimationEvent animationEvent)
    {
        Stepped?.Invoke(animationEvent.animatorClipInfo.weight);
    }

    public void OnWeaponDraw(int drawIndex)
    {
        WeaponDrawn?.Invoke(drawIndex);
    }

    // 쌍검 전환 클립의 힘이 터지는 순간. 인게임에서도 소리는 없고, 연출이 같은 순간에 자기 VFX 를 띄우므로 받기만 한다
    public void OnWeaponReveal()
    {
    }
}
