using UnityEngine;

// 효과 프리팹이 몇 m 반지름 기준으로 만들어졌는지 적어 둔다.
// EliteVfx 가 생성할 때 공격 반지름에 맞춰 키우므로, 공격 데이터의 Radius 하나로 판정과 효과 크기가 함께 바뀐다.
public class EliteVfxRadiusScale : MonoBehaviour
{
    [Tooltip("이 효과를 만들 때 기준으로 삼은 공격 반지름(Radius, m). 부채꼴은 길이, 직선(Line)은 폭의 절반이다.")]
    [SerializeField, Min(0.01f)] private float _designRadius = 3.5f;

    public float GetScale(float radius)
    {
        return radius / _designRadius;
    }

    // 트랜스폼을 키우면 거리와 속도는 따라 커지지만 중력과 공기 저항은 그대로라 궤적이 달라진다. 함께 맞춘다.
    public void Apply(float scale)
    {
        if (scale <= 0f || Mathf.Approximately(scale, 1f))
            return;

        foreach (ParticleSystem particle in GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particle.main;
            main.gravityModifierMultiplier *= scale;

            // 속도에 비례하는 저항은 속도가 커진 만큼 세지므로 배율로 나눠 같은 비율로 감속하게 한다.
            ParticleSystem.LimitVelocityOverLifetimeModule limit = particle.limitVelocityOverLifetime;
            if (limit.enabled && limit.multiplyDragByParticleVelocity)
            {
                limit.dragMultiplier /= scale;
            }
        }
    }
}
