using UnityEngine;

// 보스가 피해를 받으면 맞은 자리에서 피가 튀는 VFX 를 재생한다.
// 보스 루트(BossHealth 가 있는 오브젝트)에 붙인다.
// 피는 플레이어가 칼을 휘두른 방향으로 뿌려진다. 휘두른 방향은 플레이어 손 뼈의 움직임으로 잰다.
// VFX 프리팹은 앞쪽(+Z)이 맞은 면 바깥쪽, 오른쪽(+X)이 칼을 휘두른 방향(피 줄기가 뻗는 방향)이 되도록 만든다.
[RequireComponent(typeof(BossHealth))]
public class BossHitVfx : MonoBehaviour
{
    [Header("한손검 공격에 맞았을 때 재생할 피 튀김 VFX (끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _hitEffectPrefab;

    [Header("쌍검 공격에 맞았을 때 재생할 VFX (비워두면 한손검 VFX 를 쓴다)")]
    [SerializeField] private GameObject _dualBladeHitEffectPrefab;

    [Header("몸 표면에서 바깥쪽으로 띄우는 거리 (m). 망토·갑옷 두께만큼 둔다")]
    [SerializeField, Min(0f)] private float _surfaceOffset = 0.05f;

    [Header("피가 나오는 높이 범위 (보스 발밑 기준, m). 손 높이를 이 범위로 자른다")]
    [SerializeField] private Vector2 _hitHeightRange = new Vector2(0.6f, 1.7f);

    [Header("휘두른 방향을 모를 때 위쪽에서 무작위로 기울이는 최대 각도 (도)")]
    [SerializeField, Range(0f, 90f)] private float _maxRollAngle = 25f;

    [Header("휘두른 방향으로 인정하는 플레이어 손의 최소 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _minSwingSpeed = 1.5f;

    [Header("같은 순간 여러 번 맞아도 VFX 를 다시 내기까지의 최소 간격 (초)")]
    [SerializeField, Min(0f)] private float _minInterval = 0.05f;

    private BossHealth _bossHealth;
    private float _lastPlayTime = float.NegativeInfinity;

    // 피가 나올 몸 표면을 찾기 위한, 뼈를 따라 움직이는 몸통·팔다리 충돌체 (보스 루트의 큰 이동용 충돌체는 뺀다)
    private Collider[] _bodyColliders;

    // 칼을 휘두른 방향을 재기 위한 플레이어 오른손 뼈와 직전 위치·속도
    private Transform _playerHand;
    private Vector3 _previousHandPosition;
    private Vector3 _handVelocity;
    private bool _hasPreviousHand;

    private void Awake()
    {
        _bossHealth = GetComponent<BossHealth>();

        var bodyColliders = new System.Collections.Generic.List<Collider>();

        foreach (Collider bodyCollider in GetComponentsInChildren<Collider>(true))
        {
            if (bodyCollider.transform != transform)
                bodyColliders.Add(bodyCollider);
        }

        _bodyColliders = bodyColliders.ToArray();
    }

    private void Start()
    {
        PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
        Animator playerAnimator = (player != null) ? player.GetComponentInChildren<Animator>() : null;

        if (playerAnimator != null && playerAnimator.isHuman)
            _playerHand = playerAnimator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    private void OnEnable()
    {
        _bossHealth.Damaged += HandleDamaged;
    }

    private void OnDisable()
    {
        _bossHealth.Damaged -= HandleDamaged;
    }

    // 애니메이션이 뼈를 움직인 뒤의 손 위치로 속도를 잰다
    private void LateUpdate()
    {
        if (_playerHand == null) return;

        Vector3 position = _playerHand.position;

        if (_hasPreviousHand && Time.deltaTime > 0f)
            _handVelocity = (position - _previousHandPosition) / Time.deltaTime;

        _previousHandPosition = position;
        _hasPreviousHand = true;
    }

    private void HandleDamaged(DamageInfo damageInfo)
    {
        if (Time.time - _lastPlayTime < _minInterval) return;

        GameObject prefab = (damageInfo.IsDualBlade && _dualBladeHitEffectPrefab != null)
            ? _dualBladeHitEffectPrefab
            : _hitEffectPrefab;

        if (prefab == null) return;

        _lastPlayTime = Time.time;

        // 공격이 들어온 방향(공격자 → 보스)의 반대, 즉 맞은 면에서 몸 바깥쪽
        Vector3 outward = -damageInfo.HitDirection;
        outward.y = 0f;

        if (outward.sqrMagnitude < Mathf.Epsilon)
            outward = transform.forward;

        outward.Normalize();

        Vector3 position = FindBodySurface(damageInfo.HitPoint) + outward * _surfaceOffset;

        // 피 줄기(프리팹의 오른쪽 +X)가 칼을 휘두른 선을 따라 놓이도록 돌린다. LookRotation 의 오른쪽은 Cross(위, 앞)이다
        Vector3 swing = GetSwingDirection(outward);
        var up = Vector3.Cross(outward, swing);
        Instantiate(prefab, position, Quaternion.LookRotation(outward, up));
    }

    // 플레이어가 넘기는 맞은 지점은 보스 이동용 충돌체 경계 상자의 모서리라 몸에서 떨어져 있을 수 있다.
    // 칼을 쥔 손 높이에서 가장 가까운 몸통·팔다리 표면을 찾아 피가 몸에서 나오게 한다
    private Vector3 FindBodySurface(Vector3 hitPoint)
    {
        Vector3 query = hitPoint;
        float groundY = transform.position.y;

        if (_playerHand != null)
            query.y = _playerHand.position.y;

        query.y = Mathf.Clamp(query.y, groundY + _hitHeightRange.x, groundY + _hitHeightRange.y);

        Vector3 best = query;
        float bestDistance = float.PositiveInfinity;

        foreach (Collider bodyCollider in _bodyColliders)
        {
            if (bodyCollider == null || !bodyCollider.enabled || !bodyCollider.gameObject.activeInHierarchy) continue;

            Vector3 point = bodyCollider.ClosestPoint(query);
            float distance = (point - query).sqrMagnitude;

            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = point;
        }

        return best;
    }

    // 칼을 휘두른 방향을 맞은 면에 눕혀 쓴다. 모르면 위쪽에서 조금 기울인다
    private Vector3 GetSwingDirection(Vector3 outward)
    {
        var swing = Vector3.ProjectOnPlane(_handVelocity, outward);

        if (swing.magnitude >= _minSwingSpeed)
            return swing.normalized;

        return Quaternion.AngleAxis(Random.Range(-_maxRollAngle, _maxRollAngle), outward) * Vector3.up;
    }
}
