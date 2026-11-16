using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 결계 구역 하나의 웨이브 전투를 진행한다. 구역마다 하나씩 둔다.
// 진행: 플레이어 진입 → 입구 잠금 → 웨이브마다 첫 무리 → 보충 → (마무리 엘리트) → 전멸 → 휴식 → 다음 웨이브 → 입구 해제.
// 진입 감지와 결계 벽은 StageZone(성주열 담당)을 쓴다. StageZone 코드는 수정하지 않고 PlayerEntered 구독과 Close/OpenGates 호출만 한다.
// StageZone을 넣지 않으면 이 오브젝트의 Trigger 콜라이더(Layers.Trigger)로 진입을 감지한다.
// 결계 연출·HUD는 이 클래스를 모른다. 아래 이벤트를 구독해 처리한다.
// 웨이브 번호는 모두 1부터 센다("웨이브 1/2", "웨이브 1 정화"). UI_WaveIndicator.SetWave처럼 0부터 받는 쪽은 1을 빼서 넘긴다.
// 보스 구역: 보스 프리팹을 넣으면 웨이브 대신 보스전을 한다. 진입하자마자 보스를 만들고, 보스를 처치하면 구역이 클리어된다.
// 엘리트·보스 바(HUD)는 OnEliteAppeared·OnBossAppeared에 띄우고, OnEliteDefeated·OnBossDefeated·OnZoneReset에 내린다.
public class BattleZone : MonoBehaviour
{
    // 진행 단계.
    private enum Phase
    {
        // 플레이어를 기다린다.
        Idle,

        // 웨이브 진행 중.
        Wave,

        // 웨이브 사이 휴식.
        Rest,

        // 보스전 진행 중.
        Boss,

        // 모든 웨이브를 끝냈다.
        Cleared,
    }

    // 흩뿌린 위치에서 이 거리(m) 안의 NavMesh 위 지점을 찾는다.
    private const float NavMeshSampleDistance = 2f;

    // 풀이 비어 보충을 다 못 했을 때 다시 시도하는 간격(초).
    private const float ProgressRetryInterval = 0.5f;

    // 디버그 킬에 쓰는 피해량. 어떤 체력이든 한 번에 죽인다.
    private const float DebugKillDamage = 1000000f;

    // Gizmo 크기(m).
    private const float SpawnPointGizmoRadius = 0.3f;

    private const float GuiMargin = 10f;
    private const float GuiWidth = 300f;
    private const float GuiLineHeight = 20f;

    [Header("웨이브")]

    [Tooltip("이 구역의 웨이브 구성. 보스 구역이면 비워도 된다")]
    [SerializeField]
    private StageWaveData _waveData;

    [Header("보스")]

    [Tooltip("보스 구역이면 보스 프리팹을 넣는다. 넣으면 웨이브 대신 보스전을 한다. 진입할 때마다 새로 만들어 체력이 처음부터 시작한다")]
    [SerializeField]
    private BossHealth _bossPrefab;

    [Tooltip("보스가 나타날 위치. 비우면 이 오브젝트 위치에 만든다")]
    [SerializeField]
    private Transform _bossSpawnPoint;

    [Header("구역")]

    [Tooltip("진입 감지와 결계 벽을 맡는 구역. 넣으면 PlayerEntered로 시작하고 클리어 때 OpenGates를 부른다. 비우면 이 오브젝트의 Trigger 콜라이더를 쓴다")]
    [SerializeField]
    private StageZone _stageZone;

    [Tooltip("웨이브 동안 켜 두는 입구 차단 오브젝트. 켜고 끄기만 한다")]
    [SerializeField]
    private GameObject[] _entranceBlockers;

    [Header("스폰")]

    [Tooltip("스폰 지점. 플레이어에게서 먼 지점부터 고른다. 씬 뷰에서 핸들로 옮길 수 있다")]
    [SerializeField]
    private Transform[] _spawnPoints;

