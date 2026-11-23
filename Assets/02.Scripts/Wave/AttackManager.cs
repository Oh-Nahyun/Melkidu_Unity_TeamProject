using System.Collections.Generic;
using UnityEngine;

// 일반 몬스터(잡몹) 무리의 공격 차례와 포위 위치를 나눠 준다. 씬에 하나만 배치한다. 엘리트·보스는 다루지 않는다.
// 1. 공격 토큰: 동시에 공격하는 잡몹 수를 _maxConcurrentAttackers로 제한한다. 못 받은 잡몹은 대기열에 줄을 선다.
// 2. 포위 슬롯: 토큰이 없는 잡몹에게 타깃 둘레의 각도 슬롯을 하나씩 준다. 슬롯은 천천히 돌아서 잡몹이 맴도는 것처럼 보인다.
// 3. 밀쳐내기: 패링당한 잡몹 주변의 다른 잡몹을 넉백시킨다.
// 잡몹은 NormalMonsterAI가 켜질 때 등록하고 꺼질 때(풀 반납) 해제한다. 해제할 때 토큰·대기열·슬롯도 함께 정리한다.
// 이 클래스가 없는 씬에서는 잡몹이 토큰 없이 예전처럼 바로 공격한다(NormalMonsterAI 참고).
public class AttackManager : MonoBehaviour
{
    // 처음 잡아 둘 목록 크기. 풀 크기(20)보다 넉넉히 잡아 재생 중 목록이 늘어나지 않게 한다.
    private const int InitialCapacity = 32;

    // 밀쳐내기 반경 Gizmo를 보여 주는 시간(초).
    private const float PushGizmoDuration = 1f;

    // 슬롯·토큰 Gizmo 크기(m)와 머리 위 표시 높이(m).
    private const float SlotGizmoRadius = 0.25f;
    private const float TokenGizmoRadius = 0.35f;
    private const float TokenGizmoHeight = 2.2f;

    // 방향 벡터가 이보다 짧으면 방향을 알 수 없는 것으로 본다.
    private const float MinDirectionSqrMagnitude = 0.0001f;

    // 한 바퀴 각도(도).
    private const float FullCircleDegrees = 360f;

    // 밀쳐내기 반경 Gizmo 색(주황).
    private static readonly Color PushGizmoColor = new Color(1f, 0.5f, 0f);

    // 디버그 OnGUI 위치. BattleZone 표시(오른쪽 위 5줄) 아래에 그린다.
    private const float GuiMargin = 10f;
    private const float GuiWidth = 300f;
    private const float GuiLineHeight = 20f;
    private const int GuiFirstLine = 6;

    [Header("공격 토큰")]

    [Tooltip("동시에 공격할 수 있는 잡몹 수")]
    [SerializeField, Min(1)]
    private int _maxConcurrentAttackers = 2;

    [Tooltip("토큰을 가진 잡몹의 NavMeshAgent 회피 우선순위. 작을수록 다른 잡몹이 비켜 준다. 반납하면 프리팹 값으로 돌아간다")]
    [SerializeField, Range(0, 99)]
    private int _tokenAvoidancePriority = 10;

    [Header("포위 슬롯")]

    [Tooltip("슬롯을 잡몹에게 다시 나눠 주는 간격(초). 매 프레임 계산하지 않는다")]
    [SerializeField, Min(0.05f)]
    private float _slotReassignInterval = 0.5f;

    [Tooltip("슬롯이 타깃 둘레를 도는 속도(도/초). 잡몹은 이 슬롯을 따라가며 맴돈다. 맴돌기 속도(NormalMonsterStat)보다 느려야 따라간다")]
    [SerializeField, Min(0f)]
    private float _slotOrbitSpeed = 12f;

    [Tooltip("슬롯이 도는 방향을 바꾸는 간격의 최소·최대(초)")]
    [SerializeField, Min(0f)]
    private float _orbitReverseIntervalMin = 4f;

