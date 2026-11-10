using UnityEngine;

// 맞으면 날아가는 작은 소품 (컵·접시·통·항아리 등).
// 평소에는 움직이지 않다가 처음 맞을 때 리지드바디를 붙여 물리로 날아가고, 구르다가 멈춘다.
// 다시 맞으면 또 날아간다. 사라지지 않는다.
[DisallowMultipleComponent]
public class ScatterProp : MonoBehaviour, IDamageable
{
    // 맞은 방향으로 미는 힘 (충격량)
    [SerializeField] private float _hitForce = 4f;

    // 위로 띄우는 힘 (충격량)
    [SerializeField] private float _upwardForce = 2f;

    // 회전시키는 힘 (충격량)
    [SerializeField] private float _spinForce = 1f;

    // 쌍검 공격일 때 힘 배율
    [SerializeField] private float _dualBladeMultiplier = 1.5f;

    [SerializeField] private float _mass = 1f;

    private Rigidbody _body;

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (_body == null)
            _body = CreateBody();

        Vector3 direction = damageInfo.HitDirection;
        if (direction.sqrMagnitude < Mathf.Epsilon)
            direction = transform.position - damageInfo.HitPoint;

        direction.y = 0f;
        direction.Normalize();

        float multiplier = damageInfo.IsDualBlade ? _dualBladeMultiplier : 1f;
        _body.AddForce((direction * _hitForce + Vector3.up * _upwardForce) * multiplier, ForceMode.Impulse);
        _body.AddTorque(Random.insideUnitSphere * _spinForce * multiplier, ForceMode.Impulse);
    }

    private Rigidbody CreateBody()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();

        body.isKinematic = false;
        body.mass = _mass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        return body;
    }
}
