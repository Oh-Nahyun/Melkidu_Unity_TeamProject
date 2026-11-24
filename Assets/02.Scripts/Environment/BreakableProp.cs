using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 맞으면 조각나는 소품 (울타리·의자·나무더미·건초더미·접시·항아리 등).
// 체력이 0이 되면 원래 모습을 숨기고 미리 잘라 둔 조각을 흩뿌린다.
// 조각은 잠시 뒤 바닥 아래로 가라앉으며 사라지고, 소품도 꺼진다.
// 조각은 Corpse 레이어라서 지면하고만 부딪히고 플레이어·적의 길을 막지 않는다.
// 길찾기 장애물(NavMeshObstacle)이 붙어 있으면 부서질 때 꺼서, 적이 그 자리로 지나갈 수 있게 한다.
// 위에 얹혀 있던 날아가는 소품(ScatterProp)은 부서질 때 물리를 켜서 아래로 떨어지게 하고,
// 얹혀 있던 부서지는 소품(접시·항아리 등)은 받침이 없어지면 물리로 떨어지다가 바닥 등에 부딪히면 부서진다.
// 작은 도기류처럼 _breakOnEnemyContact를 켠 소품은 적이 몸으로 부딪혀도 부서진다 (길찾기 장애물로 두지 않으므로 적이 그냥 지나간다).
[DisallowMultipleComponent]
public class BreakableProp : MonoBehaviour, IDamageable
{
    // 소품 위쪽으로 얹힌 소품을 찾는 높이 (m)
    private const float SupportedSearchHeight = 0.6f;

    // 소품 둘레로 얹힌 소품을 찾을 때 더하는 여유 (m)
    private const float SupportedSearchPadding = 0.05f;

    // 받침이 남아 있는지 볼 때, 소품 바닥 아래로 확인하는 두께 (m)
    private const float SupportCheckDepth = 0.15f;

    // 받침을 확인할 때 소품 바닥 넓이를 이만큼으로 줄여서 본다 (옆 소품에 살짝 걸친 것은 받침으로 보지 않는다)
    private const float SupportFootprintScale = 0.5f;

    // 떨어지다 이 속도(m/s) 이상으로 부딪히면 부서진다
    private const float FallBreakSpeed = 1f;

    // 떨어지기 시작한 뒤 이 시간(초)이 지나면 부딪히지 않았어도 부서진다 (어딘가에 걸려 멈춘 경우)
    private const float FallBreakTimeout = 3f;

    // 받침으로 보지 않는 레이어 (캐릭터 · 판정 · 조각 · 결계 · 감지 영역)
    private const int NonSupportLayers = (1 << Layers.Player) | (1 << Layers.Enemy) | (1 << Layers.PlayerAttack)
        | (1 << Layers.EnemyAttack) | (1 << Layers.Corpse) | (1 << Layers.Barrier) | (1 << Layers.Trigger);

    [SerializeField] private float _maxHp = 1f;

    // 미리 잘라 둔 조각. 비어 있으면 조각 없이 바로 사라진다
    [SerializeField] private BreakChunkSet _chunkSet;

    [Header("조각 튀기기")]
    // 맞은 방향으로 미는 힘 (충격량)
    [SerializeField] private float _breakForce = 3f;

    // 맞은 지점에서 바깥으로 퍼지는 힘 (충격량)
    [SerializeField] private float _spreadForce = 1.5f;

    // 위로 띄우는 힘 (충격량)
    [SerializeField] private float _upwardForce = 1.5f;

    [SerializeField] private float _spinForce = 0.5f;

    // 쌍검 공격일 때 힘 배율
    [SerializeField] private float _dualBladeMultiplier = 1.5f;

    [SerializeField] private float _chunkMass = 1f;

    [Header("사라지기")]
    // 부서진 뒤 가라앉기 시작할 때까지 (초)
    [SerializeField] private float _sinkDelay = 2f;

    // 가라앉는 데 걸리는 시간 (초)
    [SerializeField] private float _sinkDuration = 1f;

    // 조각 높이에 더해 더 내려가는 거리 (m)
    [SerializeField] private float _extraSinkDepth = 0.5f;

    // 부서질 때 만들 이펙트 (먼지·나뭇조각 파티클 등). 비워 두면 만들지 않는다
    [SerializeField] private GameObject _breakEffect;

    // 부서질 때 소리 (클립 여러 개면 무작위). 비워 두면 내지 않는다. 소품 효과음 메뉴가 이름에 맞춰 넣는다
    [SerializeField] private SoundCue _breakSound;

    [Header("몸으로 부딪히면 부서짐")]
    // 켜면 적이 몸으로 부딪혀도 부서진다. 작은 도기류(접시·항아리)에 쓴다
    [SerializeField] private bool _breakOnEnemyContact;

    // 이 레이어의 오브젝트가 닿으면 부서진다
    [SerializeField] private LayerMask _contactLayers = 1 << Layers.Enemy;

    // 소품 크기에 더해 감지 범위를 넓히는 거리 (m)
    [SerializeField] private float _contactPadding = 0.1f;

