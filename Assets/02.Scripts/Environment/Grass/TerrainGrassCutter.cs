using System;
using System.Collections.Generic;
using UnityEngine;

// 지형에 Paint Trees로 심은 풀을 플레이어 공격으로 베어 낸다.
// 원본 TerrainData 에셋은 건드리지 않도록 실행할 때 복제본을 만들어 지형과 지형 충돌체에 끼운다.
// 베인 풀은 칼이 지나가는 순서대로(한쪽 끝 → 반대쪽 끝) 하나씩 지형에서 지워지고,
// 그 자리에 같은 모양의 풀이 나타나 끝에서부터 들쭉날쭉하게 깎여 나가며 사라진다. 다시 자라지 않는다.
// 짝이 없는 프로토타입(나무 등)은 베지 않는다.
// 짝(BurnPair)과 사라지는 풀 프리팹은 Tools/Map/풀 베기 설정 메뉴가 만든다.
[DisallowMultipleComponent]
public class TerrainGrassCutter : MonoBehaviour
{
    // 칼이 지나가는 방향. 플레이어 코드가 휘두르는 방향을 알려주지 않아 정해진 규칙으로 고른다
    public enum SweepDirection
    {
        // 한 번은 오른쪽→왼쪽, 다음은 왼쪽→오른쪽 (연격이 좌우로 번갈아 베는 것에 맞춘다)
        Alternate,
        RightToLeft,
        LeftToRight
    }

    // 원본 풀 프리팹과 그 풀이 사라지는 모습 프리팹 한 쌍
    [Serializable]
    public struct BurnPair
    {
        [SerializeField] private GameObject _source;

        // 루트는 풀 뿌리, 첫 자식이 Grass Burn 머티리얼을 쓴 풀 메시
        [SerializeField] private GameObject _burn;

        public GameObject Source => _source;
        public GameObject Burn => _burn;

        public BurnPair(GameObject source, GameObject burn)
        {
            _source = source;
            _burn = burn;
        }
    }

    // 칼이 지나가기를 기다리는 풀
    private struct PendingCut
    {
        public int Index;
        public int Pair;
        public float StartTime;
    }

    // 사라지는 중인 풀
    private struct BurningGrass
    {
        public Transform Root;
        public Renderer Renderer;
        public int Pair;
        public float Age;
    }

    // 이 각도 이상이면 방향을 보지 않고 둘레 전체를 벤다
    private const float FullCircleAngle = 360f;

    // 베지 않는 프로토타입 표시
    private const int NotCuttable = -1;

    private static readonly int BurnId = Shader.PropertyToID("_Burn");
    private static readonly int BurnBottomId = Shader.PropertyToID("_BurnBottom");
    private static readonly int BurnTopId = Shader.PropertyToID("_BurnTop");

    // 메시를 읽지 못했을 때 쓰는 오브젝트 공간 높이 범위
    private static readonly Vector2 DefaultHeightRange = new Vector2(0f, 1f);

    // 비워 두면 같은 오브젝트나 씬의 활성 지형을 쓴다
    [SerializeField] private Terrain _terrain;

    // 비워 두면 씬에서 찾는다. 연격·강공격·스킬이 판정한 범위를 여기서 받는다
    [SerializeField] private PlayerCombat _playerCombat;

    [SerializeField] private BurnPair[] _burnPairs;

    [Header("베는 범위")]
    // 공격 판정 범위가 이보다 작아도 최소 이만큼은 벤다 (연격처럼 판정이 좁은 공격도 풀이 시원하게 베이도록)
    [SerializeField] private float _cutRadius = 1.8f;

    [SerializeField, Range(0f, 360f)] private float _cutAngle = 160f;

    // 플레이어 발 높이와 이만큼 넘게 차이 나는 풀은 베지 않는다 (m). 절벽 위·아래 풀 보호
    [SerializeField] private float _cutHeightRange = 1.5f;

    [Header("칼 궤적 순서")]
    [SerializeField] private SweepDirection _sweepDirection = SweepDirection.Alternate;