    [SerializeField, Min(0f)]
    private float _orbitReverseIntervalMax = 7f;

    [Tooltip("짝수 번 슬롯의 반경 위치. 0이면 최소 맴돌기 거리, 1이면 최대 맴돌기 거리 (NormalMonsterStat)")]
    [SerializeField, Range(0f, 1f)]
    private float _innerRingRatio = 0.25f;

    [Tooltip("홀수 번 슬롯의 반경 위치. 안쪽·바깥쪽을 번갈아 써서 잡몹끼리 덜 붙게 한다")]
    [SerializeField, Range(0f, 1f)]
    private float _outerRingRatio = 0.75f;

    [Header("디버그")]

    [Tooltip("켜면 화면 오른쪽 위에 공격 중인 수와 대기열 수를 보여 준다. 에디터에서만 그린다")]
    [SerializeField]
    private bool _showDebugGui = true;

    // 켜져 있는 잡몹 전체. 밀쳐내기 대상을 찾는 데 쓴다(OverlapSphere를 쓰지 않는다).
    private readonly List<NormalMonsterAI> _activeMobs = new List<NormalMonsterAI>(InitialCapacity);

    // 지금 토큰을 가진 잡몹.
    private readonly List<NormalMonsterAI> _attackers = new List<NormalMonsterAI>(InitialCapacity);

    // 토큰을 기다리는 잡몹. 앞에 선 잡몹부터 토큰을 받는다.
    private readonly List<NormalMonsterAI> _waitQueue = new List<NormalMonsterAI>(InitialCapacity);

    // 포위 중인 잡몹. 목록 순서가 곧 슬롯 번호다. 재배정할 때 순서를 바꾼다.
    private readonly List<NormalMonsterAI> _surrounders = new List<NormalMonsterAI>(InitialCapacity);

    // 재배정할 때 쓰는 임시 버퍼. 재생 중 할당하지 않도록 미리 만든다.
    private readonly List<NormalMonsterAI> _reorderBuffer = new List<NormalMonsterAI>(InitialCapacity);
    private float[] _angleBuffer = new float[InitialCapacity];

    // 0번 슬롯의 각도(도). 매 프레임 _slotOrbitSpeed만큼 돈다.
    private float _orbitAngle;

    // 슬롯이 도는 방향(+1 반시계, -1 시계)과 다음에 방향을 바꿀 시각.
    private float _orbitDirection = 1f;
    private float _nextOrbitReverseTime;

    private float _nextReassignTime;

    // 마지막 밀쳐내기의 위치·반경·시각. Gizmo 표시용이다.
    private Vector3 _lastPushPosition;
    private float _lastPushRadius;
    private float _lastPushTime = float.NegativeInfinity;

    public static AttackManager Instance { get; private set; }

    public int AttackerCount => _attackers.Count;
    public int WaitingCount => _waitQueue.Count;
    public int SurrounderCount => _surrounders.Count;

