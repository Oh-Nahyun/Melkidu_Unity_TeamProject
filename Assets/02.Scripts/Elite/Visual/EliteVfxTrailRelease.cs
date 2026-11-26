using UnityEngine;

// 투사체 외형 루트에 붙인다. 투사체가 사라질 때 월드 공간 파티클(연기·불꽃 꼬리 등)을 떼어 내
// 새로 뿜지 않게 멈추고, 이미 나온 입자가 수명을 마칠 때까지 남겨 둔다. 꼬리가 한순간에 끊기지 않게 하기 위함이다.
public class EliteVfxTrailRelease : MonoBehaviour
{
    public static void ReleaseFrom(GameObject projectile)
    {
        if (projectile == null)
            return;

        foreach (EliteVfxTrailRelease release in projectile.GetComponentsInChildren<EliteVfxTrailRelease>())
        {
            release.Release();
        }
    }

    private void Release()
    {
        foreach (ParticleSystem particle in GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = particle.main;
            if (main.simulationSpace != ParticleSystemSimulationSpace.World)
                continue;

            particle.transform.SetParent(null, true);
            particle.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(particle.gameObject, main.startLifetime.constantMax);
        }
    }
}