    // 부채꼴 한쪽 끝에서 반대쪽 끝까지 베는 데 걸리는 시간 (초)
    [SerializeField] private float _sweepDuration = 0.12f;

    // 같은 각도의 풀끼리도 조금씩 어긋나게 하는 시간 (초)
    [SerializeField] private float _sweepJitter = 0.02f;

    [Header("사라지기")]
    // 끝에서 뿌리까지 다 사라지는 데 걸리는 시간 (초)
    [SerializeField] private float _burnDuration = 0.9f;

    // 사라지는 진행 곡선 (가로: 시간 비율, 세로: _Burn)
    [SerializeField] private AnimationCurve _burnCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // 동시에 사라지는 풀 수 상한. 넘으면 그 풀은 바로 사라진다
    [SerializeField] private int _maxBurningGrass = 64;

    [Header("공간 분할")]
    // 풀을 나눠 담는 격자 한 칸 크기 (m)
    [SerializeField] private float _gridCellSize = 2f;

    private TerrainData _sourceData;
    private TerrainData _runtimeData;
    private TerrainCollider _terrainCollider;
    private MaterialPropertyBlock _propertyBlock;

    private TreeInstance[] _instances;
    private Vector3[] _worldPositions;

    // 이미 베기로 정해진 풀 (칼이 지나가기를 기다리는 풀 포함)
    private bool[] _isClaimed;

    // 프로토타입 번호 → 짝 번호 (없으면 NotCuttable)
    private int[] _pairOfPrototype;

    // 격자: 칸마다 _cellItems에서 시작 위치. 칸 c의 풀은 _cellItems[_cellStart[c] .. _cellStart[c + 1])
    private int[] _cellStart;
    private int[] _cellItems;
    private int _cellCountX;
    private int _cellCountZ;
    private Vector3 _gridOrigin;

    // 짝별 쉬고 있는 사라지는 풀과, 그 메시의 오브젝트 공간 높이 범위
    private List<Transform>[] _burnPools;
    private Vector2[] _burnHeightRange;
    private Transform _burnParent;

    private readonly List<PendingCut> _pendingCuts = new List<PendingCut>();
    private readonly List<BurningGrass> _burningGrass = new List<BurningGrass>();

    private bool _isNextSweepRightToLeft = true;
    private bool _isDirty;

    public int CutCount { get; private set; }

    // 풀을 벴다 (판정 중심, 이번에 벤 수). 소리 등에서 구독한다
    public event Action<Vector3, int> GrassCut;

    private void Awake()
    {
        if (_terrain == null) _terrain = GetComponent<Terrain>();
        if (_terrain == null) _terrain = Terrain.activeTerrain;
        if (_playerCombat == null) _playerCombat = FindAnyObjectByType<PlayerCombat>();

        if (_terrain == null || _terrain.terrainData == null || _burnPairs == null || _burnPairs.Length == 0)
        {
            Debug.LogWarning("[TerrainGrassCutter] - 지형이나 풀 짝이 없어 풀 베기를 끕니다.");
            enabled = false;
            return;
        }

        _propertyBlock = new MaterialPropertyBlock();

        CloneTerrainData();
        BuildPrototypeMap();
        BuildGrid();
        CreateBurnPools();
    }

    private void OnEnable()
    {
        if (_playerCombat == null) return;

        _playerCombat.HitAreaEvent += OnHitArea;
        _playerCombat.HitPathEvent += OnHitPath;
    }

    private void OnDisable()
    {
        if (_playerCombat != null)
        {
            _playerCombat.HitAreaEvent -= OnHitArea;
            _playerCombat.HitPathEvent -= OnHitPath;
        }

        FinishAll();
        ApplyCuts();
    }

    private void Update()
    {
        UpdatePendingCuts();
        UpdateBurningGrass(Time.deltaTime);
    }

    private void LateUpdate()
    {
        ApplyCuts();
    }

