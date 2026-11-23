using System;
using UnityEngine;

// 주변 적과의 거리 단계. 카메라가 전투 구도를 정할 때 쓴다
public enum CombatRange
{
    None, // 주변에 적이 없음 (탐색)
    Far,  // 감지 최대 거리 안에 적이 있음
    Near  // 가까운 거리 안에 적이 있음
}

// 주변 적을 감지해 전투 거리 단계를 정하고, 타깃 고정(엘리트·보스만)을 관리한다
public class PlayerTargeting : MonoBehaviour
{
    [Header("주변 적 감지 설정값")]
    [SerializeField] private float _farDetectRadius = 15f;  // 이 거리 안에 적이 들어오면 전투 시작 (먼 단계)

    [SerializeField] private float _nearDetectRadius = 7f;  // 이 거리 안에 적이 들어오면 가까운 단계
    [SerializeField] private float _combatExitDelay = 2f;   // 적이 없는 상태가 이 시간 이어지면 전투 종료
    [SerializeField] private float _scanInterval = 0.2f;    // 주변 적 감지 주기 (초)

    [Header("타깃 고정 설정값")]
    [SerializeField] private float _lockOnRange = 20f;      // 고정할 대상을 찾는 거리

    [SerializeField] private float _lockOnReleaseRange = 25f; // 이 거리보다 멀어지면 고정 해제

    // 은신이 끝난 뒤 다시 고정하기까지 기다리는 시간. 등장 위치를 카메라가 바로 알려주지 않게 한다
    [SerializeField] private float _relockDelayAfterStealth = 1.5f;

    // 적 종류. 보스는 전투 구도를 먼 단계까지만 쓰고, 일반 몬스터는 고정 대상이 아니다
    public enum EnemyRank
    {
        Normal,
        Elite,
        Boss
    }

    // 상수
    private const int MaxScanTargets = 32;
    private const int EnemyMask = 1 << Layers.Enemy;

    // 필드값
    private readonly Collider[] _scanResults = new Collider[MaxScanTargets];
    private CombatRange _combatRange;
    private float _lastEnemySeenTime = float.NegativeInfinity;
    private float _scanTimer;
    private Collider _lockOnCollider;
    private Transform _lockOnTarget;
    private bool _isLockedOn;
    private bool _isLockOnTargetBoss;
    private BossMove _lockOnBossMove;
    private Transform _nearbyBoss;

    // 은신으로 잠시 풀어 둔 고정 대상. 은신이 끝나면 다시 고정한다
    private Collider _suspendedCollider;
    private Transform _suspendedTarget;
    private BossMove _suspendedBossMove;
    private float _relockTime = float.PositiveInfinity; // 은신이 끝난 뒤 다시 고정할 시각 (은신 중에는 무한대)

    // 프로퍼티
    public CombatRange CombatRange => _combatRange;
    public bool IsLockedOn => _isLockedOn;
    public Transform LockOnTarget => _lockOnTarget;

    // 카메라가 바라볼 고정 대상의 중심 위치
    public Vector3 LockOnPoint => _lockOnCollider.bounds.center;

    // 이벤트: 고정 대상이 바뀔 때 (해제되면 null). UI 타깃 표시 등이 구독한다
    public event Action<Transform> LockOnTargetChanged;

    private void Update()
    {
        UpdateSuspendedLockOn();
        UpdateLockOnValidity();

        _scanTimer -= Time.deltaTime;
        if (_scanTimer > 0f) return;

        _scanTimer = _scanInterval;
        UpdateCombatRange();
    }

    // 고정 중이면 해제하고, 아니면 시야 방향에 가장 가까운 엘리트·보스를 고정한다
    public void ToggleLockOn(Vector3 viewForward)
    {
        // 은신 중 직접 누르면 자동 재고정을 취소하고 플레이어 입력을 따른다
        ClearSuspendedLockOn();

        if (_isLockedOn)
        {
            ReleaseLockOn();
            return;
        }

        if (TryFindLockOnTarget(viewForward, out Collider targetCollider, out Transform target, out bool isBoss))
        {
            SetLockOnTarget(targetCollider, target, isBoss);
        }
    }