    [Tooltip("잡몹을 꺼낼 풀. 비우면 MonsterPool.Instance를 쓴다")]
    [SerializeField]
    private MonsterPool _pool;

    [Tooltip("한 지점에 여러 마리를 낼 때 흩뿌리는 반경(m)")]
    [SerializeField, Min(0f)]
    private float _spawnScatterRadius = 1.5f;

    [Tooltip("스폰 지점 거리를 잴 플레이어. 비우면 구역이 시작될 때 Player 레이어의 CharacterController를 한 번 찾는다")]
    [SerializeField]
    private Transform _player;

    [Header("디버그")]

    [Tooltip("에디터에서 진행 상황을 화면에 표시한다")]
    [SerializeField]
    private bool _showDebugGui = true;

    // 이 구역이 내보낸 살아 있는 잡몹. 사망하면 바로 뺀다(디졸브·풀 반납을 기다리지 않는다).
    private readonly List<NormalMonster> _fieldMobs = new List<NormalMonster>();

    // 이 구역이 만든 엘리트(살아 있든 죽었든). ResetZone에서 정리한다.
    private readonly List<EliteEntry> _elites = new List<EliteEntry>();

    // 스폰 지점 인덱스를 플레이어와 먼 순서로 정렬해 담는 버퍼. 스폰할 때마다 새로 만들지 않는다.
    private readonly List<int> _sortedPointIndices = new List<int>();

    // 디버그 킬 때 목록을 복사해 두는 버퍼. 죽이는 동안 _fieldMobs가 바뀌기 때문이다.
    private readonly List<NormalMonster> _killBuffer = new List<NormalMonster>();

    private Phase _phase;
    private int _waveIndex;
    private int _spawnedThisWave;
    private bool _eliteSpawnedThisWave;
    private int _aliveEliteCount;
    private float _restEndTime;
    private float _nextProgressTime;
    private Coroutine _restRoutine;

    // 이 구역이 만든 보스. 처치해도 시체 연출을 위해 남겨 두고, ResetZone에서 파괴한다.
    private BossHealth _bossInstance;

    // 구역 진행이 시작될 때(입구가 잠긴 직후).
    public event Action OnZoneStarted;

    // 웨이브가 시작될 때. (지금 웨이브 번호(1부터), 전체 웨이브 수)
    public event Action<int, int> OnWaveStarted;

    // 웨이브의 적을 모두 처치했을 때. 인자는 끝난 웨이브 번호(1부터)다. "웨이브 1 정화" 문구용.
    public event Action<int> OnWaveCleared;

    // 마지막 웨이브까지 끝나 입구가 열린 뒤. 결계 해제·정화 연출용. 보스 구역은 보스를 처치한 뒤.
    public event Action OnZoneCleared;

    // 엘리트가 나타났을 때(만든 직후). 인자는 엘리트 오브젝트다. 엘리트 바를 띄우는 기준.
    public event Action<GameObject> OnEliteAppeared;

    // 엘리트를 처치했을 때. 인자는 엘리트 오브젝트다. 엘리트 바를 내리는 기준.
    public event Action<GameObject> OnEliteDefeated;

    // 보스가 나타났을 때(만든 직후). 인자는 보스 오브젝트다. 보스 바를 띄우는 기준.
    // 보스는 나타난 뒤 BossController의 스폰 대기 시간이 지나야 움직인다.
    public event Action<GameObject> OnBossAppeared;

    // 보스를 처치했을 때. 인자는 보스 오브젝트다. 보스 바를 내리는 기준. 바로 뒤에 OnZoneCleared가 온다.
    public event Action<GameObject> OnBossDefeated;

    // ResetZone으로 구역을 처음 상태로 되돌린 뒤. 살아 있던 엘리트·보스는 처치 이벤트 없이 사라지므로, 떠 있는 바를 여기서 내린다.
    public event Action OnZoneReset;

