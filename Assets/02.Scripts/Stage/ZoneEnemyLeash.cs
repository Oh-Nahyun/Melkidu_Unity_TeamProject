using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 전투 중인 구역(StageZone) 밖으로 나간 적(잡몹 · 엘리트 · 보스)을 구역 안으로 되돌린다.
public class ZoneEnemyLeash : MonoBehaviour
{
    // 되돌릴 위치 근처에서 NavMesh 위 지점을 찾는 거리 (m)
    private const float NavMeshSampleDistance = 3f;

    [Tooltip("경계에서 이만큼 안쪽으로 되돌린다 (m)")]
    [SerializeField, Min(0f)] private float _innerMargin = 1f;

    private readonly List<Enemy> _enemies = new List<Enemy>();
    private WaveStartArea[] _waveStartAreas;
    private BattleZone[] _battleZones;
    private StageZone _activeZone;

    private void Awake()
    {
        _waveStartAreas = FindObjectsByType<WaveStartArea>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _battleZones = new BattleZone[_waveStartAreas.Length];
        for (int i = 0; i < _waveStartAreas.Length; i++)
            _battleZones[i] = _waveStartAreas[i].GetComponent<BattleZone>();
    }

    private void OnEnable()
    {
        for (int i = 0; i < _waveStartAreas.Length; i++)
        {
            _waveStartAreas[i].WaveStartRequested += HandleWaveStarted;
            _waveStartAreas[i].ZoneCleared += HandleZoneCleared;

            if (_battleZones[i] != null)
            {
                _battleZones[i].OnEliteAppeared += HandleEliteAppeared;
                _battleZones[i].OnBossAppeared += HandleBossAppeared;
            }
        }
    }

    private void OnDisable()
    {
        for (int i = 0; i < _waveStartAreas.Length; i++)
        {
            if (_waveStartAreas[i] != null)
            {
                _waveStartAreas[i].WaveStartRequested -= HandleWaveStarted;
                _waveStartAreas[i].ZoneCleared -= HandleZoneCleared;
            }

            if (_battleZones[i] != null)
            {
                _battleZones[i].OnEliteAppeared -= HandleEliteAppeared;
                _battleZones[i].OnBossAppeared -= HandleBossAppeared;
            }
        }
    }

    private void LateUpdate()
    {
        if (_activeZone == null || CinematicManager.IsAnyPlaying)
            return;

        foreach (Enemy enemy in _enemies)
        {
            // 풀에 들어가 있는 잡몹 · 사라진 엘리트 · 죽은 적은 건너뛴다
            if (enemy.Root == null || !enemy.Root.gameObject.activeInHierarchy || enemy.IsDead())
            {
                enemy.HasEntered = false;
                continue;
            }

            if (_activeZone.Contains(enemy.Root.position))
            {
                enemy.HasEntered = true;
                continue;
            }

            if (enemy.HasEntered)
                PullInside(enemy);
        }
    }

    // 웨이브가 시작될 때 잡몹 목록을 한 번만 만든다
    private void HandleWaveStarted(WaveStartArea area)
    {
        _activeZone = area.Zone;
        _enemies.RemoveAll(enemy => enemy.IsMob || enemy.Root == null);

        foreach (NormalMonster mob in FindObjectsByType<NormalMonster>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            _enemies.Add(new Enemy(mob.transform, mob.GetComponent<NavMeshAgent>(), mob, null, null));
    }

    private void HandleZoneCleared(WaveStartArea area)
    {
        if (area.Zone != _activeZone)
            return;

        _activeZone = null;
        _enemies.Clear();
    }

    private void HandleEliteAppeared(GameObject instance)
    {
        EliteRig elite = instance.GetComponent<EliteRig>();
        if (elite != null)
            _enemies.Add(new Enemy(elite.transform, elite.Agent, null, elite, null));
    }

    private void HandleBossAppeared(GameObject instance)
    {
        BossHealth boss = instance.GetComponent<BossHealth>();
        if (boss != null)
            _enemies.Add(new Enemy(boss.transform, null, null, null, boss));
    }

    private void PullInside(Enemy enemy)
    {
        Vector3 position = enemy.Root.position;
        Vector3 target = GetInsidePoint(position);
        NavMeshAgent agent = enemy.Agent;

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            // NavMesh를 따라 옮겨 경로가 끊기지 않게 하고, 그래도 밖이면 NavMesh 위 지점으로 바로 옮긴다
            agent.Move(target - position);
            if (_activeZone.Contains(enemy.Root.position))
                return;

            if (NavMesh.SamplePosition(target, out NavMeshHit hit, NavMeshSampleDistance, agent.areaMask)
                && _activeZone.Contains(hit.position))
            {
                agent.Warp(hit.position);
                return;
            }
        }

        // 높이는 그대로 두고 수평 위치만 옮긴다
        enemy.Root.position = new Vector3(target.x, position.y, target.z);
    }

