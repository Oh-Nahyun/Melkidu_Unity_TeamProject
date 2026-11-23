using UnityEngine;

// 혈흔 이펙트 프리팹(VFX_NormalMonsterBlood)에 붙여, 파티클(비산 자국·핏방울·핏빛 안개·붉은 빛·빛나는 핏방울)을 한 번에 뿜는다.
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

    [Tooltip("맞은 자리에서 순간 번쩍이는 붉은 빛(덧셈). 어두운 배경에서도 맞은 자리가 보이게 한다")]
    [SerializeField]
    private ParticleSystem _glowFlash;

    [Tooltip("붉게 빛나며 튀는 핏방울(덧셈)")]
    [SerializeField]
    private ParticleSystem _glowDrops;

    [Tooltip("일반 공격 한 번에 터지는 비산 자국 수")]
    [SerializeField, Min(0)]
    private int _spatterCount = 7;

    [Tooltip("일반 공격 한 번에 뿜는 핏방울 수")]
    [SerializeField, Min(0)]
    private int _dropCount = 70;

    [Tooltip("일반 공격 한 번에 뿜는 안개 수")]
    [SerializeField, Min(0)]
    private int _mistCount = 1;

    [Tooltip("일반 공격 한 번에 번쩍이는 빛 수. 세게 맞을수록 겹쳐 더 밝아진다")]
    [SerializeField, Min(0)]
    private int _glowFlashCount = 1;

    [Tooltip("일반 공격 한 번에 튀는 빛나는 핏방울 수")]
    [SerializeField, Min(0)]
    private int _glowDropCount = 18;

    [Header("죽을 때")]
    [Tooltip("죽을 때 몸에서 사방으로 굵게 뿜어져 나가는 핏줄기")]
    [SerializeField]
    private ParticleSystem _deathGush;

    [Tooltip("죽을 때 사방으로 크게 퍼지는 피 구름")]
    [SerializeField]
    private ParticleSystem _deathSpatter;

    [Tooltip("죽을 때 한 번에 뿜는 핏줄기 수")]
    [SerializeField, Min(0)]
    private int _deathGushCount = 220;

    [Tooltip("죽을 때 한 번에 퍼지는 피 구름 수")]
    [SerializeField, Min(0)]
    private int _deathSpatterCount = 20;

    // position에서 direction 쪽으로 뿜는다. amount는 양의 배율이다(1 = 일반 공격).
    public void Spray(Vector3 position, Vector3 direction, float amount)
    {
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
        Emit(_spatter, _spatterCount, amount);
        Emit(_drops, _dropCount, amount);
        Emit(_mist, _mistCount, amount);
        Emit(_glowFlash, _glowFlashCount, amount);
        Emit(_glowDrops, _glowDropCount, amount);
    }

    // 죽을 때 몸 가운데(center)에서 위·옆 사방으로 피를 뿜는다.
    // 맞은 방향으로 뿜는 Spray와 함께 부른다. 사방으로 뿜으므로 방향은 받지 않는다.
    public void SprayDeath(Vector3 center)
    {
        transform.SetPositionAndRotation(center, Quaternion.identity);
        Emit(_deathGush, _deathGushCount, 1f);
        Emit(_deathSpatter, _deathSpatterCount, 1f);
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