    public void ReleaseLockOn()
    {
        ClearSuspendedLockOn();

        if (!_isLockedOn) return;

        SetLockOnTarget(null, null, false);
    }

    // 보스까지의 거리. 고정한 보스가 우선이고, 없으면 주변에서 감지된 보스를 쓴다. 보스전 카메라 거리에 쓴다
    public bool TryGetBossDistance(out float distance)
    {
        Transform boss = _isLockOnTargetBoss ? _lockOnTarget : _nearbyBoss;
        if (boss == null)
        {
            distance = 0f;
            return false;
        }

        distance = Vector3.Distance(transform.position, boss.position);
        return true;
    }

    private void SetLockOnTarget(Collider targetCollider, Transform target, bool isBoss)
    {
        _lockOnCollider = targetCollider;
        _lockOnTarget = target;
        _isLockedOn = target != null;
        _isLockOnTargetBoss = isBoss;
        _lockOnBossMove = isBoss ? target.GetComponent<BossMove>() : null;

        LockOnTargetChanged?.Invoke(target);
        Debug.Log($"[PlayerTargeting] 타깃 고정: {(target != null ? target.name : "해제")}");
    }

    // 고정 대상이 은신하면 잠시 풀어 두고, 죽거나 사라지거나 너무 멀어지면 고정을 푼다
    private void UpdateLockOnValidity()
    {
        if (!_isLockedOn) return;

        if (!IsValidLockOnTarget(_lockOnCollider, _lockOnTarget))
        {
            ReleaseLockOn();
            return;
        }

        if (IsStealthed(_lockOnBossMove)) SuspendLockOn();
    }

    // 은신 동안 고정을 풀고 대상을 기억해 둔다
    private void SuspendLockOn()
    {
        _suspendedCollider = _lockOnCollider;
        _suspendedTarget = _lockOnTarget;
        _suspendedBossMove = _lockOnBossMove;

        SetLockOnTarget(null, null, false);
    }

    // 기억해 둔 대상의 은신이 끝나고 일정 시간이 지나면 다시 고정한다. 그 사이 죽거나 멀어졌으면 다시 잡지 않는다
    private void UpdateSuspendedLockOn()
    {
        if (_suspendedTarget == null) return;

        // 은신 중이거나, 기다리는 동안 다시 은신하면 대기 시간을 처음부터 다시 잰다
        if (IsStealthed(_suspendedBossMove))
        {
            _relockTime = float.PositiveInfinity;
            return;
        }

        if (float.IsPositiveInfinity(_relockTime)) _relockTime = Time.time + _relockDelayAfterStealth;
        if (Time.time < _relockTime) return;

        if (IsValidLockOnTarget(_suspendedCollider, _suspendedTarget))
        {
            SetLockOnTarget(_suspendedCollider, _suspendedTarget, true);
        }

        ClearSuspendedLockOn();
    }

    private void ClearSuspendedLockOn()
    {
        _suspendedCollider = null;
        _suspendedTarget = null;
        _suspendedBossMove = null;
        _relockTime = float.PositiveInfinity;
    }

    // 고정 대상이 살아 있고, 활성 상태이며, 해제 거리 안에 있는지
    private bool IsValidLockOnTarget(Collider targetCollider, Transform target)
    {
        if (targetCollider == null || target == null) return false;
        if (!targetCollider.enabled || !targetCollider.gameObject.activeInHierarchy) return false;
        if (!TryGetLivingEnemy(targetCollider, out _, out _)) return false;

        float releaseRangeSqr = _lockOnReleaseRange * _lockOnReleaseRange;
        return (target.position - transform.position).sqrMagnitude <= releaseRangeSqr;
    }