    // 경계에서 가장 가까운 점에서 _innerMargin만큼 안쪽 지점
    private Vector3 GetInsidePoint(Vector3 position)
    {
        Vector3 closest = GetClosestBoundaryPoint(position);
        Vector3 inward = closest - position;
        inward.y = 0f;

        if (inward.sqrMagnitude > 0.0001f)
        {
            Vector3 candidate = closest + inward.normalized * _innerMargin;
            if (_activeZone.Contains(candidate))
                return candidate;
        }

        Vector3 spawn = _activeZone.SpawnPoint.position;
        Vector3 toSpawn = spawn - closest;
        toSpawn.y = 0f;
        if (toSpawn.sqrMagnitude > 0.0001f)
        {
            Vector3 candidate = closest + toSpawn.normalized * Mathf.Min(_innerMargin, toSpawn.magnitude);
            if (_activeZone.Contains(candidate))
                return candidate;
        }

        return spawn;
    }

    // 위에서 내려다봤을 때 경계선 위에서 가장 가까운 점
    private Vector3 GetClosestBoundaryPoint(Vector3 position)
    {
        var flat = new Vector2(position.x, position.z);
        Vector2 best = flat;
        float bestSqrDistance = float.MaxValue;
        int count = _activeZone.PointCount;

        for (int i = 0; i < count; i++)
        {
            Vector3 a = _activeZone.GetWorldPoint(i);
            Vector3 b = _activeZone.GetWorldPoint((i + 1) % count);
            Vector2 point = GetClosestPointOnSegment(flat, new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            float sqrDistance = (point - flat).sqrMagnitude;
            if (sqrDistance < bestSqrDistance)
            {
                bestSqrDistance = sqrDistance;
                best = point;
            }
        }

        return new Vector3(best.x, position.y, best.y);
    }

    private static Vector2 GetClosestPointOnSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 segment = b - a;
        float lengthSqr = segment.sqrMagnitude;
        if (lengthSqr < 0.0001f)
            return a;

        float t = Mathf.Clamp01(Vector2.Dot(point - a, segment) / lengthSqr);
        return a + segment * t;
    }

    // 붙잡을 적 하나
    private class Enemy
    {
        public readonly Transform Root;
        public readonly NavMeshAgent Agent;
        private readonly NormalMonster _mob;
        private readonly EliteRig _elite;
        private readonly BossHealth _boss;

        // 이번 전투 구역 안에서 한 번이라도 보였는지
        public bool HasEntered;

        public bool IsMob => _mob != null;

        public Enemy(Transform root, NavMeshAgent agent, NormalMonster mob, EliteRig elite, BossHealth boss)
        {
            Root = root;
            Agent = agent;
            _mob = mob;
            _elite = elite;
            _boss = boss;
        }

        public bool IsDead()
        {
            if (_mob != null)
                return _mob.IsDead;

            if (_elite != null)
                return _elite.IsDead;

            return _boss != null && _boss.IsDead;
        }
    }
}
