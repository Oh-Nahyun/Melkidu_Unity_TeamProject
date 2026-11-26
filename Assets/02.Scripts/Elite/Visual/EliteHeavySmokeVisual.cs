using System.Collections.Generic;
using UnityEngine;

// 강 공격 증기 프리팹(VFX_EliteHeavySmoke) 구성. 3D 기운 띠·증기 본체·불길 혀·불티를 각각 켜고 끌 수 있다.
// 끈 부분은 오브젝트를 끄고 목록에서 빼서, EliteHeavyAura 의 방출량 조절과 몸 바인딩에서 모두 빠지게 한다.
public class EliteHeavySmokeVisual : MonoBehaviour
{
    [Header("표시")]
    [Tooltip("몸 둘레를 제각각 감는 3D 기운 띠(Ribbons)를 보여줄지")]
    [SerializeField] private bool _showRibbons = true;

    [Tooltip("몸에서 피어올라 휘감기는 증기 본체(Smoke)를 보여줄지")]
    [SerializeField] private bool _showSmoke = true;

    [Tooltip("몸을 타고 흐르는 불길 혀(Tendrils)를 보여줄지")]
    [SerializeField] private bool _showTendrils = true;

    [Tooltip("흩날리는 불티(Embers)를 보여줄지")]
    [SerializeField] private bool _showEmbers = true;

    [Header("구성")]
    [SerializeField] private EliteHeavyRibbons _ribbons;
    [SerializeField] private ParticleSystem _smoke;
    [SerializeField] private ParticleSystem _tendrils;
    [SerializeField] private ParticleSystem _embers;

    // 켠 3D 띠. 껐으면 오브젝트를 끄고 null을 준다.
    public EliteHeavyRibbons GetActiveRibbons()
    {
        if (_ribbons == null)
            return null;

        if (!_showRibbons)
        {
            _ribbons.gameObject.SetActive(false);
            return null;
        }

        return _ribbons;
    }

    // 켜 둔 부분의 파티클(자식 포함). 처음 읽을 때 정한다.
    public ParticleSystem[] GetActiveParticles()
    {
        var active = new List<ParticleSystem>();
        Collect(_smoke, _showSmoke, active);
        Collect(_tendrils, _showTendrils, active);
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
