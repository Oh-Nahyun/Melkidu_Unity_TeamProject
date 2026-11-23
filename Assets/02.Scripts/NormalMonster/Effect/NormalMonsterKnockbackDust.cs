using UnityEngine;

// 넉백 흙먼지 이펙트 프리팹(VFX_NormalMonsterKnockbackDust)에 붙여, 밀려나는 몬스터 발밑에 흙먼지·돌가루·끌린 자국을 낸다.
// 루트를 밀려나는 방향(+Z)으로 돌려 놓고 내므로, 돌가루는 앞으로 밀려 튀고 끌린 자국은 밀려난 방향으로 길게 눕는다.
// 파티클은 월드 공간에서 움직인다.
public class NormalMonsterKnockbackDust : MonoBehaviour
{
    // 바닥과 겹쳐 깜빡이지 않도록 살짝 띄우는 높이(m).
    private const float GroundOffset = 0.03f;

    [Tooltip("발밑에서 피어오르는 검붉은 흙먼지")]
    [SerializeField]
    private ParticleSystem _puff;

    [Tooltip("밀려나는 쪽으로 튀는 돌가루")]
    [SerializeField]
    private ParticleSystem _pebbles;

    [Tooltip("바닥에 남는 끌린 자국")]
    [SerializeField]
    private ParticleSystem _scrape;

    [Tooltip("밀려나기 시작할 때 한 번에 내는 흙먼지 수")]
    [SerializeField, Min(0)]
    private int _burstPuffCount = 8;

    [Tooltip("밀려나기 시작할 때 한 번에 튀는 돌가루 수")]
    [SerializeField, Min(0)]
    private int _burstPebbleCount = 10;

    [Tooltip("밀려나는 동안 한 번 남길 때마다 내는 흙먼지 수")]
    [SerializeField, Min(0)]
    private int _trailPuffCount = 3;

    [Tooltip("밀려나는 동안 한 번 남길 때마다 튀는 돌가루 수")]
    [SerializeField, Min(0)]
    private int _trailPebbleCount = 3;

    // 밀려나기 시작할 때 발밑에서 한 번 크게 튀긴다.
    public void PlayBurst(Vector3 position, Vector3 moveDirection)
    {
        Place(position, moveDirection);
        Emit(_puff, _burstPuffCount);
        Emit(_pebbles, _burstPebbleCount);
        Emit(_scrape, 1);
    }

    // 밀려나는 동안 지나간 자리에 흙먼지와 끌린 자국을 이어서 남긴다.
    public void EmitTrail(Vector3 position, Vector3 moveDirection)
    {
        Place(position, moveDirection);
        Emit(_puff, _trailPuffCount);
        Emit(_pebbles, _trailPebbleCount);
        Emit(_scrape, 1);
    }

    private void Place(Vector3 position, Vector3 moveDirection)
    {
        transform.SetPositionAndRotation(position + Vector3.up * GroundOffset, Quaternion.LookRotation(moveDirection));
    }

    private static void Emit(ParticleSystem particle, int count)
    {
        if (particle != null && count > 0)
        {
            particle.Emit(count);
        }
    }
}
