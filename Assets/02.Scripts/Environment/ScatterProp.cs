using UnityEngine;

// 맞으면 날아가는 작은 소품 (컵·접시·통·항아리 등).
// 평소에는 키네마틱 리지드바디로 가만히 있다가, 맞으면 물리를 켜서 날아가고 구르다가 멈춘다.
// 적이 몸으로 부딪히면 적이 오는 반대쪽으로 밀려난다 (적은 길찾기에서 소품을 피하지 않고 그냥 지나간다).
// 다시 맞거나 부딪히면 또 날아간다. 사라지지 않는다.
// 받치고 있던 부서지는 소품이 부서지면(Release) 힘 없이 물리만 켜져 떨어진다.
[DisallowMultipleComponent]
public class ScatterProp : MonoBehaviour, IDamageable
{
    // 밀림 감지 자식 오브젝트 이름
    private const string PushSensorName = "PushSensor";

    // 감지 범위를 정할 때 쓸 콜라이더가 없을 때의 반지름 (m)
    private const float FallbackSensorRadius = 0.5f;

    // 맞은 방향으로 미는 힘 (충격량)
    [SerializeField] private float _hitForce = 4f;

    // 위로 띄우는 힘 (충격량)
    [SerializeField] private float _upwardForce = 2f;

    // 회전시키는 힘 (충격량)
    [SerializeField] private float _spinForce = 1f;

    // 쌍검 공격일 때 힘 배율
    [SerializeField] private float _dualBladeMultiplier = 1.5f;

    [SerializeField] private float _mass = 1f;

    // 공격에 맞을 때 소리 (클립 여러 개면 무작위). 몸으로 밀리거나 떨어질 때는 내지 않는다. 비워 두면 내지 않는다
    [SerializeField] private SoundCue _hitSound;

    [Header("몸으로 밀기")]
    // 이 레이어의 오브젝트가 닿으면 밀려난다
    [SerializeField] private LayerMask _pushLayers = 1 << Layers.Enemy;

    // 밀려날 때 옆으로 미는 힘 (충격량)
    [SerializeField] private float _pushForce = 2f;

    // 밀려날 때 위로 띄우는 힘 (충격량)
    [SerializeField] private float _pushUpwardForce = 0.5f;

    // 소품 크기에 더해 감지 범위를 넓히는 거리 (m)
    [SerializeField] private float _sensorPadding = 0.2f;

    // 한 번 밀린 뒤 다시 밀릴 때까지 기다리는 시간 (초)
    [SerializeField] private float _pushCooldown = 0.3f;

    private Rigidbody _body;
    private float _nextPushTime;

    private void Awake()
    {
        _body = CreateBody();
        CreatePushSensor();
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        Vector3 direction = damageInfo.HitDirection;
        if (direction.sqrMagnitude < Mathf.Epsilon)
            direction = transform.position - damageInfo.HitPoint;

        float multiplier = damageInfo.IsDualBlade ? _dualBladeMultiplier : 1f;
        Launch(direction, _hitForce * multiplier, _upwardForce * multiplier, _spinForce * multiplier);

        if (_hitSound != null && SoundManager.Instance != null)
            SoundManager.Instance.Play(_hitSound, transform.position);
    }

    // 받침이 사라졌을 때 힘을 주지 않고 물리만 켠다. 그대로 아래로 떨어진다
    public void Release()
    {
        if (_body == null || !_body.isKinematic)
            return;

        _body.isKinematic = false;
        _body.WakeUp();
    }

    private void OnTriggerEnter(Collider other)
    {
        TryPush(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryPush(other);
    }

    // 적이 닿으면 적 반대쪽으로 민다
    private void TryPush(Collider other)
    {
        if (Time.time < _nextPushTime)
            return;

        if ((_pushLayers.value & (1 << other.gameObject.layer)) == 0)
            return;

        _nextPushTime = Time.time + _pushCooldown;
        Launch(transform.position - other.transform.position, _pushForce, _pushUpwardForce, _spinForce);
    }

    // 물리를 켜고 수평 방향으로 날린다
    private void Launch(Vector3 direction, float force, float upwardForce, float spinForce)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < Mathf.Epsilon)
            direction = transform.forward;

        direction.Normalize();

        _body.isKinematic = false;
        _body.AddForce(direction * force + Vector3.up * upwardForce, ForceMode.Impulse);
        _body.AddTorque(Random.insideUnitSphere * spinForce, ForceMode.Impulse);
    }

    // 처음에는 키네마틱으로 두어 가만히 있게 한다. 키네마틱이어도 감지 트리거가 동작한다
    private Rigidbody CreateBody()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();

        body.isKinematic = true;
        body.mass = _mass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        return body;
    }

    // 소품을 감싸는 트리거를 자식으로 만든다.
    // 레이캐스트 무시 레이어에 두어 플레이어 공격 판정에 잡히지 않게 하고, 밀 레이어 외에는 아무것과도 반응하지 않게 한다
    private void CreatePushSensor()
    {
        Collider source = GetComponent<Collider>();
        Vector3 center = Vector3.zero;
        float radius = FallbackSensorRadius;
        if (source != null)
        {
            Bounds bounds = source.bounds;
            center = bounds.center;
            radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
        }

        var sensorObject = new GameObject(PushSensorName);
        sensorObject.layer = Physics.IgnoreRaycastLayer;
        sensorObject.transform.SetParent(transform, false);
        sensorObject.transform.position = source != null ? center : transform.position;

        SphereCollider sensor = sensorObject.AddComponent<SphereCollider>();
        sensor.isTrigger = true;
        sensor.excludeLayers = ~_pushLayers;

        // 부모 크기가 바뀌어 있어도 월드 기준 반지름이 되도록 나눈다
        float scale = Mathf.Max(sensorObject.transform.lossyScale.x, sensorObject.transform.lossyScale.z);
        sensor.radius = (radius + _sensorPadding) / Mathf.Max(scale, Mathf.Epsilon);
    }
}
