using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 보스가 쓰러져 누운 뒤 몸이 바닥에 닿도록 내려놓는다 (원래 사망 동작 · 사망 연출의 처형 · 1페이즈 가짜 사망 모두). 보스 루트(Animator 가 있는 오브젝트)에 붙인다.
// 1페이즈 가짜 사망은 일어날 때 BossController 가 ReleaseFakeDeath 를 불러 루트를 되돌린다.
// 루트(발밑)만 바닥 높이에 맞추면, 누운 몸이 루트 밖으로 길게 뻗어 몸 두께 · 경사 때문에 떠 보이고 그림자가 몸에서 떨어진다.
// 사망(Defeated) 뒤 몸이 거의 멈추면 한 번:
//  1. 몸 메시(천 시뮬레이션 망토 · 천은 빼고)의 꼭짓점마다 바로 아래 바닥까지의 높이를 잰다
//  2. 바닥을 작은 칸으로 나눠 칸마다 가장 낮은 몸 점(몸 밑면)을 고르고, 그중 바닥 쪽 점(아래쪽 껍질)만 남긴다
//     (다리는 바닥에 닿고 몸통 · 팔은 떠 있는 자세라면, 떠 있는 점을 빼야 몸을 얼마나 눕힐지 바르게 나온다)
//  3. 아래쪽 껍질의 높이가 한쪽으로 기울어 있으면 그만큼 루트를 눕혀 몸을 바닥과 나란히 두고, 가장 낮은 점이 바닥에 닿게 내린다
//     몸 일부가 바닥에 묻혀 있어도 몸 전체를 들어 올리면 다시 떠 보이므로, 들어 올리는 것은 조금만 한다
// 그 동안 BossMove 의 바닥 따라가기를 멈춘다 (루트를 다시 발밑 바닥 높이로 되돌리지 않게)
[RequireComponent(typeof(Animator))]
public class BossCorpseGrounding : MonoBehaviour
{
    /// <summary>
    /// 바닥으로 보는 레이어 (BossMove · BossFootGrounding 과 같다)
    /// </summary>
    private static readonly int GroundLayerMask = (1 << Layers.Ground) | (1 << Layers.Environment) | 1;

    /// <summary>
    /// 밑면 기울기를 구하는 데 필요한 최소 칸 수 (면을 정하려면 세 점 이상)
    /// </summary>
    private const int MinCellsForTilt = 3;

    /// <summary>
    /// 아래쪽 껍질을 고르며 평면을 다시 맞추는 최대 횟수
    /// </summary>
    private const int EnvelopeIterations = 6;

    /// <summary>
    /// 이보다 작은 행렬식이면 점들이 한 줄로 늘어서 면을 정할 수 없다고 본다
    /// </summary>
    private const double SingularDeterminant = 1e-9;

    [Header("골반이 바닥에서 이 높이보다 낮아야 누웠다고 본다 (m)")]
    [SerializeField, Min(0f)] private float _lyingHipsHeight = 0.6f;

    [Header("골반이 이 속도보다 느리게 움직이면 멈췄다고 본다 (m/s)")]
    [SerializeField, Min(0f)] private float _settledSpeed = 0.05f;

    [Header("멈춘 상태가 이만큼 이어지면 내려놓는다 (초)")]
    [SerializeField, Min(0f)] private float _settleDuration = 0.4f;

    [Header("사망 뒤 이 시간이 지나도 멈추지 않으면 그대로 둔다 (초)")]
    [SerializeField, Min(0f)] private float _maxWaitDuration = 30f;

    [Header("몸 밑면을 고를 때 바닥을 나누는 칸 크기 (m)")]
    [SerializeField, Min(0.05f)] private float _cellSize = 0.25f;

    [Header("맞춘 평면보다 이 높이 안쪽에 있는 밑면 점만 바닥에 닿을 점(아래쪽 껍질)으로 남긴다 (m)")]
    [SerializeField, Min(0f)] private float _envelopeTolerance = 0.03f;