    // 적이 감지되면 단계를 바로 바꾸고, 적이 없으면 일정 시간이 지난 뒤에 전투를 끝낸다
    private void UpdateCombatRange()
    {
        CombatRange detectedRange = DetectCombatRange();
        if (detectedRange != CombatRange.None)
        {
            _combatRange = detectedRange;
            _lastEnemySeenTime = Time.time;
            return;
        }

        if (Time.time - _lastEnemySeenTime >= _combatExitDelay)
        {
            _combatRange = CombatRange.None;
        }
    }

    private CombatRange DetectCombatRange()
    {
        int count = Physics.OverlapSphereNonAlloc(
            transform.position,
            _farDetectRadius,
            _scanResults,
            EnemyMask,
            QueryTriggerInteraction.Ignore
        );

        float nearRadiusSqr = _nearDetectRadius * _nearDetectRadius;
        CombatRange result = CombatRange.None;
        _nearbyBoss = null;

        for (int i = 0; i < count; i++)
        {
            if (!TryGetLivingEnemy(_scanResults[i], out Transform enemy, out EnemyRank rank)) continue;

            if (result == CombatRange.None) result = CombatRange.Far;

            // 보스는 단계 대신 거리로 카메라 거리를 정한다 (TryGetBossDistance)
            if (rank == EnemyRank.Boss)
            {
                _nearbyBoss = enemy;
                continue;
            }

            if ((enemy.position - transform.position).sqrMagnitude <= nearRadiusSqr) result = CombatRange.Near;
        }

        return result;
    }

    // 시야 방향과 각도 차이가 가장 작은 엘리트·보스를 찾는다
    private bool TryFindLockOnTarget(
        Vector3 viewForward,
        out Collider targetCollider,
        out Transform target,
        out bool isBoss
    )
    {
        targetCollider = null;
        target = null;
        isBoss = false;

        int count = Physics.OverlapSphereNonAlloc(
            transform.position,
            _lockOnRange,
            _scanResults,
            EnemyMask,
            QueryTriggerInteraction.Ignore
        );

        float bestAngle = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            if (!TryGetLivingEnemy(_scanResults[i], out Transform enemy, out EnemyRank rank)) continue;
            if (rank == EnemyRank.Normal) continue;

            // 은신 중인 보스는 고정할 수 없다
            if (rank == EnemyRank.Boss && IsStealthed(enemy.GetComponent<BossMove>())) continue;

            Vector3 toEnemy = enemy.position - transform.position;
            toEnemy.y = 0f;

            float angle = Vector3.Angle(viewForward, toEnemy);
            if (angle >= bestAngle) continue;

            bestAngle = angle;
            targetCollider = _scanResults[i];
            target = enemy;
            isBoss = rank == EnemyRank.Boss;
        }

        return target != null;
    }

    private static bool IsStealthed(BossMove bossMove)
    {
        return bossMove != null && bossMove.IsStealthed;
    }

    // 콜라이더가 살아 있는 적의 것인지 확인하고, 적의 기준 Transform과 종류를 돌려준다. 쌍검 스킬의 대상 찾기도 같은 기준을 쓴다
    public static bool TryGetLivingEnemy(Collider enemyCollider, out Transform enemy, out EnemyRank rank)
    {
        EliteDamageable elite = enemyCollider.GetComponentInParent<EliteDamageable>();
        if (elite != null)
        {
            enemy = elite.transform;
            rank = EnemyRank.Elite;
            return !elite.IsDead;
        }

        BossHealth boss = enemyCollider.GetComponentInParent<BossHealth>();
        if (boss != null)
        {
            enemy = boss.transform;
            rank = EnemyRank.Boss;
            return !boss.IsDead;
        }

        NormalMonster normal = enemyCollider.GetComponentInParent<NormalMonster>();
        if (normal != null)
        {
            enemy = normal.transform;
            rank = EnemyRank.Normal;
            return !normal.IsDead;
        }

        enemy = null;
        rank = EnemyRank.Normal;
        return false;
    }
}
