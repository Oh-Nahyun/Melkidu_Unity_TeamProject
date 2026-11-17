using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 맞으면 조각나는 소품 (울타리·의자·나무더미·건초더미 등).
// 체력이 0이 되면 원래 모습을 숨기고 미리 잘라 둔 조각을 흩뿌린다.
// 조각은 잠시 뒤 바닥 아래로 가라앉으며 사라지고, 소품도 꺼진다.
// 조각은 Corpse 레이어라서 지면하고만 부딪히고 플레이어·적의 길을 막지 않는다.
// 길찾기 장애물(NavMeshObstacle)이 붙어 있으면 부서질 때 꺼서, 적이 그 자리로 지나갈 수 있게 한다.
// 위에 얹혀 있던 날아가는 소품(ScatterProp)은 부서질 때 물리를 켜서 아래로 떨어지게 한다.
[DisallowMultipleComponent]
public class BreakableProp : MonoBehaviour, IDamageable
{
    // 소품 위쪽으로 얹힌 소품을 찾는 높이 (m)
    private const float SupportedSearchHeight = 0.6f;

    // 소품 둘레로 얹힌 소품을 찾을 때 더하는 여유 (m)
    private const float SupportedSearchPadding = 0.05f;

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

    private float _hp;
    private bool _isBroken;
    private Coroutine _sinkRoutine;
    private readonly List<GameObject> _pieces = new List<GameObject>();

    public bool IsBroken => _isBroken;

    // 부서졌다. 소리·점수 등에서 구독한다
    public event Action<BreakableProp> Broken;

    private void Awake()
    {
        _hp = _maxHp;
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

    private void Break(DamageInfo damageInfo)
    {
        _isBroken = true;
        bool hasBounds = TryGetColliderBounds(out Bounds bounds);
        HideOriginal();

        if (hasBounds)
            ReleaseSupportedProps(bounds);

        if (_breakEffect != null)
            Instantiate(_breakEffect, transform.position, Quaternion.identity);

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

    // 소품 위(와 둘레)에 닿아 있던 날아가는 소품의 물리를 켜서, 받침이 사라지면 떨어지게 한다
    private static void ReleaseSupportedProps(Bounds bounds)
    {
        Vector3 center = bounds.center + Vector3.up * (SupportedSearchHeight / 2f);
        Vector3 halfExtents = bounds.extents + new Vector3(SupportedSearchPadding, SupportedSearchHeight / 2f, SupportedSearchPadding);
        Collider[] hits = Physics.OverlapBox(center, halfExtents, Quaternion.identity, 1 << Layers.Destructible,
            QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            ScatterProp scatter = hit.GetComponentInParent<ScatterProp>();
            if (scatter != null)
                scatter.Release();
        }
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
