using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 구역 하나의 잡몹 등장 지점 묶음. 자식 오브젝트 하나가 등장 지점 하나다.
// 웨이브 스포너는 플레이어에게서 먼 지점부터 골라 쓰고, 지점 위치를 NavMesh 위로 맞춰 받는다.
// 기획: 구역 가장자리에 여러 개 두고, 한 묶음은 한두 지점에 모아서 내보낸다 (「스테이지 · 정화」 6장)
public class MonsterSpawnPoints : MonoBehaviour
{
    // 지점에서 이 거리 안의 NavMesh 위치를 찾는다 (m)
    [SerializeField] private float _navMeshSearchRadius = 4f;

    [Header("씬 뷰 표시")]
    [SerializeField] private Color _gizmoColor = new Color(1f, 0.4f, 0.2f, 0.9f);

    [SerializeField] private float _gizmoRadius = 1.2f;

    // 지점이 바라보는 방향을 보여 주는 선의 길이 (m)
    [SerializeField] private float _gizmoForwardLength = 2.5f;

    private readonly List<Transform> _points = new List<Transform>();

    public int Count => _points.Count;

    private void Awake()
    {
        CollectPoints();
    }

    public Transform GetPoint(int index)
    {
        return _points[index];
    }

    // from에서 먼 지점부터 count개까지 result에 담는다. 높이는 무시하고 위에서 본 거리로 비교한다
    public void GetFarthestPoints(Vector3 from, int count, List<Transform> result)
    {
        result.Clear();
        result.AddRange(_points);
        result.Sort((a, b) => GetFlatSqrDistance(b.position, from).CompareTo(GetFlatSqrDistance(a.position, from)));

        if (result.Count > count)
            result.RemoveRange(count, result.Count - count);
    }

    // 지점 위치를 NavMesh 위로 맞춘다. 찾지 못하면 지점 위치를 그대로 주고 false를 돌려준다
    public bool TryGetSpawnPosition(Transform point, out Vector3 position)
    {
        if (NavMesh.SamplePosition(point.position, out NavMeshHit hit, _navMeshSearchRadius, NavMesh.AllAreas))
        {
            position = hit.position;
            return true;
        }

        position = point.position;
        return false;
    }

    private void CollectPoints()
    {
        _points.Clear();
        foreach (Transform child in transform)
            _points.Add(child);
    }

    private static float GetFlatSqrDistance(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x;
        float z = a.z - b.z;
        return x * x + z * z;
    }

    // 지점마다 원과 바라보는 방향을 그리고, NavMesh 위 실제 등장 위치까지 선을 잇는다. NavMesh가 없으면 빨간 X
    private void OnDrawGizmos()
    {
        foreach (Transform child in transform)
        {
            Gizmos.color = _gizmoColor;
            Gizmos.DrawWireSphere(child.position, _gizmoRadius);
            Gizmos.DrawLine(child.position, child.position + child.forward * _gizmoForwardLength);

            if (TryGetSpawnPosition(child, out Vector3 spawnPosition))
            {
                Gizmos.DrawLine(child.position, spawnPosition);
                Gizmos.DrawSphere(spawnPosition, _gizmoRadius * 0.4f);
                continue;
            }

            Gizmos.color = Color.red;
            Vector3 right = Vector3.right * _gizmoRadius;
            Vector3 forward = Vector3.forward * _gizmoRadius;
            Gizmos.DrawLine(child.position - right - forward, child.position + right + forward);
            Gizmos.DrawLine(child.position - right + forward, child.position + right - forward);
        }
    }
}
