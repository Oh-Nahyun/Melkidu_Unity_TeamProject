using UnityEngine;

// 플레이어 탐색 및 거리 계산을 담당하는 헬퍼 클래스.
// 죽은 플레이어는 대상으로 보지 않는다. 대상이 죽으면 살아 있는 플레이어를 다시 찾는다.
public class EliteTargetFinder
{
    private readonly Transform _self;
    private readonly float _searchInterval;
    private Transform _target;
    private PlayerHealth _targetHealth;
    private float _searchTimer;

    public Transform Target => _target;
    public bool HasTarget => _target != null && !IsDead(_targetHealth);

    public EliteTargetFinder(Transform self, float searchInterval = 1f)
    {
        _self = self;
        _searchInterval = Mathf.Max(0.1f, searchInterval);
    }

    public void Initialize()
    {
        SetTarget(FindPlayer());
    }

    public void Update()
    {
        if (HasTarget)
        {
            return;
        }

        _searchTimer -= Time.deltaTime;
        if (_searchTimer > 0f)
        {
            return;
        }

        _searchTimer = _searchInterval;
        SetTarget(FindPlayer());
    }

    public float DistanceToTarget()
    {
        if (_target == null)
        {
            return float.MaxValue;
        }

        Vector3 self = _self.position;
        Vector3 target = _target.position;
        self.y = 0f;
        target.y = 0f;

        return Vector3.Distance(self, target);
    }

    private Transform FindPlayer()
    {
        CharacterController[] controllers = Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None);
        Transform nearest = null;
        float nearestSqrDistance = float.MaxValue;
        Vector3 self = _self.position;
        self.y = 0f;

        foreach (CharacterController controller in controllers)
        {
            if (controller.gameObject.layer != Layers.Player)
            {
                continue;
            }

            if (IsDead(controller.GetComponent<PlayerHealth>()))
            {
                continue;
            }

            Vector3 target = controller.transform.position;
            target.y = 0f;

            float sqrDistance = (target - self).sqrMagnitude;
            if (sqrDistance < nearestSqrDistance)
            {
                nearestSqrDistance = sqrDistance;
                nearest = controller.transform;
            }
        }

        return nearest;
    }

    // 체력을 찾는 GetComponent 는 대상이 바뀔 때만 한다.
    private void SetTarget(Transform target)
    {
        _target = target;
        _targetHealth = target != null ? target.GetComponent<PlayerHealth>() : null;
    }

    // PlayerHealth 가 없는 대상(테스트용 플레이어 등)은 살아 있는 것으로 본다.
    private static bool IsDead(PlayerHealth health)
    {
        return health != null && health.IsDead;
    }
}
