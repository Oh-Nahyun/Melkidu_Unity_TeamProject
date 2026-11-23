using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Timeline;

// 엘리트 등장 연출을 시작하는 씬 관리자. 엘리트가 스폰된 직후 Play를 부른다.
// 하는 일: 밟힐 잡몹을 고르고(없으면 연출용으로 하나 만든다), 착지 리그를 배치하고, 연출 동안 플레이어 입력을 막는다.
// 남은 잡몹은 보통 플레이어 바로 옆에 붙어 있다. 그대로 찍으면 연출 카메라가 플레이어 뒤로 가므로,
// 연출 첫 컷에서 무대를 플레이어로부터 _stageDistance만큼 떨어진 곳에 다시 잡는다(컷이 바뀌는 순간이라 순간이동이 보이지 않는다).
// 무대의 +Z는 항상 플레이어를 향한다(발치 샷에 플레이어가 들어와야 한다). 그래서 무대를 돌리지 않고, 플레이어 주변 여러 방향 중
// 벽에 가리지 않고 지형 덤불(충돌체가 없어 Raycast로 잡히지 않는다)이 가장 적은 방향에 무대를 놓는다.
// 첫 등장은 도약 풀버전, 두 번째부터는 짧은 버전을 쓴다.
// 실행 순서: PlayerController(0)가 제자리 회전을 정한 뒤에 Update가 돌아 연출 동안 그 회전을 취소해야 한다.
[DefaultExecutionOrder(ExecutionOrder)]
public class EliteIntroDirector : MonoBehaviour
{
    // 플레이어 스크립트(기본 0)보다 늦고 CinemachineBrain(100)보다 이르게 돈다.
    private const int ExecutionOrder = 50;

    // Input System 프로젝트 액션 중 플레이어 조작 맵 이름. 연출 동안 통째로 끈다.
    private const string PlayerActionMapName = "Player";

    // 연출용 잡몹을 둘 NavMesh 위치를 찾는 반경(m)
    private const float NavMeshSampleRadius = 3f;

    // 방향 벡터가 이보다 짧으면 방향을 알 수 없는 것으로 본다
    private const float MinDirectionSqrMagnitude = 0.0001f;

    // 카메라 시선을 검사할 때 무대·플레이어의 기준 높이(m). 몸통 높이쯤이다.
    private const float ViewCheckHeight = 1f;

    // 벽에 가린 방향의 점수. 어떤 방향도 통과하지 못하면 점수가 가장 높은 방향을 쓴다.
    private const float BlockedViewScore = -1f;

    // 카메라 시선을 가리는지 검사할 레이어
    private const int ViewObstacleMask = (1 << Layers.Ground) | (1 << Layers.Environment);

    // 덤불 양을 잴 때 무대 → 플레이어 선을 따라 몇 m 간격으로 볼지
    private const float DetailSampleStep = 0.5f;

    // 선 좌우로 몇 m까지 볼지. 연출 카메라들이 이 폭 안에 놓인다.
    private const float DetailSampleHalfWidth = 1.5f;

    // 무대 원점 뒤로 몇 m부터 볼지. 잡몹이 도망치기 시작하는 구간이다.
    private const float DetailSampleBehind = 2f;