    [Header("몸 일부가 바닥에 묻혀 있을 때 몸을 들어 올리는 최대 높이 (m)")]
    [SerializeField, Min(0f)] private float _maxLift = 0.02f;

    [Header("몸을 바닥 기울기에 맞춰 눕히는 최대 각도 (도)")]
    [SerializeField, Range(0f, 45f)] private float _maxTiltAngle = 20f;

    [Header("한 번에 옮기는 최대 거리 (m). 바닥을 잘못 찾았을 때 크게 튀지 않게")]
    [SerializeField, Min(0f)] private float _maxMoveDistance = 0.5f;

    [Header("몸과 바닥 사이에 남겨 둘 틈 (m)")]
    [SerializeField] private float _contactOffset = 0.01f;

    [Header("내려놓는 시간 (초)")]
    [SerializeField, Min(0f)] private float _blendDuration = 0.25f;

    [Header("메시 꼭짓점을 몇 개마다 하나씩 볼지 (클수록 빠르고 덜 정확하다)")]
    [SerializeField, Min(1)] private int _vertexStride = 8;

    [Header("몸 점 위 · 아래로 바닥을 찾는 거리 (m)")]
    [SerializeField, Min(0f)] private float _groundCheckUp = 1.5f;

    [SerializeField, Min(0f)] private float _groundCheckDown = 3f;

    [Header("1페이즈 가짜 사망 : 사망 동작(Death) 중 앞으로 엎어지는 구간 (진행도 0~1). 이 동안 누울 자리 바닥에 맞춰 몸을 기울이고 내린다")]
    [SerializeField, Range(0f, 1f)] private float _fakeDeathTiltStart = 0.75f;

    [SerializeField, Range(0f, 1f)] private float _fakeDeathTiltEnd = 0.88f;

    [Tooltip("다 누웠을 때 몸이 바닥에 닿는 자리 (루트 기준 x = 오른쪽, y = 앞, m). 사망 동작 마지막 자세의 엉덩이 · 가슴 · 머리 · 두 손 · 두 발 · 두 무릎")]
    [SerializeField]
    private Vector2[] _fakeDeathContactPoints =
    {
        new Vector2(-0.67f, 0.64f), new Vector2(-0.77f, 0.68f), new Vector2(-1.29f, 0.8f),
        new Vector2(-1.52f, 0.18f), new Vector2(-0.66f, 1.34f), new Vector2(-0.42f, -0.16f),
        new Vector2(0.21f, 0.44f), new Vector2(-0.72f, 0.13f), new Vector2(-0.19f, 0.57f),
    };

    [Tooltip("누울 자리 바닥이 고르지 않을 때 몸 일부가 바닥에 묻히는 것을 이만큼까지 둔다 (m). 넘으면 몸을 그만큼 올린다")]
    [SerializeField, Min(0f)] private float _fakeDeathMaxSink = 0.03f;

    /// <summary>
    /// 1페이즈 가짜 사망에서 재생되는 사망 동작 상태 (BossController 의 Die 트리거로 들어간다)
    /// </summary>
    private static readonly int DeathStateHash = Animator.StringToHash("Death");

    private readonly List<Vector3> _vertices = new List<Vector3>();
    private Animator _animator;
    private BossHealth _bossHealth;
    private BossMove _bossMove;
    private SkinnedMeshRenderer[] _bodyRenderers;
    private Mesh _bakedMesh;
    private Coroutine _groundRoutine;

