using System;
using System.Collections.Generic;
using UnityEngine;

// 일반 몬스터 오브젝트 풀. 씬에 하나만 배치한다. 씬과 함께 사라지므로 DontDestroyOnLoad는 쓰지 않는다.
// 시작할 때 _maxCount개를 미리 만들어 두고, 스포너는 GetNormalMonster로 꺼내 쓴다.
// 몬스터는 디졸브가 끝나면(EnemyDissolve.Dissolved) 자동으로 풀에 돌아온다. 몬스터 쪽은 풀을 모른다.
// 몬스터 상태 초기화는 각 컴포넌트가 OnEnable에서 스스로 한다. 풀은 위치·회전과 활성화만 다루고,
// 꺼낸 직후 소환 연출을 시작하라고 알리기만 한다(NormalMonsterAI.BeginSpawn).
public class MonsterPool : MonoBehaviour
{
    [SerializeField] private NormalMonster _prefab;

    [SerializeField, Min(1)] private int _maxCount = 20;

    private readonly List<PoolEntry> _entries = new List<PoolEntry>();
    private readonly Stack<PoolEntry> _available = new Stack<PoolEntry>();

    // 풀이 비었다는 경고가 매 호출마다 쌓이지 않게 한다. 몬스터가 하나라도 돌아오면 다시 경고할 수 있다.
    private bool _hasWarnedEmpty;

    public static MonsterPool Instance { get; private set; }

    public int MaxCount => _maxCount;

    // 지금 꺼낼 수 있는 몬스터 수.
    public int AvailableCount => _available.Count;

    // 풀에서 나가 씬에서 활동 중인 몬스터 수.
    public int ActiveCount => _entries.Count - _available.Count;