    private void OnDestroy()
    {
        if (_runtimeData == null) return;

        if (_terrain != null && _terrain.terrainData == _runtimeData) _terrain.terrainData = _sourceData;
        if (_terrainCollider != null && _terrainCollider.terrainData == _runtimeData) _terrainCollider.terrainData = _sourceData;

        Destroy(_runtimeData);
        _runtimeData = null;
    }

    // 연격·강공격·한손검 스킬처럼 한 지점을 중심으로 판정한 공격
    private void OnHitArea(Vector3 attackerPosition, Vector3 groundCenter, Vector3 forward, float radius, float angle)
    {
        CutArea(attackerPosition, groundCenter, forward, Mathf.Max(radius, _cutRadius), Mathf.Max(angle, _cutAngle));
    }

    // 쌍검 스킬 돌진처럼 지나간 길을 따라 판정한 공격
    private void OnHitPath(Vector3 groundFrom, Vector3 groundTo, float radius)
    {
        CutAlong(groundFrom, groundTo, radius);
    }

    // origin에서 forward 쪽 부채꼴 안의 풀을 벤다. 벤 수를 돌려준다.
    // 다른 공격(스킬·적 공격 등)에서 범위를 직접 넘겨 부를 수도 있다
    public int Cut(Vector3 origin, Vector3 forward, float radius, float angle, float forwardOffset)
    {
        forward.y = 0f;
        forward = forward.sqrMagnitude > Mathf.Epsilon ? forward.normalized : Vector3.forward;

        return CutArea(origin, origin + forward * forwardOffset, forward, radius, angle);
    }

