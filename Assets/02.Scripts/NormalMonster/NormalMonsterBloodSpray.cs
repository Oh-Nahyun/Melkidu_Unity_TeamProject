using UnityEngine;

// 혈흔 이펙트 프리팹(VFX_NormalMonsterBlood)에 붙여, 세 겹의 파티클(비산 자국·핏방울·핏빛 안개)을 한 번에 뿜는다.
// 파티클은 월드 공간에서 움직이므로, 연속으로 맞아도 앞서 나온 피는 그대로 날아가고 새 피만 더해진다.
// 어디서 어느 방향으로 뿜을지는 맞은 쪽(NormalMonsterBloodEffect)이 정한다.
public class NormalMonsterBloodSpray : MonoBehaviour
{
    [Tooltip("가운데 얼룩에서 줄기와 점이 사방으로 튄 피 자국. 맞는 순간 짧게 터진다")]
    [SerializeField]
    private ParticleSystem _spatter;

    [Tooltip("길게 늘어나며 튀는 핏방울")]
    [SerializeField]
    private ParticleSystem _drops;

    [Tooltip("짧게 퍼지는 핏빛 안개")]
    [SerializeField]
    private ParticleSystem _mist;

    [Tooltip("일반 공격 한 번에 터지는 비산 자국 수")]
    [SerializeField, Min(0)]
    private int _spatterCount = 3;

    [Tooltip("일반 공격 한 번에 뿜는 핏방울 수")]
    [SerializeField, Min(0)]
    private int _dropCount = 45;

    [Tooltip("일반 공격 한 번에 뿜는 안개 수")]
    [SerializeField, Min(0)]
    private int _mistCount = 1;

    // position에서 direction 쪽으로 뿜는다. amount는 양의 배율이다(1 = 일반 공격).
    public void Spray(Vector3 position, Vector3 direction, float amount)
    {
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
        Emit(_spatter, _spatterCount, amount);
        Emit(_drops, _dropCount, amount);
        Emit(_mist, _mistCount, amount);
    }

    private static void Emit(ParticleSystem particle, int baseCount, float amount)
    {
        if (particle == null)
            return;

        int count = Mathf.RoundToInt(baseCount * amount);
        if (count > 0)
        {
            particle.Emit(count);
        }
    }
}