    // 몬스터가 풀로 돌아온 직후에 호출된다. 이때 몬스터는 이미 비활성 상태다.
    // TODO: NormalMonsterWaveSpawner에서 OnEnable/OnDisable로 구독·해제한다.
    //       웨이브에 남은 몬스터 수를 줄이고, 0이 되면 다음 웨이브를 시작하는 데 쓴다.
    //       이 풀은 웨이브 구분을 모르므로, 스포너가 자기가 꺼낸 몬스터인지 확인해서 센다.
    public event Action<NormalMonster> MonsterReturned;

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
            Destroy(gameObject);
            return;
        }

        Instance = this;
        CreateMonsters();
    }

    private void OnEnable()
    {
        foreach (PoolEntry entry in _entries)
        {
            if (entry.Dissolve != null)
            {
                entry.Dissolve.Dissolved += entry.OnDissolved;
            }
        }
    }

    private void OnDisable()
    {
        foreach (PoolEntry entry in _entries)
        {
            if (entry.Dissolve != null)
            {
                entry.Dissolve.Dissolved -= entry.OnDissolved;
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // 풀에서 몬스터를 꺼내 지정한 위치·회전에서 활성화한다. 남은 몬스터가 없으면 null을 돌려준다.
    // 위치는 NavMesh 위여야 한다. 위치를 먼저 정한 뒤 켜므로 NavMeshAgent가 그 자리에서 시작한다.
    // 꺼낸 몬스터는 땅에서 올라오는 소환 모션을 먼저 재생하고, 그동안에는 움직이지 않는다.
    // TODO: NormalMonsterWaveSpawner의 Start 이후에 호출한다. 풀의 Awake에서 몬스터를 만들기 때문이다.
    public NormalMonster GetNormalMonster(Vector3 position, Quaternion rotation)
    {
        if (_available.Count == 0)
        {
            if (!_hasWarnedEmpty)
            {
                _hasWarnedEmpty = true;
                Debug.LogWarning($"{nameof(MonsterPool)}: 꺼낼 몬스터가 없습니다. 최대 수({_maxCount})를 늘리거나 스폰 수를 줄이세요.", this);
            }

            return null;
        }

        PoolEntry entry = _available.Pop();
        entry.IsInPool = false;

        entry.Monster.transform.SetPositionAndRotation(position, rotation);
        entry.Monster.gameObject.SetActive(true);

        // 켜진 뒤에 알린다. 켜는 동안 몬스터의 Awake·OnEnable이 끝나 있어야 소환 상태로 들어갈 수 있다.
        if (entry.Ai != null)
        {
            entry.Ai.BeginSpawn();
        }

        return entry.Monster;
    }

    // 몬스터를 디졸브를 기다리지 않고 바로 풀로 돌려보낸다. 구역 재시작(BattleZone.ResetZone)처럼 살아 있는 몬스터를 회수할 때 쓴다.
    // 평소 사망한 몬스터는 지금처럼 디졸브가 끝나면 스스로 돌아온다. 이 풀의 몬스터가 아니거나 이미 풀에 있으면 false다.
    // 몬스터 수만큼 훑지만 재시작 때만 부르므로 문제없다.
    public bool Release(NormalMonster monster)
    {
        if (monster == null)
            return false;

        for (int i = 0; i < _entries.Count; i++)
        {
            PoolEntry entry = _entries[i];
            if (entry.Monster != monster)
                continue;

            if (entry.IsInPool)
                return false;

            Return(entry);
            return true;
        }

        return false;
    }

    private void CreateMonsters()
    {
        if (_prefab == null)
        {
            Debug.LogError($"{nameof(MonsterPool)}: {nameof(_prefab)}가 비어 있어 몬스터를 만들지 않습니다.", this);
            return;
        }

        // 원점에 NavMesh가 없으면 NavMeshAgent가 켜지는 순간 경고를 낸다.
        // 그래서 비활성 임시 부모 아래에서 만들고 비활성 상태로 옮겨, 한 번도 켜지지 않게 한다.
        // 각 몬스터의 Awake는 처음 꺼낼 때 스폰 위치에서 실행된다.
        var staging = new GameObject("MonsterPoolStaging");
        staging.SetActive(false);
        staging.transform.SetParent(transform, false);

        for (int i = 0; i < _maxCount; i++)
        {
            NormalMonster monster = Instantiate(_prefab, staging.transform);
            monster.name = $"{_prefab.name}_{i:00}";
            monster.gameObject.SetActive(false);
            monster.transform.SetParent(transform, false);

            var entry = new PoolEntry(
                monster,
                monster.GetComponent<NormalMonsterAI>(),
                monster.GetComponentInChildren<EnemyDissolve>(true)
            );
            entry.OnDissolved = () => Return(entry);
            if (entry.Dissolve == null)
            {
                Debug.LogError($"{nameof(MonsterPool)}: {monster.name}에 {nameof(EnemyDissolve)}가 없어 풀로 돌아오지 않습니다.",
                    monster);
            }

            _entries.Add(entry);
            _available.Push(entry);
        }

        Destroy(staging);
    }

    // 디졸브가 끝난 몬스터를 풀에 넣는다. 같은 몬스터가 두 번 들어오지 않게 막는다.
    private void Return(PoolEntry entry)
    {
        if (entry.IsInPool)
            return;

        // EnemyDissolve가 이미 비활성화하지만, 대상이 루트가 아니게 설정되어 있어도 풀 안의 몬스터는 항상 꺼져 있게 한다.
        entry.Monster.gameObject.SetActive(false);
        entry.IsInPool = true;
        _available.Push(entry);
        _hasWarnedEmpty = false;

        MonsterReturned?.Invoke(entry.Monster);
    }

    // 풀이 관리하는 몬스터 하나와 반환 연결 정보.
    private sealed class PoolEntry
    {
        public readonly NormalMonster Monster;

        // 꺼낼 때 소환 연출을 시작시키는 데 쓴다. 프리팹에 AI가 없으면 null이다.
        public readonly NormalMonsterAI Ai;
        public readonly EnemyDissolve Dissolve;
        public Action OnDissolved;
        public bool IsInPool = true;

        public PoolEntry(NormalMonster monster, NormalMonsterAI ai, EnemyDissolve dissolve)
        {
            Monster = monster;
            Ai = ai;
            Dissolve = dissolve;
        }
    }
}