    // 1페이즈 가짜 사망으로 내려놓았을 때 : 일어날 때 되돌릴 원래 루트 자리 · 방향
    private bool _isFakeDeathGrounded;
    private Vector3 _fakeDeathRootPosition;
    private Quaternion _fakeDeathRootRotation;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _bossHealth = GetComponent<BossHealth>();
        _bossMove = GetComponent<BossMove>();
        _bodyRenderers = FindBodyRenderers();
    }

    private void OnEnable()
    {
        if (_bossHealth != null)
        {
            _bossHealth.Defeated += HandleDefeated;
            _bossHealth.Phase1Defeated += HandlePhase1Defeated;
        }
    }

    private void OnDisable()
    {
        if (_bossHealth != null)
        {
            _bossHealth.Defeated -= HandleDefeated;
            _bossHealth.Phase1Defeated -= HandlePhase1Defeated;
        }

        if (_groundRoutine != null)
        {
            StopCoroutine(_groundRoutine);
            _groundRoutine = null;
        }
    }

    // 1페이즈 가짜 사망 : 앞으로 엎어지는 동안 누울 자리 바닥 기울기에 맞춰 몸을 함께 기울여 내려놓는다 (다 누운 뒤에는 움직이지 않는다).
    // 일어날 때 ReleaseFakeDeath 로 되돌린다
    private void HandlePhase1Defeated()
    {
        if (_groundRoutine != null)
            StopCoroutine(_groundRoutine);

        _fakeDeathRootPosition = transform.position;
        _fakeDeathRootRotation = transform.rotation;
        _isFakeDeathGrounded = true;
        _groundRoutine = StartCoroutine(TiltWhileFalling());
    }

    // 사망 동작이 엎어지기 시작하면 다 누웠을 때 몸이 닿을 자리의 바닥 기울기를 미리 재고, 엎어지는 동안 그만큼 루트를 기울이고 내린다
    private IEnumerator TiltWhileFalling()
    {
        float waited = 0f;

        while (!IsDeathProgressReached(_fakeDeathTiltStart))
        {
            yield return null;
            waited += Time.deltaTime;

            if (waited > _maxWaitDuration)
            {
                _groundRoutine = null;
                yield break;
            }
        }

        if (!TryGetFakeDeathPose(out Vector3 targetPosition, out Quaternion targetRotation))
        {
            _groundRoutine = null;
            yield break;
        }

        if (_bossMove != null)
            _bossMove.SetGroundFollowSuspended(true);

        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        float blend = 0f;

        // 엎어지는 구간의 진행도에 맞춰 섞는다. 사망 동작을 벗어나면 (끊기면) 그 자리에서 멈춘다
        while (blend < 1f && IsInDeathState(out float progress))
        {
            blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_fakeDeathTiltStart, _fakeDeathTiltEnd, progress));
            transform.SetPositionAndRotation(Vector3.Lerp(startPosition, targetPosition, blend), Quaternion.Slerp(startRotation, targetRotation, blend));
            yield return null;
        }

        _groundRoutine = null;
    }

    private bool IsDeathProgressReached(float progress)
    {
        return IsInDeathState(out float current) && current >= progress;
    }

    private bool IsInDeathState(out float progress)
    {
        AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
        progress = state.normalizedTime;
        return state.shortNameHash == DeathStateHash;
    }

    // 다 누웠을 때 몸이 닿을 자리들의 바닥 높이로 바닥 면을 맞춰, 루트를 그 면에 놓는 자리 · 방향을 구한다.
    // 몸 일부가 정해 둔 깊이보다 깊이 묻히지 않게 그만큼 올린다
    private bool TryGetFakeDeathPose(out Vector3 position, out Quaternion rotation)
    {
        position = transform.position;
        rotation = transform.rotation;

        Vector3 pivot = transform.position;
        var points = new List<UndersidePoint>(_fakeDeathContactPoints.Length);

        foreach (Vector2 contact in _fakeDeathContactPoints)
        {
            Vector3 world = transform.TransformPoint(new Vector3(contact.x, 0f, contact.y));
            world.y = pivot.y;

            if (TryGetGroundHeight(world, out float groundY))
                points.Add(new UndersidePoint(world, groundY));
        }

        if (!TryFitGapPlane(points, pivot, out _, out float slopeX, out float slopeZ)) return false;

        Quaternion tilt = GetTilt(slopeX, slopeZ);
        float gapSum = 0f;
        float lowestGap = float.MaxValue;

        foreach (UndersidePoint point in points)
        {
            float gap = (pivot + tilt * (point.Position - pivot)).y - point.GroundY;
            gapSum += gap;
            lowestGap = Mathf.Min(lowestGap, gap);
        }

        // 평균적으로 바닥에 닿게 내리되, 가장 깊이 묻히는 자리도 정해 둔 깊이까지만 묻히게 한다
        float lift = Mathf.Max(-gapSum / points.Count, -_fakeDeathMaxSink - lowestGap);
        lift = Mathf.Clamp(lift, -_maxMoveDistance, _maxMoveDistance);

        position = pivot + Vector3.up * lift;
        rotation = tilt * transform.rotation;
        return true;
    }

    // 가짜 사망에서 일어날 때 부른다 (BossController). 내려놓은 루트를 원래 자리 · 방향으로 되돌리고 바닥 따라가기를 다시 켠다
    public void ReleaseFakeDeath()
    {
        if (!_isFakeDeathGrounded) return;

        _isFakeDeathGrounded = false;

        if (_groundRoutine != null)
        {
            StopCoroutine(_groundRoutine);
            _groundRoutine = null;
        }

        transform.SetPositionAndRotation(_fakeDeathRootPosition, _fakeDeathRootRotation);

        if (_bossMove != null)
            _bossMove.SetGroundFollowSuspended(false);
    }

    private void OnDestroy()
    {
        if (_bakedMesh != null)
            Destroy(_bakedMesh);
    }

    private void HandleDefeated()
    {
        if (_groundRoutine != null)
            StopCoroutine(_groundRoutine);

        _groundRoutine = StartCoroutine(GroundWhenSettled());
    }

    // 누운 몸이 멈출 때까지 기다렸다가 바닥에 내려놓는다
    private IEnumerator GroundWhenSettled()
    {
        Transform hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
        if (hips == null)
        {
            _groundRoutine = null;
            yield break;
        }

        Vector3 lastHips = hips.position;
        float settledTime = 0f;
        float waited = 0f;
        while (settledTime < _settleDuration)
        {
            yield return null;
            waited += Time.deltaTime;
            if (waited > _maxWaitDuration)
            {
                _groundRoutine = null;
                yield break;
            }

            float speed = Vector3.Distance(hips.position, lastHips) / Mathf.Max(Time.deltaTime, Mathf.Epsilon);
            lastHips = hips.position;
            bool isLying = TryGetGroundHeight(hips.position, out float hipsGroundY)
                           && hips.position.y - hipsGroundY < _lyingHipsHeight;
            settledTime = (isLying && speed < _settledSpeed) ? settledTime + Time.deltaTime : 0f;
        }

        if (_bossMove != null)
            _bossMove.SetGroundFollowSuspended(true);

        if (TryGetCorpsePose(out Vector3 targetPosition, out Quaternion targetRotation))
            yield return BlendTo(targetPosition, targetRotation);

        _groundRoutine = null;
    }

    // 몸 밑면이 바닥과 나란히 놓이고 바닥에 닿는 루트 자리 · 방향을 구한다
    private bool TryGetCorpsePose(out Vector3 position, out Quaternion rotation)
    {
        position = transform.position;
        rotation = transform.rotation;

        if (!CollectBodyVertices()) return false;

        List<UndersidePoint> underside = FindUnderside();
        if (underside.Count == 0) return false;

        Vector3 pivot = transform.position;
        List<UndersidePoint> support = FindSupport(underside, pivot, out float slopeX, out float slopeZ);
        Quaternion tilt = GetTilt(slopeX, slopeZ);

        // 눕힌 뒤 바닥에 닿을 밑면 점들 중 가장 낮은 점을 바닥에 맞춘다
        // (바닥 높이는 눕히기 전 자리에서 잰 값을 쓴다. 조금 눕히면 수평 위치는 거의 그대로다)
        float lowestGap = float.MaxValue;
        foreach (UndersidePoint point in support)
        {
            Vector3 tilted = pivot + tilt * (point.Position - pivot);
            lowestGap = Mathf.Min(lowestGap, tilted.y - point.GroundY);
        }

        // 몸 일부가 바닥에 묻혀 있어도 몸 전체를 들어 올리면 다시 떠 보이므로, 올리는 것은 조금만 한다
        float lift = Mathf.Clamp(_contactOffset - lowestGap, -_maxMoveDistance, _maxLift);
        position = pivot + Vector3.up * lift;
        rotation = tilt * transform.rotation;
        return true;
    }

    // 몸 밑면 점 하나 (몸 점 자리와 그 바로 아래 바닥 높이)
    private readonly struct UndersidePoint
    {
        public readonly Vector3 Position;
        public readonly float GroundY;

        public UndersidePoint(Vector3 position, float groundY)
        {
            Position = position;
            GroundY = groundY;
        }

        public float Gap => Position.y - GroundY;
    }

    // 바닥을 칸으로 나눠 칸마다 바닥에서 가장 가까운 몸 점을 고른다 (몸 밑면)
    private List<UndersidePoint> FindUnderside()
    {
        var lowestByCell = new Dictionary<Vector2Int, UndersidePoint>();
        foreach (Vector3 vertex in _vertices)
        {
            if (!TryGetGroundHeight(vertex, out float groundY)) continue;

            var cell = new Vector2Int(Mathf.FloorToInt(vertex.x / _cellSize), Mathf.FloorToInt(vertex.z / _cellSize));
            var point = new UndersidePoint(vertex, groundY);
            if (!lowestByCell.TryGetValue(cell, out UndersidePoint current) || point.Gap < current.Gap)
                lowestByCell[cell] = point;
        }

        return new List<UndersidePoint>(lowestByCell.Values);
    }

    // 바닥에 닿을 밑면(아래쪽 껍질)을 고른다.
    // 밑면이 떠 있는 높이를 평면(높이 = a + b·x + c·z)으로 맞춘 뒤 그 평면보다 많이 위에 있는 점(떠 있는 팔 · 몸통 위쪽 등)을 빼고 다시 맞추기를 되풀이하면,
    // 바닥 쪽 점들만 남아 그 기울기가 몸을 눕혀야 할 기울기가 된다
    private List<UndersidePoint> FindSupport(List<UndersidePoint> underside, Vector3 pivot, out float slopeX, out float slopeZ)
    {
        slopeX = 0f;
        slopeZ = 0f;
        List<UndersidePoint> support = underside;
        for (int iteration = 0; iteration < EnvelopeIterations; iteration++)
        {
            if (!TryFitGapPlane(support, pivot, out float offset, out float fitX, out float fitZ)) break;

            slopeX = fitX;
            slopeZ = fitZ;
            var lower = new List<UndersidePoint>(support.Count);
            foreach (UndersidePoint point in support)
            {
                float planeGap = offset + fitX * (point.Position.x - pivot.x) + fitZ * (point.Position.z - pivot.z);
                if (point.Gap - planeGap <= _envelopeTolerance)
                    lower.Add(point);
            }

            if (lower.Count < MinCellsForTilt || lower.Count == support.Count) break;

            support = lower;
        }

        return support;
    }

    // 떠 있는 높이 = a + b·x + c·z 를 최소제곱으로 맞춘다 (x · z 는 루트 기준). 점이 모자라거나 한 줄로 늘어서 면을 정할 수 없으면 false
    private static bool TryFitGapPlane(List<UndersidePoint> points, Vector3 pivot, out float a, out float b, out float c)
    {
        a = b = c = 0f;
        if (points.Count < MinCellsForTilt) return false;

        double sxx = 0, sxz = 0, szz = 0, sx = 0, sz = 0, sg = 0, sxg = 0, szg = 0;
        int n = points.Count;
        foreach (UndersidePoint point in points)
        {
            double x = point.Position.x - pivot.x;
            double z = point.Position.z - pivot.z;
            double g = point.Gap;
            sxx += x * x; sxz += x * z; szz += z * z;
            sx += x; sz += z; sg += g;
            sxg += x * g; szg += z * g;
        }

        // [n sx sz; sx sxx sxz; sz sxz szz] · [a b c] = [sg sxg szg] 를 크라메르 공식으로 푼다
        double det = n * (sxx * szz - sxz * sxz) - sx * (sx * szz - sxz * sz) + sz * (sx * sxz - sxx * sz);
        if (System.Math.Abs(det) < SingularDeterminant) return false;

        double detA = sg * (sxx * szz - sxz * sxz) - sx * (sxg * szz - sxz * szg) + sz * (sxg * sxz - sxx * szg);
        double detB = n * (sxg * szz - sxz * szg) - sg * (sx * szz - sxz * sz) + sz * (sx * szg - sxg * sz);
        double detC = n * (sxx * szg - sxg * sxz) - sx * (sx * szg - sxg * sz) + sg * (sx * sxz - sxx * sz);
        a = (float)(detA / det);
        b = (float)(detB / det);
        c = (float)(detC / det);
        return true;
    }

    // 떠 있는 높이의 기울기 면을 수평으로 돌리는 회전 (밑면이 바닥과 나란해진다). 너무 가파르면 일부만 돌린다
    private Quaternion GetTilt(float slopeX, float slopeZ)
    {
        Vector3 gapPlaneNormal = new Vector3(-slopeX, 1f, -slopeZ).normalized;
        var tilt = Quaternion.FromToRotation(gapPlaneNormal, Vector3.up);
        float angle = Quaternion.Angle(Quaternion.identity, tilt);
        return (angle > _maxTiltAngle) ? Quaternion.Slerp(Quaternion.identity, tilt, _maxTiltAngle / angle) : tilt;
    }

    // 천 시뮬레이션을 하지 않는 몸 메시들의 지금 자세 꼭짓점(월드 좌표)을 모은다
    private bool CollectBodyVertices()
    {
        if (_bakedMesh == null)
            _bakedMesh = new Mesh();

        var worldVertices = new List<Vector3>();
        foreach (SkinnedMeshRenderer bodyRenderer in _bodyRenderers)
        {
            if (bodyRenderer == null || !bodyRenderer.enabled || !bodyRenderer.gameObject.activeInHierarchy) continue;

            bodyRenderer.BakeMesh(_bakedMesh, true);
            _bakedMesh.GetVertices(_vertices);
            Transform rendererTransform = bodyRenderer.transform;
            var toWorld = Matrix4x4.TRS(rendererTransform.position, rendererTransform.rotation, Vector3.one);
            for (int i = 0; i < _vertices.Count; i += _vertexStride)
                worldVertices.Add(toWorld.MultiplyPoint3x4(_vertices[i]));
        }

        _vertices.Clear();
        _vertices.AddRange(worldVertices);
        return _vertices.Count > 0;
    }

    // 루트를 지금 자리에서 목표 자리 · 방향으로 부드럽게 옮긴다
    private IEnumerator BlendTo(Vector3 targetPosition, Quaternion targetRotation)
    {
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        float elapsed = 0f;
        while (elapsed < _blendDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _blendDuration));
            transform.SetPositionAndRotation(Vector3.Lerp(startPosition, targetPosition, t), Quaternion.Slerp(startRotation, targetRotation, t));
            yield return null;
        }

        transform.SetPositionAndRotation(targetPosition, targetRotation);
    }

    // 천 시뮬레이션(Cloth) 메시는 땅에 늘어져 바닥 아래로 내려가기도 하므로 뺀다
    private SkinnedMeshRenderer[] FindBodyRenderers()
    {
        var bodyRenderers = new List<SkinnedMeshRenderer>();
        foreach (SkinnedMeshRenderer skinnedRenderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skinnedRenderer.GetComponent<Cloth>() == null)
                bodyRenderers.Add(skinnedRenderer);
        }

        return bodyRenderers.ToArray();
    }

    // position 바로 아래 바닥 높이. 바닥이 없으면 false
    private bool TryGetGroundHeight(Vector3 position, out float groundY)
    {
        Vector3 origin = position + Vector3.up * _groundCheckUp;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, _groundCheckUp + _groundCheckDown, GroundLayerMask,
                QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
            return true;
        }

        groundY = position.y;
        return false;
    }
}
