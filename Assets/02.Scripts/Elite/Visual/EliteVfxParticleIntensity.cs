using UnityEngine;

// 효과 프리팹의 먼지·돌 파티클 방출 개수를 슬라이더 배율로 조절한다. 1 = 원래 개수, 0 = 끔.
// 효과가 생성될 때(Awake) 한 번 적용하므로 프리팹 값을 바꾸면 다음 공격부터 반영된다.
public class EliteVfxParticleIntensity : MonoBehaviour
{
    private const float MaxIntensity = 2f;

    [Tooltip("먼지 파티클 강도 (방출 개수 배율)")]
    [SerializeField, Range(0f, MaxIntensity)] private float _dustIntensity = 1f;

    [Tooltip("돌 파티클 강도 (방출 개수 배율)")]
    [SerializeField, Range(0f, MaxIntensity)] private float _rockIntensity = 1f;

    [Tooltip("먼지 강도를 적용할 파티클")]
    [SerializeField] private ParticleSystem[] _dustParticles;

    [Tooltip("돌 강도를 적용할 파티클")]
    [SerializeField] private ParticleSystem[] _rockParticles;

    private void Awake()
    {
        Apply(_dustParticles, _dustIntensity);
        Apply(_rockParticles, _rockIntensity);
    }

    private static void Apply(ParticleSystem[] particles, float intensity)
    {
        if (particles == null || Mathf.Approximately(intensity, 1f))
            return;

        foreach (ParticleSystem particle in particles)
        {
            if (particle == null)
                continue;

            ParticleSystem.EmissionModule emission = particle.emission;
            emission.rateOverTimeMultiplier *= intensity;
            emission.rateOverDistanceMultiplier *= intensity;

            for (int i = 0; i < emission.burstCount; i++)
            {
                ParticleSystem.Burst burst = emission.GetBurst(i);
                burst.count = Scale(burst.count, intensity);
                emission.SetBurst(i, burst);
            }

            // 개수를 늘렸을 때 최대 입자 수에 막히지 않게 함께 키운다.
            if (intensity > 1f)
            {
                ParticleSystem.MainModule main = particle.main;
                main.maxParticles = Mathf.CeilToInt(main.maxParticles * intensity);
            }
        }
    }

    // constant 는 constantMax 와 같은 값을 가리키므로 모드에 맞는 값만 곱한다.
    private static ParticleSystem.MinMaxCurve Scale(ParticleSystem.MinMaxCurve count, float intensity)
    {
        switch (count.mode)
        {
            case ParticleSystemCurveMode.Constant:
                count.constant *= intensity;
                break;
            case ParticleSystemCurveMode.TwoConstants:
                count.constantMin *= intensity;
                count.constantMax *= intensity;
                break;
            default:
                count.curveMultiplier *= intensity;
                break;
        }

        return count;
    }
}