    // 무대를 놓아 볼 방향 후보(도). 0 = 게임 카메라가 보는 방향.
    // 연출이 끝나고 돌아온 카메라가 엘리트를 바로 보도록 앞쪽 후보를 먼저 쓰고, 덤불이 같으면 앞쪽을 고른다.
    private static readonly float[] StageDirectionCandidates = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f };

    [SerializeField]
    private EliteIntroRig _rigPrefab;

    [Header("Timeline")]

    [SerializeField]
    private TimelineAsset _leapTimeline;

    [SerializeField]
    private TimelineAsset _shortTimeline;

    [Header("규칙")]

    [Tooltip("두 번째 등장부터 짧은 연출을 쓸지")]
    [SerializeField]
    private bool _useShortAfterFirst = true;

    [Header("무대")]

    [Tooltip("밟힐 잡몹이 도망치기 시작하는 지점(리그 원점)을 플레이어에게서 얼마나 떨어뜨릴지 (m). 연출 카메라가 플레이어 앞에 오도록 Timeline의 카메라 거리보다 커야 한다. 발치 샷(Cam_Feet)은 이 거리(13m)에 선 플레이어가 화면 오른쪽 위에 들어오게 놓여 있다")]
    [SerializeField, Min(0f)]
    private float _stageDistance = 13f;

    [Tooltip("연출 카메라와 무대 사이 시선에서 플레이어가 이 거리(m) 이상 떨어져 있어야 그 방향을 쓴다. 카메라가 플레이어 몸에 박히거나 가리는 것을 막는다")]
    [SerializeField, Min(0f)]
    private float _playerClearance = 2f;

    [Tooltip("무대를 고를 때 연출 카메라가 그 자리 지면보다 이만큼(m)은 위에 있어야 한다. 경사가 심해 카메라가 땅에 묻히는 방향을 피한다")]
    [SerializeField, Min(0f)]
    private float _minCameraHeight = 0.15f;

    [Header("밟힐 잡몹이 없을 때")]

    [Tooltip("남은 잡몹이 하나도 없을 때 연출용으로 꺼낼 잡몹 프리팹")]
    [SerializeField]
    private NormalMonster _fallbackVictimPrefab;

    private readonly List<EliteIntroVictim> _victims = new List<EliteIntroVictim>();

    // 리그 프리팹의 연출 카메라 로컬 위치. 무대 방향을 고를 때 재사용한다.
    private readonly List<Vector3> _cameraPoints = new List<Vector3>();

    // 지형마다 디테일 종류별 최대 높이(m). 덤불 양을 잴 때 키 큰 디테일을 더 무겁게 센다.
    private readonly List<float[]> _detailHeights = new List<float[]>();

    // 플레이어 주변에 지형 나무로 심은 풀·덤불·나무의 위치. 맵에 따라 풀을 디테일이 아니라 나무로 심기도 한다(Real_Test_Map).
    private readonly List<Vector3> _treePoints = new List<Vector3>();

    private InputActionMap _playerActions;

    // 연출 동안 제자리 회전을 막을 플레이어 컴포넌트
    private PlayerTurn _playerTurn;

    private EliteIntroRig _currentRig;
    private EliteRig _currentElite;
    private bool _hasPlayedFull;

    public bool IsPlaying => _currentRig != null;

    // 엘리트가 포효하는 순간. HUD가 엘리트 HP바를 이때 띄운다.
    public event Action<EliteRig> RoarStarted;

    // 연출이 끝나 엘리트가 싸우기 시작할 때
    public event Action<EliteRig> Finished;

    private void Awake()
    {
        _playerActions = InputSystem.actions != null ? InputSystem.actions.FindActionMap(PlayerActionMapName) : null;
    }

    // PlayerTurn은 플레이어가 서 있을 때 몸을 "지금 화면을 찍는 카메라(Camera.main)" 쪽으로 90·180도 돌린다.
    // 연출 카메라는 엘리트 쪽에서 플레이어를 보기도 해서, 그대로 두면 플레이어가 엘리트를 등지고 돈다.
    // PlayerController가 회전을 정한 직후(실행 순서 50) 매 프레임 취소한다.
    // 프로토타입: 플레이어 코드는 고치지 않는다. 플레이어 담당과 연출 중 잠금 API를 맞추면 그쪽으로 바꾼다.
    private void Update()
    {
        if (_currentRig != null && _playerTurn != null)
        {
            _playerTurn.StopTurn();
        }
    }

    private void OnDisable()
    {
        // 연출 도중 꺼지면 리그를 지워 엘리트를 놓아주고 입력을 되돌린다.
        if (_currentRig != null)
        {
            Destroy(_currentRig.gameObject);
            HandleRigFinished();
        }
    }

    // 규칙에 따라 연출을 고른다. 첫 등장은 풀버전, 이후는 짧은 버전.
    public void Play(EliteRig elite, IReadOnlyList<NormalMonster> remainingMobs, Transform player)
    {
        EliteIntroVariant variant = _hasPlayedFull && _useShortAfterFirst ? EliteIntroVariant.Short : EliteIntroVariant.Leap;
        Play(variant, elite, remainingMobs, player);
    }

    // 연출 종류를 직접 골라 재생한다. 테스트(EliteIntroTester)에서 쓴다.
    public void Play(EliteIntroVariant variant, EliteRig elite, IReadOnlyList<NormalMonster> remainingMobs, Transform player)
    {
        if (IsPlaying || elite == null || player == null || _rigPrefab == null)
            return;

        TimelineAsset timeline = GetTimeline(variant);
        if (timeline == null)
        {
            Debug.LogWarning($"[{nameof(EliteIntroDirector)}] {variant} Timeline이 비어 있어 연출 없이 시작합니다.", this);
            return;
        }

        CollectVictims(remainingMobs, player);
        if (_victims.Count == 0)
        {
            Debug.LogWarning($"[{nameof(EliteIntroDirector)}] 밟힐 잡몹을 만들지 못해 연출 없이 시작합니다.", this);
            return;
        }

        // 리그 원점 = 무대(첫 잡몹이 옮겨 갈 자리). 잡몹은 리그 +Z(플레이어 쪽)로 도망친다.
        ChooseStage(player, out Vector3 origin, out Quaternion rotation);

        _currentElite = elite;
        _currentRig = Instantiate(_rigPrefab, origin, rotation);
        _currentRig.RoarStarted += HandleRoarStarted;
        _currentRig.Finished += HandleRigFinished;

        if (variant != EliteIntroVariant.Short)
        {
            _hasPlayedFull = true;
        }

        SetPlayerInputEnabled(false);
        HoldPlayerFacing(player, origin);
        _currentRig.Play(timeline, elite, _victims, FindBrain());
    }

    // 연출 첫 컷에서 플레이어 몸과 게임 카메라 시점을 무대(엘리트가 떨어질 곳) 쪽으로 돌려 두고, 연출 동안 제자리 회전을 막는다.
    // 첫 컷이 바뀌는 순간이라 도는 모습은 보이지 않는다. 발치 샷에서 엘리트와 마주 선 플레이어가 보이고,
    // 연출이 끝나 게임 카메라로 돌아올 때도 카메라가 엘리트 쪽을 보고 있어 크게 돌며 꼬이지 않는다.
    private void HoldPlayerFacing(Transform player, Vector3 stageOrigin)
    {
        _playerTurn = player.GetComponentInChildren<PlayerTurn>();
        if (_playerTurn != null)
        {
            _playerTurn.StopTurn();
        }

        Vector3 toStage = stageOrigin - player.position;
        toStage.y = 0f;
        if (toStage.sqrMagnitude < MinDirectionSqrMagnitude)
            return;

        PlayerCamera playerCamera = player.GetComponentInChildren<PlayerCamera>();
        if (playerCamera != null)
        {
            playerCamera.LookToward(toStage);
        }

        PlayerMovement movement = player.GetComponentInChildren<PlayerMovement>();
        if (movement != null)
        {
            movement.Teleport(movement.transform.position, Quaternion.LookRotation(toStage));
        }
    }

    // 플레이어 주변 방향 후보마다 무대를 놓아 보고 고른다.
    // 1) 카메라 시선이 벽에 가리지 않고 플레이어와 충분히 떨어진 후보 중 2) 덤불이 가장 적은 곳. 덤불이 없으면 바로 쓴다.
    // 시선이 깨끗한 후보가 하나도 없으면 시선 점수가 가장 높은 후보를 쓴다.
    private void ChooseStage(Transform player, out Vector3 origin, out Quaternion rotation)
    {
        _rigPrefab.GetCameraLocalPositions(_cameraPoints);
        Terrain[] terrains = Terrain.activeTerrains;
        Vector3 playerPosition = player.position;
        CacheDetailHeights(terrains);
        CacheTreePoints(terrains, playerPosition);

        Vector3 forward = GetViewForward(player);

        origin = playerPosition;
        rotation = Quaternion.identity;
        bool hasClearView = false;
        float bestDetail = float.MaxValue;
        float bestViewScore = float.NegativeInfinity;

        foreach (float yaw in StageDirectionCandidates)
        {
            Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * forward;
            Vector3 candidate = GetStageOrigin(playerPosition, direction);
            Quaternion candidateRotation = GetStageRotation(candidate, playerPosition, direction);
            float viewScore = ScoreView(candidate, candidateRotation, playerPosition);

            if (viewScore < _playerClearance)
            {
                if (!hasClearView && viewScore > bestViewScore)
                {
                    bestViewScore = viewScore;
                    origin = candidate;
                    rotation = candidateRotation;
                }

                continue;
            }

            float detail = MeasureDetail(terrains, candidate, playerPosition);
            if (hasClearView && detail >= bestDetail)
                continue;

            hasClearView = true;
            bestDetail = detail;
            origin = candidate;
            rotation = candidateRotation;

            if (detail <= 0f)
                return;
        }
    }

    // 게임 카메라가 보는 수평 방향. 카메라가 없으면 플레이어 정면을 쓴다.
    private static Vector3 GetViewForward(Transform player)
    {
        Camera mainCamera = Camera.main;
        Vector3 forward = mainCamera != null ? mainCamera.transform.forward : player.forward;
        forward.y = 0f;
        return forward.sqrMagnitude < MinDirectionSqrMagnitude ? Vector3.forward : forward.normalized;
    }

    // 플레이어에게서 direction으로 _stageDistance만큼 떨어진 NavMesh 위 지점. 벽이 가로막으면 벽 앞까지만 간다.
    private Vector3 GetStageOrigin(Vector3 playerPosition, Vector3 direction)
    {
        Vector3 target = playerPosition + direction * _stageDistance;
        if (NavMesh.Raycast(playerPosition, target, out NavMeshHit wallHit, NavMesh.AllAreas))
        {
            target = wallHit.position;
        }

        return NavMesh.SamplePosition(target, out NavMeshHit hit, NavMeshSampleRadius, NavMesh.AllAreas)
            ? hit.position
            : target;
    }

    // 무대 +Z가 플레이어를 향하게 한다.
    private static Quaternion GetStageRotation(Vector3 origin, Vector3 playerPosition, Vector3 direction)
    {
        Vector3 toPlayer = playerPosition - origin;
        toPlayer.y = 0f;
        return Quaternion.LookRotation(toPlayer.sqrMagnitude < MinDirectionSqrMagnitude ? -direction : toPlayer);
    }

    private void CacheDetailHeights(Terrain[] terrains)
    {
        _detailHeights.Clear();
        foreach (Terrain terrain in terrains)
        {
            DetailPrototype[] prototypes = terrain.terrainData != null ? terrain.terrainData.detailPrototypes : Array.Empty<DetailPrototype>();
            float[] heights = new float[prototypes.Length];
            for (int i = 0; i < prototypes.Length; i++)
            {
                heights[i] = prototypes[i].maxHeight;
            }

            _detailHeights.Add(heights);
        }
    }

    // 무대 뒤쪽까지 닿을 수 있는 거리 안의 지형 나무 위치만 모은다. 후보마다 전체 나무를 다시 훑지 않기 위해서다.
    private void CacheTreePoints(Terrain[] terrains, Vector3 playerPosition)
    {
        _treePoints.Clear();
        float range = _stageDistance + DetailSampleBehind + DetailSampleHalfWidth;
        float sqrRange = range * range;
        foreach (Terrain terrain in terrains)
        {
            TerrainData data = terrain.terrainData;
            if (data == null)
                continue;

            Vector3 terrainOrigin = terrain.GetPosition();
            Vector3 size = data.size;
            foreach (TreeInstance tree in data.treeInstances)
            {
                Vector3 world = terrainOrigin + Vector3.Scale(tree.position, size);
                Vector3 flat = world - playerPosition;
                flat.y = 0f;
                if (flat.sqrMagnitude <= sqrRange)
                {
                    _treePoints.Add(world);
                }
            }
        }
    }

    // 무대 뒤쪽부터 플레이어까지, 연출 카메라들이 놓이는 폭 안의 풀·덤불 양 (지형 디테일 + 지형 나무 개수)
    private float MeasureDetail(Terrain[] terrains, Vector3 origin, Vector3 playerPosition)
    {
        Vector3 toPlayer = playerPosition - origin;
        toPlayer.y = 0f;
        float length = toPlayer.magnitude;
        if (terrains.Length == 0 || length * length < MinDirectionSqrMagnitude)
            return 0f;

        Vector3 forward = toPlayer / length;
        var right = Vector3.Cross(Vector3.up, forward);
        float total = CountTreesInCorridor(origin - forward * DetailSampleBehind, playerPosition);
        for (float distance = -DetailSampleBehind; distance <= length; distance += DetailSampleStep)
        {
            Vector3 center = origin + forward * distance;
            for (int side = -1; side <= 1; side++)
            {
                total += SampleDetail(terrains, center + right * (side * DetailSampleHalfWidth));
            }
        }

        return total;
    }

    // start → end 선분에서 수평으로 DetailSampleHalfWidth 안에 있는 지형 나무 수
    private int CountTreesInCorridor(Vector3 start, Vector3 end)
    {
        start.y = 0f;
        end.y = 0f;
        int count = 0;
        foreach (Vector3 point in _treePoints)
        {
            Vector3 flat = point;
            flat.y = 0f;
            if (DistanceToSegment(flat, start, end) <= DetailSampleHalfWidth)
            {
                count++;
            }
        }

        return count;
    }

    // 한 지점의 디테일 양. 디테일 종류마다 (개수 또는 밀도) × 최대 높이를 더한다.
    private float SampleDetail(Terrain[] terrains, Vector3 point)
    {
        for (int t = 0; t < terrains.Length; t++)
        {
            TerrainData data = terrains[t].terrainData;
            if (data == null)
                continue;

            Vector3 local = point - terrains[t].GetPosition();
            float u = local.x / data.size.x;
            float v = local.z / data.size.z;
            if (u < 0f || u >= 1f || v < 0f || v >= 1f)
                continue;

            int x = (int)(u * data.detailWidth);
            int y = (int)(v * data.detailHeight);
            float[] heights = _detailHeights[t];
            float amount = 0f;
            for (int layer = 0; layer < heights.Length; layer++)
            {
                amount += data.GetDetailLayer(x, y, 1, 1, layer)[0, 0] * heights[layer];
            }

            return amount;
        }

        return 0f;
    }

    // 이 방향으로 놓았을 때 카메라 → 무대 시선과 플레이어 사이의 가장 가까운 거리.
    // 시선이 벽에 가리거나, 경사 때문에 카메라 자리의 지면이 카메라 높이에 가까우면(땅에 묻힘) BlockedViewScore.
    // 땅에 묻히는 카메라는 EliteIntroRig가 들어 올리지만, 평평한 자리가 있으면 그쪽이 의도한 구도에 가깝다.
    private float ScoreView(Vector3 origin, Quaternion rotation, Vector3 playerPosition)
    {
        Vector3 stagePoint = origin + Vector3.up * ViewCheckHeight;
        Vector3 playerPoint = playerPosition + Vector3.up * ViewCheckHeight;

        float minDistance = float.MaxValue;
        foreach (Vector3 localPoint in _cameraPoints)
        {
            Vector3 cameraPoint = origin + rotation * localPoint;
            if (Physics.Linecast(stagePoint, cameraPoint, ViewObstacleMask, QueryTriggerInteraction.Ignore))
                return BlockedViewScore;

            if (EliteIntroRig.TryGetGroundHeight(cameraPoint, out float ground) && cameraPoint.y - ground < _minCameraHeight)
                return BlockedViewScore;

            minDistance = Mathf.Min(minDistance, DistanceToSegment(playerPoint, cameraPoint, stagePoint));
        }

        return minDistance;
    }

    private static float DistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
    {
        Vector3 segment = end - start;
        float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / Mathf.Max(segment.sqrMagnitude, MinDirectionSqrMagnitude));
        return Vector3.Distance(point, start + segment * t);
    }

    private TimelineAsset GetTimeline(EliteIntroVariant variant)
    {
        return variant == EliteIntroVariant.Leap ? _leapTimeline : _shortTimeline;
    }

    // 살아 있는 잡몹을 밟힐 대상으로 담는다. 플레이어에게서 가장 먼 잡몹이 주 대상(맨 앞)이다.
    private void CollectVictims(IReadOnlyList<NormalMonster> remainingMobs, Transform player)
    {
        _victims.Clear();

        NormalMonster lead = null;
        float leadSqrDistance = -1f;
        if (remainingMobs != null)
        {
            foreach (NormalMonster mob in remainingMobs)
            {
                if (mob == null || !mob.gameObject.activeInHierarchy || mob.IsDead)
                    continue;

                float sqrDistance = (mob.transform.position - player.position).sqrMagnitude;
                if (sqrDistance > leadSqrDistance)
                {
                    lead = mob;
                    leadSqrDistance = sqrDistance;
                }
            }
        }

        if (lead == null)
        {
            lead = SpawnFallbackVictim(player);
            if (lead == null)
                return;
        }

        _victims.Add(new EliteIntroVictim(lead));

        if (remainingMobs == null)
            return;

        foreach (NormalMonster mob in remainingMobs)
        {
            if (mob == null || mob == lead || !mob.gameObject.activeInHierarchy || mob.IsDead)
                continue;

            _victims.Add(new EliteIntroVictim(mob));
        }
    }

    // 프로토타입: 풀 대신 Instantiate한다. 통합할 때 MonsterPool에서 꺼내도록 바꾼다.
    private NormalMonster SpawnFallbackVictim(Transform player)
    {
        if (_fallbackVictimPrefab == null)
            return null;

        Vector3 forward = player.forward;
        forward.y = 0f;
        Vector3 position = player.position + forward.normalized * _stageDistance;
        if (NavMesh.SamplePosition(position, out NavMeshHit hit, NavMeshSampleRadius, NavMesh.AllAreas))
        {
            position = hit.position;
        }

        return Instantiate(_fallbackVictimPrefab, position, Quaternion.LookRotation(-forward));
    }

    private static CinemachineBrain FindBrain()
    {
        Camera mainCamera = Camera.main;
        return mainCamera != null ? mainCamera.GetComponent<CinemachineBrain>() : null;
    }

    // 프로토타입: 플레이어 코드는 고치지 않고 액션 맵을 통째로 끈다. 플레이어 담당과 입력 잠금 API를 맞추면 그쪽으로 바꾼다.
    private void SetPlayerInputEnabled(bool isEnabled)
    {
        if (_playerActions == null)
            return;

        if (isEnabled)
        {
            _playerActions.Enable();
        }
        else
        {
            _playerActions.Disable();
        }
    }

    private void HandleRoarStarted()
    {
        RoarStarted?.Invoke(_currentElite);
    }

    private void HandleRigFinished()
    {
        if (_currentRig != null)
        {
            _currentRig.RoarStarted -= HandleRoarStarted;
            _currentRig.Finished -= HandleRigFinished;
        }

        EliteRig elite = _currentElite;
        _currentRig = null;
        _currentElite = null;
        _playerTurn = null;
        _victims.Clear();

        SetPlayerInputEnabled(true);
        Finished?.Invoke(elite);
    }
}
