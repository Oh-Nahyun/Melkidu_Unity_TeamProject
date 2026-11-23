using UnityEngine;

// 일반 몬스터가 맞을 때 맞은 자리에서 피를 뿜는다. NormalMonsterHealth가 피해를 받은 직후 호출한다.
// 이펙트는 몬스터마다 처음 한 번만 만들어 재사용한다. 몬스터도 MonsterPool이 재사용하므로 따로 풀을 두지 않는다.
// 플레이어가 넘겨주는 맞은 위치는 충돌체를 감싸는 상자 위의 점이라 몸보다 바깥에 있다.
// 그래서 몸 충돌체 표면으로 옮긴 뒤 몸 안쪽으로 조금 당겨, 실제 몸에서 튀어나오는 것처럼 보이게 한다.
public class NormalMonsterBloodEffect : MonoBehaviour
{
    // 방향 벡터가 이보다 짧으면 방향을 알 수 없는 것으로 본다.
    private const float MinDirectionSqrMagnitude = 0.0001f;

    [Tooltip("혈흔 이펙트 프리팹(NormalMonsterBloodSpray가 붙은 것). 비워 두면 피가 나오지 않는다")]
    [SerializeField]
    private NormalMonsterBloodSpray _sprayPrefab;

    [Tooltip("맞은 위치를 맞출 몸 충돌체. 비워 두면 같은 오브젝트에서 찾는다")]
    [SerializeField]
    private Collider _bodyCollider;

    [Tooltip("충돌체 표면에서 몸 안쪽으로 당기는 거리(m). 충돌체가 실제 몸보다 크므로 그만큼 당긴다")]
    [SerializeField, Min(0f)]
    private float _surfaceInset = 0.1f;

    [Tooltip("피가 나오는 최소 높이(몬스터 루트 기준 로컬 값, 크기에 비례). 맞은 위치가 이보다 낮으면 이 높이로 올린다. 허리 아래는 풀에 가려지므로 가슴 높이로 둔다")]
    [SerializeField, Min(0f)]
    private float _minSprayHeight = 1.8f;

    [Tooltip("피가 위로 솟는 정도. 0이면 수평으로, 클수록 위로 뿜는다. 풀에 가려지지 않게 위로 올린다")]
    [SerializeField, Min(0f)]
    private float _upwardBias = 0.9f;

    [Tooltip("쌍검·넉백 공격일 때 피 양 배율")]
    [SerializeField, Min(0f)]
    private float _strongHitMultiplier = 1.6f;

    [Tooltip("죽는 일격일 때 피 양 배율")]
    [SerializeField, Min(0f)]
    private float _killMultiplier = 2.5f;

    private NormalMonsterBloodSpray _spray;

    private void Awake()
    {
        if (_bodyCollider == null)
        {
            _bodyCollider = GetComponent<Collider>();
        }

        if (_sprayPrefab != null)
        {
            _spray = Instantiate(_sprayPrefab, transform);
        }
    }

    // 맞은 자리에서 피를 뿜는다. 죽는 일격이면 더 많이 뿜고, 사방으로도 뿜는다.
    public void Spray(in DamageInfo damageInfo, bool isKill)
    {
        if (_spray == null)
            return;

        Vector3 toMonster = damageInfo.HitDirection;
        toMonster.y = 0f;
        if (toMonster.sqrMagnitude < MinDirectionSqrMagnitude)
        {
            toMonster = -transform.forward;
        }

        toMonster.Normalize();

        // 피는 몸 앞면(공격자 쪽)에서 공격자 쪽과 위로 튄다. 카메라가 플레이어 뒤에 있어 몸 뒤로 뿜으면 가려진다.
        Vector3 direction = (-toMonster + Vector3.up * _upwardBias).normalized;

        _spray.Spray(GetSurfacePoint(damageInfo.HitPoint, toMonster), direction, GetAmount(damageInfo, isKill));

        // 죽는 일격이면 몸 가운데에서 사방으로 한 번 더 크게 뿜는다.
        if (isKill)
        {
            _spray.SprayDeath(GetBodyCenter());
        }
    }

    // 몸 충돌체 가운데를 최소 높이 이상으로 올린 점. 충돌체가 없으면 최소 높이의 몬스터 중심이다.
    private Vector3 GetBodyCenter()
    {
        Vector3 center = _bodyCollider != null ? _bodyCollider.bounds.center : transform.position;
        center.y = Mathf.Max(center.y, transform.TransformPoint(Vector3.up * _minSprayHeight).y);
        return center;
    }

    // 맞은 위치를 최소 높이 이상으로 올리고, 몸 충돌체 표면으로 옮긴 뒤 몸 안쪽(공격 방향)으로 조금 당긴다.
    private Vector3 GetSurfacePoint(Vector3 hitPoint, Vector3 toMonster)
    {
        float minY = transform.TransformPoint(Vector3.up * _minSprayHeight).y;
        hitPoint.y = Mathf.Max(hitPoint.y, minY);
        Vector3 surface = _bodyCollider != null ? _bodyCollider.ClosestPoint(hitPoint) : hitPoint;
        return surface + toMonster * _surfaceInset;
    }

    private float GetAmount(in DamageInfo damageInfo, bool isKill)
    {
        float amount = 1f;
        if (damageInfo.IsDualBlade || damageInfo.Knockback != KnockbackType.None)
        {
            amount *= _strongHitMultiplier;
        }

        if (isKill)
        {
            amount *= _killMultiplier;
        }

        return amount;
    }
}
