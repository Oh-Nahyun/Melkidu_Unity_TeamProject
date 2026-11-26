using System.Collections.Generic;
using UnityEngine;

// 강 공격 증기 프리팹(VFX_EliteHeavySmoke) 구성. 증기 본체·불티를 각각 켜고 끌 수 있다.
// 끈 부분은 오브젝트를 끄고 목록에서 빼서, EliteHeavyAura 의 방출량 조절에서 빠지게 한다.
public class EliteHeavySmokeVisual : MonoBehaviour
{
    [Header("표시")]
    [Tooltip("몸 둘레에서 피어올라 휘감기는 증기 본체(Smoke)를 보여줄지")]
    [SerializeField] private bool _showSmoke = true;

    [Tooltip("흩날리는 불티(Embers)를 보여줄지")]
    [SerializeField] private bool _showEmbers = true;

    [Header("구성")]
    [SerializeField] private ParticleSystem _smoke;
    [SerializeField] private ParticleSystem _embers;

    // 켜 둔 부분의 파티클(자식 포함). 처음 읽을 때 정한다.
    public ParticleSystem[] GetActiveParticles()
    {
        var active = new List<ParticleSystem>();
        Collect(_smoke, _showSmoke, active);
        Collect(_embers, _showEmbers, active);
        return active.ToArray();
    }

    private static void Collect(ParticleSystem part, bool show, List<ParticleSystem> active)
    {
        if (part == null)
            return;

        if (!show)
        {
            part.gameObject.SetActive(false);
            return;
        }

        active.AddRange(part.GetComponentsInChildren<ParticleSystem>(true));
    }
}