    // from에서 to까지 지나간 길 양옆 radius 안의 풀을 벤다. 벤 수를 돌려준다
    public int CutAlong(Vector3 from, Vector3 to, float radius)
    {
        if (_instances == null) return 0;

        float pathX = to.x - from.x;
        float pathZ = to.z - from.z;
        float lengthSqr = pathX * pathX + pathZ * pathZ;
        float radiusSqr = radius * radius;
        float now = Time.time;

        GetCell(Mathf.Min(from.x, to.x) - radius, Mathf.Min(from.z, to.z) - radius, out int minX, out int minZ);
        GetCell(Mathf.Max(from.x, to.x) + radius, Mathf.Max(from.z, to.z) + radius, out int maxX, out int maxZ);

        int cutCount = 0;

        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                int cell = z * _cellCountX + x;

                for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                {
                    int index = _cellItems[k];
                    if (_isClaimed[index]) continue;

                    Vector3 grass = _worldPositions[index];
                    if (Mathf.Abs(grass.y - from.y) > _cutHeightRange) continue;

                    // 길 위에서 풀과 가장 가까운 점까지의 거리
                    float t = lengthSqr > Mathf.Epsilon ? Mathf.Clamp01(((grass.x - from.x) * pathX + (grass.z - from.z) * pathZ) / lengthSqr) : 0f;
                    float dx = grass.x - (from.x + pathX * t);
                    float dz = grass.z - (from.z + pathZ * t);
                    if (dx * dx + dz * dz > radiusSqr) continue;

                    // 돌진은 프레임마다 짧게 나눠 들어오므로 지나간 순서는 프레임이 맞춰 준다
                    ClaimCut(index, now + UnityEngine.Random.Range(0f, _sweepJitter));
                    cutCount++;
                }
            }
        }

        return CompleteCut(to, cutCount);
    }

    // origin(공격자 위치)에서 본 forward 쪽 각도 안이면서 center에서 radius 안인 풀을 벤다
    private int CutArea(Vector3 origin, Vector3 center, Vector3 forward, float radius, float angle)
    {
        if (_instances == null) return 0;

        forward.y = 0f;
        forward = forward.sqrMagnitude > Mathf.Epsilon ? forward.normalized : Vector3.forward;

        float radiusSqr = radius * radius;
        float halfAngle = Mathf.Min(angle, FullCircleAngle) * 0.5f;
        bool isRightToLeft = NextSweepIsRightToLeft();
        float now = Time.time;

        GetCell(center.x - radius, center.z - radius, out int minX, out int minZ);
        GetCell(center.x + radius, center.z + radius, out int maxX, out int maxZ);

        int cutCount = 0;

        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                int cell = z * _cellCountX + x;

                for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                {
                    int index = _cellItems[k];
                    if (_isClaimed[index]) continue;

                    Vector3 grass = _worldPositions[index];
                    if (Mathf.Abs(grass.y - origin.y) > _cutHeightRange) continue;

                    float dx = grass.x - center.x;
                    float dz = grass.z - center.z;
                    if (dx * dx + dz * dz > radiusSqr) continue;

                    // 오른쪽이 +인 각도. 부채꼴 밖이면 건너뛴다
                    float signedAngle = GetSignedAngle(origin, forward, grass);
                    if (Mathf.Abs(signedAngle) > halfAngle) continue;

                    ClaimCut(index, now + GetSweepDelay(signedAngle, halfAngle, isRightToLeft));
                    cutCount++;
                }
            }
        }

        return CompleteCut(center, cutCount);
    }

    // 풀을 베기로 정하고, startTime에 칼이 지나가면 지형에서 지운다
    private void ClaimCut(int index, float startTime)
    {
        _isClaimed[index] = true;
        _pendingCuts.Add(
            new PendingCut
            {
                Index = index,
                Pair = _pairOfPrototype[_instances[index].prototypeIndex],
                StartTime = startTime
            }
        );
    }

    private int CompleteCut(Vector3 center, int cutCount)
    {
        if (cutCount == 0) return 0;

        CutCount += cutCount;
        GrassCut?.Invoke(center, cutCount);
        return cutCount;
    }

    private bool NextSweepIsRightToLeft()
    {
        switch (_sweepDirection)
        {
            case SweepDirection.RightToLeft:
                return true;
            case SweepDirection.LeftToRight:
                return false;
            default:
                bool isRightToLeft = _isNextSweepRightToLeft;
                _isNextSweepRightToLeft = !_isNextSweepRightToLeft;
                return isRightToLeft;
        }
    }

    private static float GetSignedAngle(Vector3 origin, Vector3 forward, Vector3 grass)
    {
        Vector3 toGrass = grass - origin;
        toGrass.y = 0f;
        if (toGrass.sqrMagnitude <= Mathf.Epsilon) return 0f;

        return Vector3.SignedAngle(forward, toGrass, Vector3.up);
    }

    // 칼이 시작하는 쪽 끝이 0, 반대쪽 끝이 _sweepDuration
    private float GetSweepDelay(float signedAngle, float halfAngle, bool isRightToLeft)
    {
        float ratio = halfAngle > Mathf.Epsilon ? Mathf.InverseLerp(-halfAngle, halfAngle, signedAngle) : 0f;
        if (isRightToLeft) ratio = 1f - ratio;

        return ratio * _sweepDuration + UnityEngine.Random.Range(0f, _sweepJitter);
    }

    // 칼이 지나간 풀을 지형에서 지우고 사라지는 풀로 바꾼다
    private void UpdatePendingCuts()
    {
        float now = Time.time;

        for (int i = _pendingCuts.Count - 1; i >= 0; i--)
        {
            PendingCut pending = _pendingCuts[i];
            if (pending.StartTime > now) continue;

            Ignite(pending);
            _pendingCuts.RemoveAt(i);
        }
    }

    private void Ignite(PendingCut pending)
    {
        TreeInstance instance = _instances[pending.Index];
        Vector3 grass = _worldPositions[pending.Index];

        // 지형 풀은 크기를 0으로 만들어 숨긴다 (배열 순서를 지켜 격자 번호가 어긋나지 않게)
        _instances[pending.Index].widthScale = 0f;
        _instances[pending.Index].heightScale = 0f;
        _isDirty = true;

        TrySpawnBurning(pending.Pair, instance, grass);
    }

    // 상한을 넘었거나 프리팹이 없으면 아무것도 만들지 않는다 (지형에서 지운 풀은 그대로 사라진다)
    private void TrySpawnBurning(int pair, TreeInstance instance, Vector3 grass)
    {
        if (pair == NotCuttable || _burningGrass.Count >= _maxBurningGrass) return;

        GameObject prefab = _burnPairs[pair].Burn;
        if (prefab == null || prefab.transform.childCount == 0) return;

        Transform root = TakeBurning(pair, prefab);
        Vector3 prefabScale = prefab.transform.localScale;

        // 지형 풀과 같은 위치·방향·크기로 놓는다
        root.SetPositionAndRotation(grass, Quaternion.Euler(0f, instance.rotation * Mathf.Rad2Deg, 0f));
        root.localScale = new Vector3(
            prefabScale.x * instance.widthScale,
            prefabScale.y * instance.heightScale,
            prefabScale.z * instance.widthScale
        );
        root.gameObject.SetActive(true);

        Renderer burnRenderer = root.GetChild(0).GetComponent<Renderer>();
        SetBurn(burnRenderer, pair, 0f);

        _burningGrass.Add(
            new BurningGrass
            {
                Root = root,
                Renderer = burnRenderer,
                Pair = pair,
                Age = 0f
            }
        );
    }

    private void UpdateBurningGrass(float deltaTime)
    {
        for (int i = _burningGrass.Count - 1; i >= 0; i--)
        {
            BurningGrass burning = _burningGrass[i];
            burning.Age += deltaTime;

            float ratio = _burnDuration > Mathf.Epsilon ? burning.Age / _burnDuration : 1f;

            if (ratio >= 1f)
            {
                ReturnBurning(burning);
                _burningGrass.RemoveAt(i);
                continue;
            }

            SetBurn(burning.Renderer, burning.Pair, _burnCurve.Evaluate(ratio));
            _burningGrass[i] = burning;
        }
    }

    private void SetBurn(Renderer burnRenderer, int pair, float burn)
    {
        Vector2 heightRange = _burnHeightRange[pair];
        _propertyBlock.SetFloat(BurnId, burn);
        _propertyBlock.SetFloat(BurnBottomId, heightRange.x);
        _propertyBlock.SetFloat(BurnTopId, heightRange.y);
        burnRenderer.SetPropertyBlock(_propertyBlock);
    }

    // 꺼질 때: 기다리던 풀은 바로 지우고, 사라지던 풀은 정리한다
    private void FinishAll()
    {
        foreach (PendingCut pending in _pendingCuts)
        {
            _instances[pending.Index].widthScale = 0f;
            _instances[pending.Index].heightScale = 0f;
            _isDirty = true;
        }

        _pendingCuts.Clear();

        foreach (BurningGrass burning in _burningGrass)
        {
            ReturnBurning(burning);
        }

        _burningGrass.Clear();
    }

    // 한 프레임에 여러 풀이 지워져도 지형에는 한 번만 반영한다
    private void ApplyCuts()
    {
        if (!_isDirty || _runtimeData == null) return;

        _isDirty = false;
        _runtimeData.SetTreeInstances(_instances, false);
    }

    private void CloneTerrainData()
    {
        _sourceData = _terrain.terrainData;
        _runtimeData = Instantiate(_sourceData);
        _runtimeData.name = $"{_sourceData.name} (Runtime)";
        _terrain.terrainData = _runtimeData;

        _terrainCollider = _terrain.GetComponent<TerrainCollider>();
        if (_terrainCollider != null) _terrainCollider.terrainData = _runtimeData;
    }

    private void BuildPrototypeMap()
    {
        TreePrototype[] prototypes = _runtimeData.treePrototypes;
        _pairOfPrototype = new int[prototypes.Length];

        for (int i = 0; i < prototypes.Length; i++)
        {
            _pairOfPrototype[i] = FindPair(prototypes[i].prefab);
        }

        _instances = _runtimeData.treeInstances;
        _isClaimed = new bool[_instances.Length];
    }

    private int FindPair(GameObject prefab)
    {
        if (prefab == null) return NotCuttable;

        for (int i = 0; i < _burnPairs.Length; i++)
        {
            if (_burnPairs[i].Source == prefab && _burnPairs[i].Burn != null) return i;
        }

        return NotCuttable;
    }

    // 벨 수 있는 풀만 격자 칸별로 모은다 (칸별 개수 → 시작 위치 → 채우기)
    private void BuildGrid()
    {
        Vector3 size = _runtimeData.size;
        _gridOrigin = _terrain.transform.position;
        _cellCountX = Mathf.Max(1, Mathf.CeilToInt(size.x / _gridCellSize));
        _cellCountZ = Mathf.Max(1, Mathf.CeilToInt(size.z / _gridCellSize));

        int cellCount = _cellCountX * _cellCountZ;
        int[] cellOf = new int[_instances.Length];
        _cellStart = new int[cellCount + 1];
        _worldPositions = new Vector3[_instances.Length];

        int cuttableCount = 0;

        for (int i = 0; i < _instances.Length; i++)
        {
            Vector3 world = Vector3.Scale(_instances[i].position, size) + _gridOrigin;
            _worldPositions[i] = world;
            cellOf[i] = NotCuttable;

            if (_pairOfPrototype[_instances[i].prototypeIndex] == NotCuttable) continue;

            GetCell(world.x, world.z, out int x, out int z);
            int cell = z * _cellCountX + x;
            cellOf[i] = cell;
            _cellStart[cell + 1]++;
            cuttableCount++;
        }

        for (int c = 0; c < cellCount; c++)
        {
            _cellStart[c + 1] += _cellStart[c];
        }

        _cellItems = new int[cuttableCount];
        int[] cursor = new int[cellCount];

        for (int i = 0; i < _instances.Length; i++)
        {
            int cell = cellOf[i];
            if (cell == NotCuttable) continue;

            _cellItems[_cellStart[cell] + cursor[cell]] = i;
            cursor[cell]++;
        }
    }

    private void GetCell(float worldX, float worldZ, out int x, out int z)
    {
        x = Mathf.Clamp(Mathf.FloorToInt((worldX - _gridOrigin.x) / _gridCellSize), 0, _cellCountX - 1);
        z = Mathf.Clamp(Mathf.FloorToInt((worldZ - _gridOrigin.z) / _gridCellSize), 0, _cellCountZ - 1);
    }

    private void CreateBurnPools()
    {
        _burnPools = new List<Transform>[_burnPairs.Length];
        _burnHeightRange = new Vector2[_burnPairs.Length];

        for (int i = 0; i < _burnPairs.Length; i++)
        {
            _burnPools[i] = new List<Transform>();
            _burnHeightRange[i] = GetMeshHeightRange(_burnPairs[i].Burn);
        }

        _burnParent = new GameObject("BurningGrass").transform;
        _burnParent.SetParent(transform, false);
    }

    // 셰이더가 위·아래를 알 수 있도록 메시의 오브젝트 공간 높이 범위를 읽어 둔다
    private static Vector2 GetMeshHeightRange(GameObject prefab)
    {
        if (prefab == null || prefab.transform.childCount == 0) return DefaultHeightRange;

        MeshFilter filter = prefab.transform.GetChild(0).GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return DefaultHeightRange;

        Bounds bounds = filter.sharedMesh.bounds;
        return new Vector2(bounds.min.y, bounds.max.y);
    }

    private Transform TakeBurning(int pair, GameObject prefab)
    {
        List<Transform> pool = _burnPools[pair];

        if (pool.Count == 0) return Instantiate(prefab, _burnParent).transform;

        int last = pool.Count - 1;
        Transform root = pool[last];
        pool.RemoveAt(last);
        return root;
    }

    private void ReturnBurning(BurningGrass burning)
    {
        if (burning.Root == null) return;

        burning.Root.gameObject.SetActive(false);
        _burnPools[burning.Pair].Add(burning.Root);
    }
}