    public bool IsInProgress => _phase == Phase.Wave || _phase == Phase.Rest || _phase == Phase.Boss;
    public bool IsCleared => _phase == Phase.Cleared;

    private MonsterPool Pool => _pool != null ? _pool : MonsterPool.Instance;
    private WaveSettings CurrentWave => _waveData.Waves[_waveIndex];
    private int RemainingToSpawn => _phase == Phase.Wave ? Mathf.Max(0, CurrentWave.TotalMobs - _spawnedThisWave) : 0;

    // 컴포넌트를 처음 붙이면 자체 진입 감지용 Trigger를 준비한다. StageZone을 쓰면 지워도 된다.
    private void Reset()
    {
        gameObject.layer = Layers.Trigger;
        if (GetComponent<Collider>() == null)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
        }

        EnsureKinematicBody();
    }

    private void Awake()
    {
        if (_waveData == null && _bossPrefab == null)
        {
            Debug.LogError($"[{nameof(BattleZone)}] {name}: {nameof(_waveData)}와 {nameof(_bossPrefab)}가 모두 비어 있어 시작할 수 없습니다.", this);
        }
        else if (_waveData != null && _bossPrefab != null)
        {
            Debug.LogWarning($"[{nameof(BattleZone)}] {name}: 보스 프리팹이 있어 웨이브 데이터는 쓰지 않고 보스전만 합니다.", this);
        }

        if (_stageZone == null)
        {
            // 트리거 이벤트를 받으려면 한쪽에 리지드바디가 있어야 한다.
            EnsureKinematicBody();
            if (GetComponent<Collider>() == null)
            {
                Debug.LogWarning($"[{nameof(BattleZone)}] {name}: StageZone도 Trigger 콜라이더도 없어 플레이어 진입을 감지하지 못합니다.", this);
            }
        }
    }

    private void OnEnable()
    {
        if (_stageZone != null)
        {
            _stageZone.PlayerEntered += OnStageZoneEntered;
        }
    }

    private void OnDisable()
    {
        if (_stageZone != null)
        {
            _stageZone.PlayerEntered -= OnStageZoneEntered;
        }
    }

    private void OnDestroy()
    {
        UnsubscribeAll();
    }

    private void Update()
    {
        // 사망 이벤트로 진행하지만, 풀이 비어 보충을 다 못 한 경우를 위해 일정 간격으로 다시 확인한다.
        if (_phase != Phase.Wave || Time.time < _nextProgressTime)
            return;

        _nextProgressTime = Time.time + ProgressRetryInterval;
        Progress();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_stageZone != null || other.gameObject.layer != Layers.Player)
            return;

        if (_player == null)
        {
            _player = other.transform;
        }

        StartZone();
    }

    // 구역을 처음 상태로 되돌린다. 필드의 잡몹은 풀로 바로 돌려보내고, 엘리트는 파괴한다.
    // 진행 중인 휴식을 멈추고 입구를 연다. 플레이어가 다시 들어오면 웨이브 1부터 시작한다.
    // 플레이어 사망 후 재시작에서 호출한다. StageZone을 쓰면 플레이어가 구역을 나갔다 다시 들어와야 시작된다.
    public void ResetZone()
    {
        StopRest();
        UnsubscribeAll();

        MonsterPool pool = Pool;
        for (int i = 0; i < _fieldMobs.Count; i++)
        {
            NormalMonster mob = _fieldMobs[i];
            if (mob != null && pool != null)
            {
                pool.Release(mob);
            }
        }

        _fieldMobs.Clear();

        // 엘리트는 풀이 없어 Instantiate로 만들었으므로 파괴한다.
        for (int i = 0; i < _elites.Count; i++)
        {
            if (_elites[i].Instance != null)
            {
                Destroy(_elites[i].Instance);
            }
        }

        _elites.Clear();
        _aliveEliteCount = 0;

        // 보스는 체력이 Awake에서만 채워지므로, 다시 들어오면 새로 만들도록 파괴한다.
        if (_bossInstance != null)
        {
            Destroy(_bossInstance.gameObject);
        }

        _bossInstance = null;

        _phase = Phase.Idle;
        _waveIndex = 0;
        _spawnedThisWave = 0;
        _eliteSpawnedThisWave = false;

        UnlockEntrance();
        OnZoneReset?.Invoke();
    }

    // 필드의 적을 모두 처치한다. 보충·웨이브 전환을 빨리 확인하기 위한 디버그 기능이다.
    [ContextMenu("Kill All Field Mobs")]
    private void KillAllFieldMobs()
    {
        if (!Application.isPlaying)
            return;

        _killBuffer.Clear();
        _killBuffer.AddRange(_fieldMobs);
        for (int i = 0; i < _killBuffer.Count; i++)
        {
            // 소환 중에는 피해를 받지 않으므로 체력을 직접 0으로 만든다. AI가 다음 Update에서 Dead로 보낸다.
            NormalMonster mob = _killBuffer[i];
            if (mob != null)
            {
                mob.DecreaseHealth(mob.Health);
            }
        }

        _killBuffer.Clear();

        for (int i = 0; i < _elites.Count; i++)
        {
            EliteEntry elite = _elites[i];
            if (!elite.IsAlive || elite.Instance == null)
                continue;

            IDamageable damageable = elite.Instance.GetComponentInChildren<IDamageable>();
            if (damageable != null)
            {
                Vector3 position = elite.Instance.transform.position;
                damageable.TakeDamage(new DamageInfo(DebugKillDamage, position, Vector3.forward, true));
            }
        }

        if (_bossInstance != null && !_bossInstance.IsDead)
        {
            Vector3 position = _bossInstance.transform.position;
            _bossInstance.TakeDamage(new DamageInfo(DebugKillDamage, position, Vector3.forward, true));
        }
    }

    private void OnStageZoneEntered(StageZone zone)
    {
        StartZone();
    }

    // 플레이어가 처음 들어왔을 때 한 번만 진행을 시작한다. 보스 프리팹이 있으면 보스전, 없으면 웨이브를 시작한다.
    private void StartZone()
    {
        if (_phase != Phase.Idle)
            return;

        if (_bossPrefab != null)
        {
            FindPlayerIfMissing();
            LockEntrance();
            OnZoneStarted?.Invoke();
            StartBossFight();
            return;
        }

        if (_waveData == null)
            return;

        if (_waveData.WaveCount == 0)
        {
            Debug.LogWarning($"[{nameof(BattleZone)}] {name}: 웨이브가 없어 시작하지 않습니다.", this);
            return;
        }

        if (Pool == null)
        {
            Debug.LogError($"[{nameof(BattleZone)}] {name}: MonsterPool이 없어 시작할 수 없습니다.", this);
            return;
        }

        FindPlayerIfMissing();
        LockEntrance();
        OnZoneStarted?.Invoke();
        StartWave(0);
    }

    // 보스를 프리팹에서 새로 만든다. 보스 코드는 수정하지 않고 BossHealth.Died로 처치를 감지한다.
    // 만들면 BossController가 켜지면서 스스로 스폰 연출과 대기 시간을 거친 뒤 싸우기 시작한다.
    private void StartBossFight()
    {
        _phase = Phase.Boss;

        Vector3 position = _bossSpawnPoint != null ? _bossSpawnPoint.position : transform.position;
        _bossInstance = Instantiate(_bossPrefab, position, GetRotationTowardPlayer(position));
        _bossInstance.Died += OnBossDied;

        OnBossAppeared?.Invoke(_bossInstance.gameObject);
    }

    private void OnBossDied()
    {
        if (_bossInstance == null)
            return;

        _bossInstance.Died -= OnBossDied;
        OnBossDefeated?.Invoke(_bossInstance.gameObject);
        ClearZone();
    }

    private void StartWave(int index)
    {
        _phase = Phase.Wave;
        _waveIndex = index;
        _spawnedThisWave = 0;
        _eliteSpawnedThisWave = false;
        _nextProgressTime = Time.time + ProgressRetryInterval;

        OnWaveStarted?.Invoke(index + 1, _waveData.WaveCount);

        WaveSettings wave = CurrentWave;
        int count = Mathf.Min(wave.FirstGroupSize, GetFieldRoom(wave), wave.TotalMobs);
        SpawnMobs(count, wave.SpawnPointsPerBatch);
        Progress();
    }

    // 보충·엘리트·웨이브 종료를 확인한다. 적이 죽을 때와 일정 간격으로 호출한다.
    private void Progress()
    {
        if (_phase != Phase.Wave)
            return;

        WaveSettings wave = CurrentWave;

        // 1. 보충: 필드 잡몹이 기준 이하로 줄면 범위 안의 무작위 수만큼 낸다. 필드 상한·절대 상한·남은 보충분을 넘지 않는다.
        int remaining = RemainingToSpawn;
        if (remaining > 0 && _fieldMobs.Count <= wave.RefillThreshold)
        {
            Vector2Int batch = wave.RefillBatch;
            int batchSize = UnityEngine.Random.Range(batch.x, batch.y + 1);
            int count = Mathf.Min(batchSize, GetFieldRoom(wave), remaining);
            SpawnMobs(count, wave.SpawnPointsPerBatch);
            remaining = RemainingToSpawn;
        }

        // 2. 엘리트: 보충분이 바닥나고 필드 잡몹이 기준 이하면 웨이브당 한 번 낸다.
        EliteSpawn elite = wave.Elite;
        if (elite.Enabled && !_eliteSpawnedThisWave && remaining == 0
            && _fieldMobs.Count <= elite.RemainingMobsToTrigger)
        {
            SpawnElite(elite);
        }

        // 3. 다 내보냈고 필드의 적(엘리트 포함)이 없으면 웨이브 종료.
        bool isEliteDone = !elite.Enabled || _eliteSpawnedThisWave;
        if (remaining == 0 && isEliteDone && _fieldMobs.Count == 0 && _aliveEliteCount == 0)
        {
            ClearWave();
        }
    }

    private void ClearWave()
    {
        int clearedNumber = _waveIndex + 1;
        OnWaveCleared?.Invoke(clearedNumber);

        if (clearedNumber >= _waveData.WaveCount)
        {
            ClearZone();
            return;
        }

        _phase = Phase.Rest;
        _restEndTime = Time.time + _waveData.RestBetweenWaves;
        _restRoutine = StartCoroutine(RestThenStartWave(_waveIndex + 1));
    }

    private IEnumerator RestThenStartWave(int nextIndex)
    {
        yield return new WaitForSeconds(_waveData.RestBetweenWaves);
        _restRoutine = null;
        StartWave(nextIndex);
    }

    private void ClearZone()
    {
        _phase = Phase.Cleared;
        UnlockEntrance();
        OnZoneCleared?.Invoke();
    }

    // 지금 더 낼 수 있는 잡몹 수. 웨이브 필드 상한과 절대 상한 중 작은 쪽에서 필드 잡몹 수를 뺀다.
    private int GetFieldRoom(WaveSettings wave)
    {
        int cap = Mathf.Min(wave.FieldMax, _waveData.AbsoluteFieldCap);
        return Mathf.Max(0, cap - _fieldMobs.Count);
    }

    // count마리를 플레이어에게서 먼 지점 pointsPerBatch개에 나눠 낸다. 한 방향에서 몰려오게 하기 위해서다.
    // 풀이 비면 거기서 멈춘다. 모자란 수는 Progress가 나중에 다시 채운다.
    private void SpawnMobs(int count, int pointsPerBatch)
    {
        if (count <= 0)
            return;

        SortSpawnPointsByDistance();
        if (_sortedPointIndices.Count == 0)
        {
            Debug.LogError($"[{nameof(BattleZone)}] {name}: 스폰 지점이 없습니다.", this);
            return;
        }

        int pointCount = Mathf.Clamp(pointsPerBatch, 1, _sortedPointIndices.Count);
        for (int i = 0; i < count; i++)
        {
            Transform point = _spawnPoints[_sortedPointIndices[i % pointCount]];
            if (!SpawnMob(GetScatteredPosition(point.position)))
                return;
        }
    }

    // 잡몹 한 마리를 풀에서 꺼내 pos에 낸다. 반드시 MonsterPool에서 꺼낸다(Instantiate 금지). 풀이 비면 false.
    private bool SpawnMob(Vector3 pos)
    {
        MonsterPool pool = Pool;
        NormalMonster mob = pool != null ? pool.GetNormalMonster(pos, GetRotationTowardPlayer(pos)) : null;
        if (mob == null)
            return false;

        WaveMember member = mob.GetComponent<WaveMember>();
        if (member == null)
        {
            Debug.LogWarning($"[{nameof(BattleZone)}] {mob.name}에 {nameof(WaveMember)}가 없어 붙입니다. 잡몹 프리팹에 붙여 두세요.", mob);
            member = mob.gameObject.AddComponent<WaveMember>();
        }

        // 풀 재사용으로 같은 몬스터를 다시 받을 수 있으므로 중복 구독을 막는다.
        member.OnDied -= OnMobDied;
        member.OnDied += OnMobDied;

        NormalMonsterAI ai = mob.GetComponent<NormalMonsterAI>();
        if (ai != null)
        {
            ai.SetPostSpawnAttackDelay(_waveData.SpawnIntroDuration);
        }

        _fieldMobs.Add(mob);
        _spawnedThisWave++;
        return true;
    }

    // 엘리트는 풀이 없어(엘리트 담당 영역) Instantiate로 만든다. 웨이브당 한 마리라 비용이 크지 않고, ResetZone에서 파괴한다.
    private void SpawnElite(EliteSpawn elite)
    {
        _eliteSpawnedThisWave = true;

        if (elite.ElitePrefab == null)
        {
            Debug.LogWarning($"[{nameof(BattleZone)}] {name}: 웨이브 {_waveIndex + 1}의 엘리트 프리팹이 비어 있어 건너뜁니다.", this);
            return;
        }

        SortSpawnPointsByDistance();
        if (_sortedPointIndices.Count == 0)
            return;

        Vector3 position = GetScatteredPosition(_spawnPoints[_sortedPointIndices[0]].position);
        GameObject instance = Instantiate(elite.ElitePrefab, position, GetRotationTowardPlayer(position));

        var entry = new EliteEntry(instance);
        entry.Member = instance.GetComponent<WaveMember>();
        if (entry.Member == null)
        {
            entry.Member = instance.AddComponent<WaveMember>();
        }

        // 엘리트 코드는 수정하지 않는다. EliteRig.Died를 받아 WaveMember로 대신 알린다.
        entry.Rig = instance.GetComponentInChildren<EliteRig>();
        if (entry.Rig != null)
        {
            WaveMember member = entry.Member;
            entry.RigDiedHandler = member.NotifyDied;
            entry.Rig.Died += entry.RigDiedHandler;
        }
        else
        {
            Debug.LogWarning($"[{nameof(BattleZone)}] {instance.name}에 EliteRig가 없어 사망을 감지할 수 없습니다. 엘리트 사망 처리에서 WaveMember.NotifyDied()를 호출해야 웨이브가 끝납니다.", instance);
        }

        entry.Member.OnDied += OnEliteDied;
        _elites.Add(entry);
        _aliveEliteCount++;

        OnEliteAppeared?.Invoke(instance);
    }

    private void OnMobDied(WaveMember member)
    {
        member.OnDied -= OnMobDied;

        for (int i = _fieldMobs.Count - 1; i >= 0; i--)
        {
            if (_fieldMobs[i] != null && _fieldMobs[i].gameObject == member.gameObject)
            {
                _fieldMobs.RemoveAt(i);
                break;
            }
        }

        Progress();
    }

    private void OnEliteDied(WaveMember member)
    {
        member.OnDied -= OnEliteDied;

        for (int i = 0; i < _elites.Count; i++)
        {
            EliteEntry entry = _elites[i];
            if (entry.Member != member || !entry.IsAlive)
                continue;

            entry.IsAlive = false;
            entry.UnsubscribeRig();
            _aliveEliteCount--;
            OnEliteDefeated?.Invoke(entry.Instance);
            break;
        }

        Progress();
    }

    // 모든 적의 사망 이벤트 구독을 끊는다.
    private void UnsubscribeAll()
    {
        for (int i = 0; i < _fieldMobs.Count; i++)
        {
            NormalMonster mob = _fieldMobs[i];
            if (mob == null)
                continue;

            WaveMember member = mob.GetComponent<WaveMember>();
            if (member != null)
            {
                member.OnDied -= OnMobDied;
            }
        }

        for (int i = 0; i < _elites.Count; i++)
        {
            EliteEntry entry = _elites[i];
            if (entry.Member != null)
            {
                entry.Member.OnDied -= OnEliteDied;
            }

            entry.UnsubscribeRig();
        }

        if (_bossInstance != null)
        {
            _bossInstance.Died -= OnBossDied;
        }
    }

    private void StopRest()
    {
        if (_restRoutine == null)
            return;

        StopCoroutine(_restRoutine);
        _restRoutine = null;
    }

    private void LockEntrance()
    {
        SetBlockersActive(true);
        if (_stageZone != null)
        {
            _stageZone.CloseGates();
        }
    }

    private void UnlockEntrance()
    {
        SetBlockersActive(false);
        if (_stageZone != null)
        {
            _stageZone.OpenGates();
        }
    }

    private void SetBlockersActive(bool isActive)
    {
        if (_entranceBlockers == null)
            return;

        for (int i = 0; i < _entranceBlockers.Length; i++)
        {
            if (_entranceBlockers[i] != null)
            {
                _entranceBlockers[i].SetActive(isActive);
            }
        }
    }

    // 비어 있지 않은 스폰 지점 인덱스를 플레이어와 먼 순서로 _sortedPointIndices에 담는다.
    // 지점 수가 적어 삽입 정렬로 충분하다. 플레이어를 모르면 배치 순서 그대로 둔다.
    private void SortSpawnPointsByDistance()
    {
        _sortedPointIndices.Clear();
        if (_spawnPoints == null)
            return;

        for (int i = 0; i < _spawnPoints.Length; i++)
        {
            if (_spawnPoints[i] != null)
            {
                _sortedPointIndices.Add(i);
            }
        }

        if (_player == null)
            return;

        Vector3 playerPosition = _player.position;
        for (int i = 1; i < _sortedPointIndices.Count; i++)
        {
            int index = _sortedPointIndices[i];
            float distance = GetSqrDistance(_spawnPoints[index].position, playerPosition);
            int j = i - 1;
            while (j >= 0 && GetSqrDistance(_spawnPoints[_sortedPointIndices[j]].position, playerPosition) < distance)
            {
                _sortedPointIndices[j + 1] = _sortedPointIndices[j];
                j--;
            }

            _sortedPointIndices[j + 1] = index;
        }
    }

    // 지점 주변 반경 안의 무작위 위치를 NavMesh 위로 맞춘다. 못 찾으면 지점 자체를, 그것도 없으면 지점 위치를 쓴다.
    private Vector3 GetScatteredPosition(Vector3 center)
    {
        Vector2 offset = UnityEngine.Random.insideUnitCircle * _spawnScatterRadius;
        var candidate = new Vector3(center.x + offset.x, center.y, center.z + offset.y);

        if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, NavMeshSampleDistance, NavMesh.AllAreas))
            return hit.position;

        if (NavMesh.SamplePosition(center, out hit, NavMeshSampleDistance, NavMesh.AllAreas))
            return hit.position;

        return center;
    }

    private Quaternion GetRotationTowardPlayer(Vector3 from)
    {
        if (_player == null)
            return Quaternion.identity;

        Vector3 direction = _player.position - from;
        direction.y = 0f;
        return direction.sqrMagnitude > 0f ? Quaternion.LookRotation(direction) : Quaternion.identity;
    }

    // 플레이어를 모르면 구역 시작 때 한 번만 찾는다. 매 프레임 찾지 않는다.
    private void FindPlayerIfMissing()
    {
        if (_player != null)
            return;

        CharacterController[] controllers = FindObjectsByType<CharacterController>(FindObjectsSortMode.None);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i].gameObject.layer == Layers.Player)
            {
                _player = controllers[i].transform;
                return;
            }
        }
    }

    private void EnsureKinematicBody()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
        {
            body = gameObject.AddComponent<Rigidbody>();
        }

        body.isKinematic = true;
        body.useGravity = false;
    }

    private static float GetSqrDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private void OnDrawGizmos()
    {
        if (_spawnPoints == null)
            return;

        Gizmos.color = Color.red;
        for (int i = 0; i < _spawnPoints.Length; i++)
        {
            Transform point = _spawnPoints[i];
            if (point == null)
                continue;

            Gizmos.DrawSphere(point.position, SpawnPointGizmoRadius);
            Gizmos.DrawWireSphere(point.position, _spawnScatterRadius);
            Gizmos.DrawLine(transform.position, point.position);
        }
    }

