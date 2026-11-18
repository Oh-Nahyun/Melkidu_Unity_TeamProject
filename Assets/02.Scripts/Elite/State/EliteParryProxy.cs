using UnityEngine;

// 엘리트에서 멀리 떨어진 범위 공격(솟구치기·대지 빔 등)을 패링할 수 있게, 공격 위치에 두는 대리 패링 판정.
// 플레이어 패링은 플레이어 주변 Enemy 레이어 콜라이더에서 IParryable 을 찾으므로, 엘리트가 멀면 엘리트 몸을 찾지 못한다.
// 이 판정은 엘리트(EliteParryable)에 그대로 넘겨, 패링 결과와 보상은 엘리트를 직접 패링했을 때와 같다.
// 엘리트의 자식으로 두지 않는다. 자식이면 플레이어 공격이 이 콜라이더로 엘리트 IDamageable 을 찾아 엘리트를 맞히게 된다.
public class EliteParryProxy : MonoBehaviour, IParryable
{
    private EliteParryable _owner;

    public bool IsParryableAttackActive => _owner != null && _owner.IsParryableAttackActive;

    public bool IsHeavyAttackActive => _owner != null && _owner.IsHeavyAttackActive;

    // 물리 접촉 없이(excludeLayers) 플레이어 패링 검사에만 걸리는 작은 콜라이더를 가진 오브젝트를 만든다. 처음에는 꺼져 있다.
    public static EliteParryProxy Create(EliteParryable owner, float radius)
    {
        var proxyObject = new GameObject($"{owner.name} ParryProxy (Runtime)");
        proxyObject.layer = Layers.Enemy;
        proxyObject.SetActive(false);

        Rigidbody body = proxyObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        SphereCollider proxyCollider = proxyObject.AddComponent<SphereCollider>();
        proxyCollider.radius = radius;
        proxyCollider.excludeLayers = ~0;

        EliteParryProxy proxy = proxyObject.AddComponent<EliteParryProxy>();
        proxy._owner = owner;
        return proxy;
    }

    public ParryResult OnParried(in ParryContext context)
    {
        return _owner != null ? _owner.OnParried(context) : ParryResult.Blocked;
    }

    public void Place(Vector3 position)
    {
        transform.position = position;

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
    }

    public void Hide()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }
}
