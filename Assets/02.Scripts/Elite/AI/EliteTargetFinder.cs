using UnityEngine;

// 플레이어 탐색 및 거리 계산을 담당하는 헬퍼 클래스.
public class EliteTargetFinder
{
    private readonly Transform _self;
    private readonly float _searchInterval;
    private Transform _target;
    private float _searchTimer;

    public Transform Target => _target;
    public bool HasTarget => _target != null;

    public EliteTargetFinder(Transform self, float searchInterval = 1f)
    {
        _self = self;
        _searchInterval = Mathf.Max(0.1f, searchInterval);
    }

    public void Initialize()
    {
        _target = FindPlayer();
    }

    public void Update()
    {
        if (_target != null)
        {
            return;
        }

        _searchTimer -= Time.deltaTime;
        if (_searchTimer > 0f)
        {
            return;
        }

        _searchTimer = _searchInterval;
        _target = FindPlayer();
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
}