#if UNITY_EDITOR
    private void OnGUI()
    {
        if (!_showDebugGui)
            return;

        float x = Screen.width - GuiWidth - GuiMargin;
        int line = 0;
        DrawLine(x, line++, $"[{name}] {_phase}");

        if (_bossPrefab != null)
        {
            string bossState = _bossInstance == null ? "없음" : (_bossInstance.IsDead ? "처치" : "전투 중");
            float hp = _bossInstance != null ? _bossInstance.CurrentHealth : 0f;
            DrawLine(x, line, $"보스: {bossState}   체력: {hp:0}/{_bossPrefab.MaxHealth:0}");
            return;
        }

        if (_waveData == null)
            return;

        DrawLine(x, line++, $"웨이브: {(_phase == Phase.Idle ? 0 : _waveIndex + 1)}/{_waveData.WaveCount}");
        DrawLine(x, line++, $"필드 잡몹: {_fieldMobs.Count}   남은 보충분: {RemainingToSpawn}");

        bool isEliteEnabled = _phase != Phase.Idle && CurrentWave.Elite.Enabled;
        DrawLine(x, line++, $"엘리트: {(isEliteEnabled ? (_eliteSpawnedThisWave ? "등장" : "대기") : "없음")}   살아 있음: {_aliveEliteCount}");

        float restRemaining = _phase == Phase.Rest ? Mathf.Max(0f, _restEndTime - Time.time) : 0f;
        DrawLine(x, line, $"휴식 남은 시간: {restRemaining:0.0}초");
    }

    private static void DrawLine(float x, int line, string text)
    {
        GUI.Label(new Rect(x, GuiMargin + line * GuiLineHeight, GuiWidth, GuiLineHeight), text);
    }
#endif

    // 이 구역이 만든 엘리트 하나와 사망 연결 정보.
    private sealed class EliteEntry
    {
        public readonly GameObject Instance;
        public WaveMember Member;
        public EliteRig Rig;
        public Action RigDiedHandler;
        public bool IsAlive = true;

        public EliteEntry(GameObject instance)
        {
            Instance = instance;
        }

        public void UnsubscribeRig()
        {
            if (Rig != null && RigDiedHandler != null)
            {
                Rig.Died -= RigDiedHandler;
            }

            RigDiedHandler = null;
        }
    }
}