    // Domain Reload를 꺼도 이전 플레이의 인스턴스 참조가 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"{nameof(AttackManager)}: 씬에 둘 이상 있어 {name}을(를) 끕니다.", this);
            enabled = false;
            return;
        }

        Instance = this;
        ScheduleOrbitReverse();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        // 남은 토큰의 회피 우선순위를 되돌린다. 씬을 내릴 때 잡몹이 먼저 파괴됐을 수 있어 null을 확인한다.
        for (int i = 0; i < _attackers.Count; i++)
        {
            if (_attackers[i] != null)
            {
                _attackers[i].Move.RestoreAvoidancePriority();
            }
        }

        Instance = null;
    }

    private void Update()
    {
        if (Time.time >= _nextOrbitReverseTime)
        {
            _orbitDirection = -_orbitDirection;
            ScheduleOrbitReverse();
        }

        _orbitAngle = Mathf.Repeat(_orbitAngle + _orbitDirection * _slotOrbitSpeed * Time.deltaTime, FullCircleDegrees);

        if (Time.time >= _nextReassignTime)
        {
            _nextReassignTime = Time.time + _slotReassignInterval;
            ReassignSlots();
        }
    }

    // 잡몹을 등록한다. NormalMonsterAI가 켜질 때 호출한다. 이미 있으면 무시한다.
    public void Register(NormalMonsterAI mob)
    {
        if (mob == null || _activeMobs.Contains(mob))
            return;

        _activeMobs.Add(mob);
    }

    // 잡몹을 해제한다. NormalMonsterAI가 꺼질 때(풀 반납) 호출한다. 토큰·대기열·슬롯도 함께 정리한다.
    public void Unregister(NormalMonsterAI mob)
    {
        ReleaseAttack(mob);
        LeaveSurround(mob);
        _activeMobs.Remove(mob);
    }

    // 공격 토큰을 요청한다. 받으면 true. 이미 가지고 있어도 true다.
    // 빈자리가 있어도 먼저 줄 선 잡몹이 있으면 그 잡몹들이 먼저 받는다. 못 받으면 대기열 끝에 서고 false다.
    public bool RequestAttack(NormalMonsterAI mob)
    {
        if (mob == null)
            return false;

        if (_attackers.Contains(mob))
            return true;

        int freeSlots = _maxConcurrentAttackers - _attackers.Count;
        int queueIndex = _waitQueue.IndexOf(mob);
        int position = queueIndex >= 0 ? queueIndex : _waitQueue.Count;

        if (position < freeSlots)
        {
            if (queueIndex >= 0)
            {
                _waitQueue.RemoveAt(queueIndex);
            }

            _attackers.Add(mob);
            mob.Move.SetAvoidancePriority(_tokenAvoidancePriority);
            return true;
        }

        if (queueIndex < 0)
        {
            _waitQueue.Add(mob);
        }

        return false;
    }

    // 공격 토큰을 반납하고 대기열에서도 뺀다. 공격 끝·사망·그로기·넉백·풀 반납 때 호출된다. 이미 반납했으면 무시한다.
    public void ReleaseAttack(NormalMonsterAI mob)
    {
        if (mob == null)
            return;

        if (_attackers.Remove(mob))
        {
            mob.Move.RestoreAvoidancePriority();
        }

        _waitQueue.Remove(mob);
    }

    // 대기열에서만 뺀다. 토큰은 그대로 둔다. 포위를 그만둘 때 Surround 상태가 호출한다.
    // 줄만 서 놓고 다른 일을 하는 잡몹이 뒤의 잡몹을 막지 않게 하기 위해서다.
    public void WithdrawRequest(NormalMonsterAI mob)
    {
        _waitQueue.Remove(mob);
    }

    // 잡몹이 지금 토큰을 가지고 있으면 true.
    public bool HasToken(NormalMonsterAI mob)
    {
        return _attackers.Contains(mob);
    }

    // 잡몹이 맴돌 슬롯 위치를 돌려준다. 처음 부르면 포위 목록에 넣고 끝 번호 슬롯을 준다.
    // 다음 재배정 때 지금 위치에서 가까운 슬롯으로 다시 나눈다. 타깃이 없으면 잡몹의 현재 위치다.
    public Vector3 GetSurroundPosition(NormalMonsterAI mob)
    {
        int index = _surrounders.IndexOf(mob);
        if (index < 0)
        {
            _surrounders.Add(mob);
            index = _surrounders.Count - 1;
        }

        if (!mob.HasTarget)
            return mob.transform.position;

        return GetSlotPosition(mob.Target.position, mob.Stat, index, _surrounders.Count);
    }

    // 포위 목록에서 뺀다. 토큰 없이 Surround 상태를 나가거나, 공격하러 나간 잡몹이 피격·그로기·넉백·사망하면 호출된다.
    // 공격하러 나간 잡몹의 슬롯은 돌아올 자리로 비워 둔다. 남은 잡몹은 다음 재배정 때 슬롯을 다시 나눈다.
    public void LeaveSurround(NormalMonsterAI mob)
    {
        _surrounders.Remove(mob);
    }

    // 패링당한 잡몹 주변의 다른 잡몹을 넉백시킨다. 패링당한 잡몹의 NormalMonsterParry가 호출한다.
    // 반경·거리는 패링당한 잡몹의 NormalMonsterStat(밀쳐내기 반경·거리)을 쓴다. 방향은 패링당한 잡몹에서 대상 쪽(수평)이다.
    public void PushAround(NormalMonster source)
    {
        if (source == null)
            return;

        NormalMonsterStat stat = source.Stat;
        float radius = stat.ParryPushRadius;
        float distance = stat.ParryPushDistance;
        if (!stat.ParryAffectsNearbyEnemies || radius <= 0f || distance <= 0f)
            return;

        Vector3 center = source.transform.position;
        _lastPushPosition = center;
        _lastPushRadius = radius;
        _lastPushTime = Time.time;

        float sqrRadius = radius * radius;
        for (int i = 0; i < _activeMobs.Count; i++)
        {
            NormalMonsterAI mob = _activeMobs[i];
            if (mob.gameObject == source.gameObject)
                continue;

            Vector3 offset = mob.transform.position - center;
            offset.y = 0f;
            if (offset.sqrMagnitude > sqrRadius)
                continue;

            // 같은 자리에 겹쳐 있으면 방향을 알 수 없으므로 NotifyPushed가 대상의 뒤쪽으로 민다.
            Vector3 direction = offset.sqrMagnitude < MinDirectionSqrMagnitude ? Vector3.zero : offset;

            // 파형이 퍼지는 속도에 맞춰, 멀리 있는 잡몹일수록 늦게 밀린다.
            float delay = Mathf.Sqrt(offset.sqrMagnitude) / radius * stat.ParryPushWaveArrivalTime;
            mob.NotifyPushed(direction, distance, delay);
        }
    }

    // 포위 중인 잡몹을 지금 위치의 각도 순서대로 슬롯에 다시 나눈다.
    // 각도 순서를 유지한 채 전체를 돌려 맞추므로, 잡몹끼리 길이 엇갈리지 않고 각자 가까운 슬롯으로 간다.
    private void ReassignSlots()
    {
        int count = _surrounders.Count;
        if (count < 2)
            return;

        NormalMonsterAI first = _surrounders[0];
        if (!first.HasTarget)
            return;

        Vector3 center = first.Target.position;
        if (_angleBuffer.Length < count)
        {
            // 풀 크기보다 많은 잡몹이 포위할 때만 늘어난다.
            _angleBuffer = new float[count * 2];
        }

        // 1. 잡몹마다 타깃 기준 현재 각도를 구한다.
        for (int i = 0; i < count; i++)
        {
            Vector3 offset = _surrounders[i].transform.position - center;
            _angleBuffer[i] = Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg;
        }

        // 2. 각도 순으로 정렬한다. 수가 적어 삽입 정렬로 충분하고 할당이 없다.
        for (int i = 1; i < count; i++)
        {
            float angle = _angleBuffer[i];
            NormalMonsterAI mob = _surrounders[i];
            int j = i - 1;
            while (j >= 0 && _angleBuffer[j] > angle)
            {
                _angleBuffer[j + 1] = _angleBuffer[j];
                _surrounders[j + 1] = _surrounders[j];
                j--;
            }

            _angleBuffer[j + 1] = angle;
            _surrounders[j + 1] = mob;
        }

        // 3. i번째 잡몹에게 (i + offset)번 슬롯을 줄 때 움직일 각도의 합이 가장 작은 offset을 찾는다.
        float step = FullCircleDegrees / count;
        int bestOffset = 0;
        float bestCost = float.MaxValue;
        for (int offset = 0; offset < count; offset++)
        {
            float cost = 0f;
            for (int i = 0; i < count; i++)
            {
                float slotAngle = _orbitAngle + ((i + offset) % count) * step;
                cost += Mathf.Abs(Mathf.DeltaAngle(_angleBuffer[i], slotAngle));
            }

            if (cost < bestCost)
            {
                bestCost = cost;
                bestOffset = offset;
            }
        }

        // 4. 목록 순서 = 슬롯 번호가 되도록 다시 늘어놓는다.
        _reorderBuffer.Clear();
        for (int slot = 0; slot < count; slot++)
        {
            _reorderBuffer.Add(null);
        }

        for (int i = 0; i < count; i++)
        {
            _reorderBuffer[(i + bestOffset) % count] = _surrounders[i];
        }

        for (int slot = 0; slot < count; slot++)
        {
            _surrounders[slot] = _reorderBuffer[slot];
        }
    }

    // slot번 슬롯의 위치. 슬롯은 타깃 둘레에 같은 간격으로 놓이고, 짝수·홀수 번이 안쪽·바깥쪽 반경을 번갈아 쓴다.
    // NavMesh 밖에 놓인 슬롯은 따로 거르지 않는다. SetDestination이 가장 가까운 NavMesh 위 점(보통 벽 앞)으로 보낸다.
    private Vector3 GetSlotPosition(Vector3 center, NormalMonsterStat stat, int slot, int slotCount)
    {
        float angle = (_orbitAngle + slot * (FullCircleDegrees / slotCount)) * Mathf.Deg2Rad;
        float ringRatio = slot % 2 == 0 ? _innerRingRatio : _outerRingRatio;
        float radius = Mathf.Lerp(stat.SurroundMinDistance, stat.SurroundMaxDistance, ringRatio);
        return center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
    }

    private void ScheduleOrbitReverse()
    {
        _nextOrbitReverseTime = Time.time + Random.Range(_orbitReverseIntervalMin, _orbitReverseIntervalMax);
    }

    private void OnValidate()
    {
        if (_orbitReverseIntervalMax < _orbitReverseIntervalMin)
        {
            _orbitReverseIntervalMax = _orbitReverseIntervalMin;
        }
    }

    // 포위 슬롯(노랑), 토큰을 가진 잡몹(빨강), 최근 밀쳐내기 반경(주황)을 그린다.
    private void OnDrawGizmos()
    {
        if (!Application.isPlaying)
            return;

        Gizmos.color = Color.yellow;
        for (int i = 0; i < _surrounders.Count; i++)
        {
            NormalMonsterAI mob = _surrounders[i];
            if (mob == null || !mob.HasTarget)
                continue;

            Vector3 slot = GetSlotPosition(mob.Target.position, mob.Stat, i, _surrounders.Count);
            Gizmos.DrawSphere(slot, SlotGizmoRadius);
            Gizmos.DrawLine(mob.transform.position, slot);
        }

        Gizmos.color = Color.red;
        for (int i = 0; i < _attackers.Count; i++)
        {
            NormalMonsterAI mob = _attackers[i];
            if (mob == null)
                continue;

            Gizmos.DrawSphere(mob.transform.position + Vector3.up * TokenGizmoHeight, TokenGizmoRadius);
        }

        if (Time.time - _lastPushTime <= PushGizmoDuration)
        {
            Gizmos.color = PushGizmoColor;
            Gizmos.DrawWireSphere(_lastPushPosition, _lastPushRadius);
        }
    }

#if UNITY_EDITOR
    private void OnGUI()
    {
        if (!_showDebugGui)
            return;

        float x = Screen.width - GuiWidth - GuiMargin;
        int line = GuiFirstLine;
        DrawLine(x, line++, $"[{nameof(AttackManager)}] 공격 중: {_attackers.Count}/{_maxConcurrentAttackers}");
        DrawLine(x, line++, $"대기열: {_waitQueue.Count}   포위 중: {_surrounders.Count}   등록: {_activeMobs.Count}");
    }

    private static void DrawLine(float x, int line, string text)
    {
        GUI.Label(new Rect(x, GuiMargin + line * GuiLineHeight, GuiWidth, GuiLineHeight), text);
    }
#endif
}