    private float _hp;
    private bool _isBroken;
    private bool _isFalling;
    private float _fallStartTime;
    private Coroutine _sinkRoutine;
    private readonly List<GameObject> _pieces = new List<GameObject>();

    public bool IsBroken => _isBroken;

    // 적이 부딪히면 부서지는 소품인지. 길찾기 굽기에서 장애물로 두지 않을 때 쓴다
    public bool BreaksOnEnemyContact => _breakOnEnemyContact;

    // 부서졌다. 소리·점수 등에서 구독한다
    public event Action<BreakableProp> Broken;

    private void Awake()
    {
        _hp = _maxHp;

        if (_breakOnEnemyContact)
            CreateContactSensor();
    }

    // 받침이 없어져 떨어지는 중이면, 부딪히거나 오래 걸려 있을 때 부서진다
    private void Update()
    {
        if (_isFalling && !_isBroken && Time.time - _fallStartTime >= FallBreakTimeout)
            Break(new DamageInfo(_hp, transform.position, Vector3.zero, false));
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!_isFalling || _isBroken || collision.relativeVelocity.magnitude < FallBreakSpeed)
            return;

        Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        Break(new DamageInfo(_hp, point, collision.relativeVelocity, false));
    }

    private void OnDisable()
    {
        if (_sinkRoutine == null)
            return;

        StopCoroutine(_sinkRoutine);
        _sinkRoutine = null;
        DestroyPieces();
    }

    public void TakeDamage(DamageInfo damageInfo)
    {
        if (_isBroken)
            return;

        _hp -= damageInfo.Damage;
        if (_hp > 0f)
            return;

        Break(damageInfo);
    }

    // 적이 닿으면 적이 오는 쪽에서 맞은 것처럼 부서진다
    private void OnTriggerEnter(Collider other)
    {
        if (_isBroken || !_breakOnEnemyContact)
            return;

        if ((_contactLayers.value & (1 << other.gameObject.layer)) == 0)
            return;

        Vector3 direction = transform.position - other.transform.position;
        Break(new DamageInfo(_hp, transform.position, direction, false));
    }

    private void Break(DamageInfo damageInfo)
    {
        _isBroken = true;
        _isFalling = false;

        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null)
            body.isKinematic = true;

        bool hasBounds = TryGetColliderBounds(out Bounds bounds);
        HideOriginal();

        if (hasBounds)
            ReleaseSupportedProps(bounds);

        if (_breakEffect != null)
            Instantiate(_breakEffect, transform.position, Quaternion.identity);

        if (_breakSound != null && SoundManager.Instance != null)
            SoundManager.Instance.Play(_breakSound, hasBounds ? bounds.center : transform.position);

        SpawnPieces(damageInfo);
        Broken?.Invoke(this);
        _sinkRoutine = StartCoroutine(SinkAndRemove());
    }

    private void HideOriginal()
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
            renderer.enabled = false;

        foreach (Collider collider in GetComponentsInChildren<Collider>())
            collider.enabled = false;

        foreach (NavMeshObstacle obstacle in GetComponentsInChildren<NavMeshObstacle>())
            obstacle.enabled = false;
    }

    // 켜져 있는 충돌체를 모두 감싸는 월드 상자
    private bool TryGetColliderBounds(out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Collider collider in GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger)
                continue;

            if (found)
            {
                bounds.Encapsulate(collider.bounds);
            }
            else
            {
                bounds = collider.bounds;
                found = true;
            }
        }

        return found;
    }

    // 소품 위(와 둘레)에 닿아 있던 날아가는 소품의 물리를 켜서, 받침이 사라지면 떨어지게 한다.
    // 얹혀 있던 부서지는 소품(접시·항아리 등)은 아래에 받칠 것이 더 없으면 떨어진다 (선반 아래 칸에 놓인 것도 포함)
    private void ReleaseSupportedProps(Bounds bounds)
    {
        Vector3 center = bounds.center + Vector3.up * (SupportedSearchHeight / 2f);
        Vector3 halfExtents = bounds.extents + new Vector3(SupportedSearchPadding, SupportedSearchHeight / 2f, SupportedSearchPadding);
        Collider[] hits = Physics.OverlapBox(center, halfExtents, Quaternion.identity, 1 << Layers.Destructible,
            QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            ScatterProp scatter = hit.GetComponentInParent<ScatterProp>();
            if (scatter != null)
            {
                scatter.Release();
                continue;
            }

            // 땅 위에 서 있는 옆 소품(이어진 울타리 등)은 받침이 남아 있으므로 그대로 둔다
            BreakableProp supported = hit.GetComponentInParent<BreakableProp>();
            if (supported == null || supported == this || supported._isBroken || supported._isFalling)
                continue;

            if (!supported.HasSupportBelow())
                supported.StartFalling();
        }
    }

    // 소품 바닥 바로 아래에 받쳐 주는 충돌체(땅 · 다른 소품 등)가 있는지
    private bool HasSupportBelow()
    {
        if (!TryGetColliderBounds(out Bounds bounds))
            return true;

        var halfExtents = new Vector3(bounds.extents.x * SupportFootprintScale, SupportCheckDepth / 2f, bounds.extents.z * SupportFootprintScale);
        var center = new Vector3(bounds.center.x, bounds.min.y - SupportCheckDepth / 2f + 0.02f, bounds.center.z);
        Collider[] hits = Physics.OverlapBox(center, halfExtents, Quaternion.identity, ~NonSupportLayers, QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            if (!hit.transform.IsChildOf(transform))
                return true;
        }

        return false;
    }

    // 물리를 켜서 떨어뜨린다. 부딪히면(OnCollisionEnter) 부서진다
    private void StartFalling()
    {
        _isFalling = true;
        _fallStartTime = Time.time;

        // 움직이는 물체의 메시 충돌체는 볼록이어야 한다
        foreach (MeshCollider meshCollider in GetComponentsInChildren<MeshCollider>())
            meshCollider.convex = true;

        foreach (NavMeshObstacle obstacle in GetComponentsInChildren<NavMeshObstacle>())
            obstacle.enabled = false;

        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();

        body.mass = _chunkMass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.isKinematic = false;
        body.WakeUp();
    }

    // 소품을 감싸는 감지 트리거를 자식으로 만든다.
    // 레이캐스트 무시 레이어에 두어 플레이어 공격 판정에 잡히지 않게 하고, 닿을 레이어 외에는 아무것과도 반응하지 않게 한다.
    // 트리거 이벤트를 받으려면 리지드바디가 필요하므로 움직이지 않는 키네마틱으로 붙인다
    private void CreateContactSensor()
    {
        if (!TryGetColliderBounds(out Bounds bounds))
            return;

        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();

        body.isKinematic = true;

        var sensorObject = new GameObject("ContactSensor");
        sensorObject.layer = Physics.IgnoreRaycastLayer;
        sensorObject.transform.SetParent(transform, false);
        sensorObject.transform.position = bounds.center;

        SphereCollider sensor = sensorObject.AddComponent<SphereCollider>();
        sensor.isTrigger = true;
        sensor.excludeLayers = ~_contactLayers;

        // 부모 크기가 바뀌어 있어도 월드 기준 반지름이 되도록 나눈다
        float radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + _contactPadding;
        float scale = Mathf.Max(sensorObject.transform.lossyScale.x, sensorObject.transform.lossyScale.z);
        sensor.radius = radius / Mathf.Max(scale, Mathf.Epsilon);
    }

    private void SpawnPieces(DamageInfo damageInfo)
    {
        if (_chunkSet == null)
            return;

        Vector3 direction = damageInfo.HitDirection;
        direction.y = 0f;
        if (direction.sqrMagnitude > Mathf.Epsilon)
            direction.Normalize();

        float multiplier = damageInfo.IsDualBlade ? _dualBladeMultiplier : 1f;

        foreach (BreakChunkSet.Chunk chunk in _chunkSet.Chunks)
        {
            var piece = new GameObject($"{name}_Piece");
            piece.layer = Layers.Corpse;
            piece.transform.SetPositionAndRotation(transform.TransformPoint(chunk.LocalPosition), transform.rotation);
            piece.transform.localScale = transform.lossyScale;

            piece.AddComponent<MeshFilter>().sharedMesh = chunk.Mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = chunk.Materials;
            piece.AddComponent<BoxCollider>();

            Rigidbody body = piece.AddComponent<Rigidbody>();
            body.mass = _chunkMass;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            Vector3 spread = piece.transform.position - damageInfo.HitPoint;
            spread.y = 0f;
            if (spread.sqrMagnitude > Mathf.Epsilon)
                spread.Normalize();

            Vector3 impulse = direction * _breakForce + spread * _spreadForce + Vector3.up * _upwardForce;
            body.AddForce(impulse * multiplier, ForceMode.Impulse);
            body.AddTorque(UnityEngine.Random.insideUnitSphere * _spinForce * multiplier, ForceMode.Impulse);

            _pieces.Add(piece);
        }
    }

    // 잠시 기다린 뒤 조각을 멈추고 바닥 아래로 내려 없앤다
    private IEnumerator SinkAndRemove()
    {
        yield return new WaitForSeconds(_sinkDelay);

        var starts = new Vector3[_pieces.Count];
        float[] depths = new float[_pieces.Count];
        for (int i = 0; i < _pieces.Count; i++)
        {
            GameObject piece = _pieces[i];
            piece.GetComponent<Rigidbody>().isKinematic = true;
            piece.GetComponent<Collider>().enabled = false;
            starts[i] = piece.transform.position;
            depths[i] = piece.GetComponent<Renderer>().bounds.size.y + _extraSinkDepth;
        }

        float elapsed = 0f;
        while (elapsed < _sinkDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / _sinkDuration);
            for (int i = 0; i < _pieces.Count; i++)
                _pieces[i].transform.position = starts[i] + Vector3.down * (depths[i] * t);

            yield return null;
        }

        _sinkRoutine = null;
        DestroyPieces();
        gameObject.SetActive(false);
    }

    private void DestroyPieces()
    {
        foreach (GameObject piece in _pieces)
        {
            if (piece != null)
                Destroy(piece);
        }

        _pieces.Clear();
    }
}
