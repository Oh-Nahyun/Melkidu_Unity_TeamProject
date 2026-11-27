using System.Collections.Generic;
using UnityEngine;

// 쌍검 스킬 연출: 분신, 돌진, 타격.
// 스킬 자세에 들어간 순간 플레이어 메시를 스냅샷(BakeMesh)으로 떠서 분신 자리마다 검은 실루엣 분신을 세운다.
// 플레이어가 분신 자리에 도착하면 그 분신은 몸 모양의 검붉은 연기로 풀어지며 불씨를 남기고 사라진다.
// 돌진할 때마다 출발점에 잔상·연기를 남기고 경로에 속도선을 긋고, 적을 벨 때 직선 슬래시·금속 불꽃과 핏빛 파편을 터뜨린다
public class PlayerDualBladeSkillVfx : MonoBehaviour
{
    [Header("분신")]
    [SerializeField] private Transform _modelRoot;     // 스냅샷을 뜰 플레이어 모델 (Animator가 붙은 오브젝트)
    [SerializeField] private Material _cloneMaterial;  // 검은 실루엣 + 진홍 가장자리 (PlayerShadowClone 셰이더)
    [SerializeField] private int _maxClones = 5;
    [SerializeField] private float _cloneAppearTime = 0.2f;   // 녹아 있던 모습에서 드러나는 시간
    [SerializeField] private float _cloneDissolveTime = 0.35f; // 플레이어가 닿은 뒤 녹아 사라지는 시간

    [Header("분신 파티클")]
    [SerializeField] private ParticleSystem _summonPrefab; // 분신 발밑의 진홍 빛과 연기
    [SerializeField] private ParticleSystem _burnPrefab;   // 분신이 녹을 때 흩날리는 불씨

    // 분신이 녹을 때 몸 모양대로 맺혔다가 풀어지는 검붉은 연기. 한 번 만들어 두고, 분신 몸 표면 위치마다 직접 뿜는다
    [SerializeField] private ParticleSystem _cloneSmokePrefab;
    [SerializeField] private int _cloneSmokeCount = 450; // 분신 하나가 녹을 때 뿜는 연기 입자 수

    [Header("돌진")]
    [SerializeField] private ParticleSystem _dashStartPrefab; // 출발점의 검은 연기
    [SerializeField] private ParticleSystem _dashLinePrefab;  // 경로를 따라 그어지는 속도선 (Box 모양 길이를 돌진 거리에 맞춘다)
    [SerializeField] private int _maxAfterimages = 4;
    [SerializeField] private float _afterimageFadeTime = 0.3f; // 출발점에 남는 잔상이 녹아 사라지는 시간

    [Header("타격")]
    [SerializeField] private ParticleSystem _hitPrefab;        // 섬광과 핏빛 파편
    [SerializeField] private float _finishScale = 1.8f; // 일괄 절단 때 타격 연출을 키우는 배율

    // 맞은 적 위의 피격 슬래시와 금속 불꽃. 돌진 방향을 화면에 투영한 각도를 기준으로 메인 피격 슬래시 두 줄을 X자로 엇갈려 긋는다
    [SerializeField] private ParticleSystem _hitSlashVfx;
    [SerializeField] private Vector2 _hitSlashCrossAngleRange = new Vector2(20f, 50f); // X자의 두 줄이 기준 각도에서 벌어지는 각도 범위. 줄마다 따로 뽑아 비대칭 X가 된다 (도)
    [SerializeField] private float _hitSlashBaseJitter = 15f;     // X자 전체를 돌리는 무작위 범위 (도)
    [SerializeField] private Vector2 _hitSlashLengthRange = new Vector2(0.85f, 1.15f); // 줄마다 길이 배율
    [SerializeField] private float _hitSlashSecondDelay = 0.06f;  // 두 번째 줄이 첫 줄보다 늦게 그어지는 시간 (초)
    [SerializeField] private float _hitSlashCameraOffset = 0.7f; // 맞은 적의 몸에 가려지지 않게 카메라 쪽으로 당겨 그리는 거리

    // 메인 피격 슬래시(끝이 가는 직선)의 틀 안을 작은 피격 슬래시 여러 개로 채운다. 위치·길이·굵기·각도만 조금씩 어긋난다.
    // 색은 셰이더가 픽셀마다 메인 기준 위치로 정한다: 가운데 흰빛 구간 → 몸통 붉은색 → 양 끝 검붉은색 (색 값은 M_DualSkill_HitSlash)
    [Header("피격 슬래시 구성")]
    [SerializeField] private float _hitSlashLength = 4.6f;     // 메인 피격 슬래시 전체 길이
    [SerializeField] private float _hitSlashThickness = 0.14f; // 메인 피격 슬래시 가운데 굵기 (작은 슬래시들이 퍼지는 폭)
    [SerializeField] private int _hitSlashStrandCount = 12;    // 메인을 채우는 작은 피격 슬래시 수
    [SerializeField] private Vector2 _hitSlashStrandLengthRange = new Vector2(0.3f, 0.65f);    // 작은 슬래시 길이 (메인 길이 대비)
    [SerializeField] private Vector2 _hitSlashStrandThicknessRange = new Vector2(0.3f, 0.6f);  // 작은 슬래시 굵기 (그 위치의 메인 굵기 대비)
    [SerializeField] private float _hitSlashStrandAngleJitter = 2.5f; // 작은 슬래시가 메인 각도에서 벗어나는 범위 (도)
    [SerializeField] private Vector2 _hitSlashStrandLifetimeRange = new Vector2(0.24f, 0.34f);
    [SerializeField] private float _hitSlashSpreadSpeed = 1.2f; // 작은 슬래시가 메인 바깥쪽으로 뻗어 나가는 속도 배율 (끝 쪽일수록 빠르다)
    [SerializeField] private Vector2 _hitSlashHighlightRange = new Vector2(0.06f, 0.11f); // 가운데 흰빛 구간이 메인 전체 길이에서 차지하는 비율 (슬래시마다 무작위)
    [SerializeField] private Vector2 _hitSlashEndRange = new Vector2(0.22f, 0.3f);        // 양 끝 검붉은 구간이 한쪽 끝에서 차지하는 비율 (메인 전체 길이 대비)
    [SerializeField] private float _hitSlashEdgeDarken = 0.2f;  // 메인 굵기 방향 가장자리에 놓인 작은 슬래시일수록 어두워지는 정도

    // 상수
    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

    // 작은 피격 슬래시 판의 굵기 = 보이는 선 굵기 × 이 값. PlayerHitSlash 셰이더의 심지 폭(_CoreWidth 0.35)의 역수에 맞춘다
    private const float StrandQuadThicknessScale = 2.8f;

    // 시간차를 두고 그을 두 번째 메인 피격 슬래시
    private readonly struct PendingHitSlash
    {
        public readonly Vector3 Position;
        public readonly float Angle;
        public readonly float Scale;
        public readonly float DueTime;

        public PendingHitSlash(Vector3 position, float angle, float scale, float dueTime)
        {
            Position = position;
            Angle = angle;
            Scale = scale;
            DueTime = dueTime;
        }
    }

    // 분신 하나: 메시 조각들과 녹는 정도
    private sealed class Clone
    {
        public GameObject Root;
        public MeshRenderer[] Renderers;
        public Mesh[] BakedMeshes;
        public float Dissolve;
        public float TargetDissolve;
        public float Speed;
    }

    // 스냅샷 원본
    private SkinnedMeshRenderer[] _skinnedSources;
    private MeshRenderer[] _meshSources;

    private readonly List<Clone> _clones = new List<Clone>();
    private readonly List<Clone> _afterimages = new List<Clone>();
    private readonly List<Vector3> _smokeVertices = new List<Vector3>();
    private readonly List<PendingHitSlash> _pendingHitSlashes = new List<PendingHitSlash>();
    private readonly List<Vector4> _strandCustomData = new List<Vector4>(); // 작은 슬래시마다 셰이더에 넘기는 메인 기준 위치·색 구간
    private readonly List<Vector4> _strandAcrossData = new List<Vector4>(); // 작은 슬래시마다 셰이더에 넘기는 메인 굵기 방향 위치·판 굵기
    private int _nextAfterimage;
    private MaterialPropertyBlock _propertyBlock;
    private ParticleSystem _cloneSmoke;

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();

        if (_modelRoot == null) return;

        _skinnedSources = _modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        _meshSources = _modelRoot.GetComponentsInChildren<MeshRenderer>(true);
    }

    private void OnDestroy()
    {
        DestroyClones(_clones);
        DestroyClones(_afterimages);

        if (_cloneSmoke != null) Destroy(_cloneSmoke.gameObject);
    }

    private static void DestroyClones(List<Clone> clones)
    {
        foreach (Clone clone in clones)
        {
            foreach (Mesh mesh in clone.BakedMeshes)
            {
                if (mesh != null) Destroy(mesh);
            }

            if (clone.Root != null) Destroy(clone.Root);
        }
    }

    // 분신·잔상이 나타나고 사라지는 정도를 시간에 맞춰 움직이고, 시간차를 둔 피격 슬래시를 때가 되면 긋는다
    private void Update()
    {
        UpdateDissolve(_clones);
        UpdateDissolve(_afterimages);
        SpawnDueHitSlashes();
    }

    private void UpdateDissolve(List<Clone> clones)
    {
        foreach (Clone clone in clones)
        {
            if (!clone.Root.activeSelf) continue;

            clone.Dissolve = Mathf.MoveTowards(clone.Dissolve, clone.TargetDissolve, clone.Speed * Time.deltaTime);
            ApplyDissolve(clone);

            if (clone.TargetDissolve >= 1f && clone.Dissolve >= 1f) clone.Root.SetActive(false);
        }
    }

    // 분신 자리마다 지금 자세의 스냅샷을 세운다
    public void SummonClones(IReadOnlyList<Pose> poses)
    {
        if (_modelRoot == null || _cloneMaterial == null) return;

        int count = Mathf.Min(poses.Count, _maxClones);
        for (int i = 0; i < count; i++)
        {
            Clone clone = GetClone(i);
            BakePose(clone);

            clone.Root.transform.SetPositionAndRotation(poses[i].position, poses[i].rotation);
            clone.Root.SetActive(true);
            clone.Dissolve = 1f;
            clone.TargetDissolve = 0f;
            clone.Speed = 1f / Mathf.Max(_cloneAppearTime, Mathf.Epsilon);
            ApplyDissolve(clone);

            if (_summonPrefab != null) Instantiate(_summonPrefab, poses[i].position, poses[i].rotation);
        }

        for (int i = count; i < _clones.Count; i++)
        {
            _clones[i].Root.SetActive(false);
        }
    }

    // 플레이어가 닿은 분신을 녹인다: 몸 모양대로 검붉은 연기가 맺혔다가 풀어지고, 불씨가 흩날린다
    public void BurnClone(int index)
    {
        if (index < 0 || index >= _clones.Count || !_clones[index].Root.activeSelf) return;

        Clone clone = _clones[index];
        clone.TargetDissolve = 1f;
        clone.Speed = 1f / Mathf.Max(_cloneDissolveTime, Mathf.Epsilon);

        EmitBodySmoke(clone);

        if (_burnPrefab != null) Instantiate(_burnPrefab, clone.Root.transform.position, clone.Root.transform.rotation);
    }

    // 분신을 이루는 메시 조각들의 정점 위치에서 연기 입자를 뿜어, 처음엔 분신과 같은 실루엣으로 보이게 한다.
    // 조각마다 크기(경계 상자 크기)에 비례해 입자를 나눈다. 머리카락처럼 정점만 많은 조각에 몰리지 않게 하기 위해서다
    private void EmitBodySmoke(Clone clone)
    {
        if (_cloneSmokePrefab == null || _cloneSmokeCount <= 0) return;

        if (_cloneSmoke == null) _cloneSmoke = Instantiate(_cloneSmokePrefab);

        float totalWeight = 0f;
        foreach (MeshRenderer part in clone.Renderers)
        {
            totalWeight += GetSmokeWeight(part);
        }

        if (totalWeight <= 0f) return;

        var emitParams = new ParticleSystem.EmitParams { applyShapeToPosition = false };

        foreach (MeshRenderer part in clone.Renderers)
        {
            float weight = GetSmokeWeight(part);
            if (weight <= 0f) continue;

            int count = Mathf.RoundToInt(_cloneSmokeCount * weight / totalWeight);
            if (count <= 0) continue;

            part.GetComponent<MeshFilter>().sharedMesh.GetVertices(_smokeVertices);
            if (_smokeVertices.Count == 0) continue;

            Matrix4x4 toWorld = part.transform.localToWorldMatrix;
            for (int i = 0; i < count; i++)
            {
                emitParams.position = toWorld.MultiplyPoint3x4(_smokeVertices[Random.Range(0, _smokeVertices.Count)]);
                _cloneSmoke.Emit(emitParams, 1);
            }
        }
    }

    // 보이는 조각이고 정점을 읽을 수 있으면, 경계 상자 크기의 제곱(대략 겉넓이)을 연기 비중으로 쓴다
    private static float GetSmokeWeight(MeshRenderer part)
    {
        if (!part.gameObject.activeInHierarchy) return 0f;

        Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
        if (mesh == null || !mesh.isReadable) return 0f;

        return part.bounds.size.sqrMagnitude;
    }

    // 돌진 출발: 지금 자세의 잔상과 연기를 남기고, 도착점까지 속도선을 긋는다
    public void PlayDash(Vector3 from, Vector3 to)
    {
        Vector3 offset = to - from;
        offset.y = 0f;
        float length = offset.magnitude;
        Quaternion facing = length > Mathf.Epsilon ? Quaternion.LookRotation(offset) : transform.rotation;

        SpawnAfterimage();

        if (_dashStartPrefab != null) Instantiate(_dashStartPrefab, from, facing);

        if (_dashLinePrefab == null || length <= Mathf.Epsilon) return;

        ParticleSystem line = Instantiate(_dashLinePrefab, (from + to) * 0.5f, facing);
        foreach (ParticleSystem system in line.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.ShapeModule shape = system.shape;
            if (!shape.enabled || shape.shapeType != ParticleSystemShapeType.Box) continue;

            shape.scale = new Vector3(shape.scale.x, shape.scale.y, length);
        }
    }

    // 적을 벨 때: 맞은 지점에서 직선 슬래시·금속 불꽃과 섬광·파편
    public void PlayHit(Vector3 hitPoint, Vector3 dashDirection)
    {
        dashDirection.y = 0f;
        Quaternion facing = dashDirection.sqrMagnitude > Mathf.Epsilon ? Quaternion.LookRotation(dashDirection) : transform.rotation;

        if (_hitPrefab != null) Instantiate(_hitPrefab, hitPoint, facing);
        PlayHitSlash(hitPoint, dashDirection, 1f);
    }

    // 일괄 절단: 벤 적마다 직선 슬래시를 크게 긋고 타격 연출을 크게 한 번 더 터뜨린다
    public void PlayFinish(IReadOnlyList<Vector3> finishPoints)
    {
        foreach (Vector3 point in finishPoints)
        {
            Vector3 toTarget = point - transform.position;
            toTarget.y = 0f;
            Quaternion facing = toTarget.sqrMagnitude > Mathf.Epsilon ? Quaternion.LookRotation(toTarget) : transform.rotation;

            PlayHitSlash(point, toTarget, _finishScale);

            if (_hitPrefab == null) continue;

            Instantiate(_hitPrefab, point, facing);
            ParticleSystem burst = Instantiate(_hitPrefab, point, Quaternion.identity);
            burst.transform.localScale = Vector3.one * _finishScale;
        }
    }

    // 피격 슬래시는 카메라를 향한 판들이라, 회전값이 곧 화면 위 각도다.
    // 돌진 방향을 화면에 투영한 각도를 기준으로 +/- 엇갈린 메인 슬래시 두 줄을 시간차를 두고 그어 X자로 벤 느낌을 낸다.
    // X 전체의 회전, 두 줄 각각의 벌어짐, 줄 길이를 매번 무작위로 정해 같은 모양이 반복되지 않게 한다
    private void PlayHitSlash(Vector3 hitPoint, Vector3 direction, float scale)
    {
        if (_hitSlashVfx == null) return;

        Vector3 position = hitPoint;
        Camera mainCamera = Camera.main;
        if (mainCamera != null) position += (mainCamera.transform.position - hitPoint).normalized * _hitSlashCameraOffset;

        float baseAngle = GetSlashScreenAngle(hitPoint, direction) + Random.Range(-_hitSlashBaseJitter, _hitSlashBaseJitter);
        float firstCross = Random.Range(_hitSlashCrossAngleRange.x, _hitSlashCrossAngleRange.y);
        float secondCross = Random.Range(_hitSlashCrossAngleRange.x, _hitSlashCrossAngleRange.y);
        SpawnHitSlash(position, scale, baseAngle + firstCross);
        _pendingHitSlashes.Add(new PendingHitSlash(position, baseAngle - secondCross, scale, Time.time + _hitSlashSecondDelay));
    }

    private void SpawnDueHitSlashes()
    {
        for (int i = _pendingHitSlashes.Count - 1; i >= 0; i--)
        {
            PendingHitSlash pending = _pendingHitSlashes[i];
            if (Time.time < pending.DueTime) continue;

            _pendingHitSlashes.RemoveAt(i);
            SpawnHitSlash(pending.Position, pending.Scale, pending.Angle);
        }
    }

    // 메인 피격 슬래시 한 줄: 금속 불꽃(자식 파티클 버스트)을 터뜨리고, 메인 틀 안을 작은 피격 슬래시로 채운다
    private void SpawnHitSlash(Vector3 position, float scale, float angle)
    {
        ParticleSystem slash = Instantiate(_hitSlashVfx, position, Quaternion.identity);
        slash.Play(true);
        EmitSlashStrands(slash, position, scale, angle);
    }

    // 작은 피격 슬래시를 메인 길이 방향으로 흩뿌리고(가운데에 더 많이), 그 위치의 메인 굵기 안에서 위아래로 살짝 어긋나게 둔다.
    // 가닥마다 메인 기준 위치·길이와 흰빛·끝 구간 경계(Custom1), 굵기 방향 위치(Custom2)를 넘겨, 셰이더가 픽셀마다 메인 위치의 색을 고르게 한다.
    // 정점 색은 밝기 배율로만 쓴다 (굵기 방향 가장자리에 놓일수록 어둡게). 끝 쪽 가닥일수록 바깥으로 빨리 뻗어 메인이 길어진다
    private void EmitSlashStrands(ParticleSystem slash, Vector3 center, float scale, float angle)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null) return;

        // 파티클 회전(시계 방향 양수)을 화면 각도(반시계 방향 양수)로 되돌려, 화면 위 메인 방향을 월드 방향으로 바꾼다
        float screenRadians = -angle * Mathf.Deg2Rad;
        Transform cameraTransform = mainCamera.transform;
        Vector3 lengthAxis = (cameraTransform.right * Mathf.Cos(screenRadians)) + (cameraTransform.up * Mathf.Sin(screenRadians));
        Vector3 thicknessAxis = (-cameraTransform.right * Mathf.Sin(screenRadians)) + (cameraTransform.up * Mathf.Cos(screenRadians));

        float halfLength = _hitSlashLength * 0.5f * scale * Random.Range(_hitSlashLengthRange.x, _hitSlashLengthRange.y);
        float halfThickness = _hitSlashThickness * 0.5f * scale;

        // 색 구간 경계(메인 절반 길이 기준 |위치|). 흰 구간은 전체 길이의 비율이 곧 가운데에서의 |위치|이고,
        // 끝 구간은 한쪽 끝에서 전체 길이의 비율만큼 들어온 곳이라 1 - 비율 × 2 다
        float highlightEdge = Random.Range(_hitSlashHighlightRange.x, _hitSlashHighlightRange.y);
        float endStart = 1f - (Random.Range(_hitSlashEndRange.x, _hitSlashEndRange.y) * 2f);

        var emitParams = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        _strandCustomData.Clear();
        _strandAcrossData.Clear();

        for (int i = 0; i < _hitSlashStrandCount; i++)
        {
            // 메인 길이 방향 위치(-1~1). 두 난수를 평균해 가운데 쪽에 더 많이 모이게 한다
            float along = (Random.Range(-1f, 1f) + Random.Range(-1f, 1f)) * 0.5f;
            float taper = 1f - (along * along);
            float acrossRatio = Random.Range(-1f, 1f);
            float brightness = 1f - (Mathf.Abs(acrossRatio) * _hitSlashEdgeDarken);

            float strandHalfLengthRatio = Random.Range(_hitSlashStrandLengthRange.x, _hitSlashStrandLengthRange.y);
            float strandThicknessRatio = Random.Range(_hitSlashStrandThicknessRange.x, _hitSlashStrandThicknessRange.y);
            float strandThickness = halfThickness * 2f * taper * strandThicknessRatio;

            emitParams.position = center + (lengthAxis * (along * halfLength)) + (thicknessAxis * (acrossRatio * halfThickness * taper));
            emitParams.velocity = lengthAxis * (along * halfLength * _hitSlashSpreadSpeed);
            emitParams.rotation = angle + Random.Range(-_hitSlashStrandAngleJitter, _hitSlashStrandAngleJitter);
            emitParams.startSize3D = new Vector3(halfLength * 2f * strandHalfLengthRatio, strandThickness * StrandQuadThicknessScale, 1f);
            emitParams.startColor = new Color(brightness, brightness, brightness, 1f);
            emitParams.startLifetime = Random.Range(_hitSlashStrandLifetimeRange.x, _hitSlashStrandLifetimeRange.y);
            slash.Emit(emitParams, 1);

            _strandCustomData.Add(new Vector4(along, strandHalfLengthRatio, highlightEdge, endStart));

            // 굵기 방향 기준은 그 위치의 메인 절반 굵기. 판 절반 굵기 = 가닥 굵기 비율 × 판 배율
            _strandAcrossData.Add(new Vector4(acrossRatio, strandThicknessRatio * StrandQuadThicknessScale, 0f, 0f));
        }

        // 방금 뿜은 가닥들뿐이라 입자 순서가 위에서 넣은 순서와 같다
        slash.SetCustomParticleData(_strandCustomData, ParticleSystemCustomData.Custom1);
        slash.SetCustomParticleData(_strandAcrossData, ParticleSystemCustomData.Custom2);
    }

    // 월드 방향을 화면에 투영한 각도(도). 화면 각도는 반시계 방향이 양수지만 파티클 회전은 시계 방향이 양수라 부호를 뒤집는다
    private static float GetSlashScreenAngle(Vector3 hitPoint, Vector3 direction)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null || direction.sqrMagnitude <= Mathf.Epsilon) return 0f;

        Vector2 from = mainCamera.WorldToScreenPoint(hitPoint);
        Vector2 to = mainCamera.WorldToScreenPoint(hitPoint + direction.normalized);
        Vector2 onScreen = to - from;
        if (onScreen.sqrMagnitude <= Mathf.Epsilon) return 0f;

        return -Mathf.Atan2(onScreen.y, onScreen.x) * Mathf.Rad2Deg;
    }

    private void SpawnAfterimage()
    {
        if (_modelRoot == null || _cloneMaterial == null || _maxAfterimages <= 0) return;

        while (_afterimages.Count < _maxAfterimages)
        {
            _afterimages.Add(CreateClone($"DualBladeSkillAfterimage_{_afterimages.Count}"));
        }

        Clone afterimage = _afterimages[_nextAfterimage];
        _nextAfterimage = (_nextAfterimage + 1) % _afterimages.Count;

        BakePose(afterimage);
        afterimage.Root.transform.SetPositionAndRotation(transform.position, transform.rotation);
        afterimage.Root.SetActive(true);
        afterimage.Dissolve = 0f;
        afterimage.TargetDissolve = 1f;
        afterimage.Speed = 1f / Mathf.Max(_afterimageFadeTime, Mathf.Epsilon);
        ApplyDissolve(afterimage);
    }

    // 스킬이 끝나거나 끊기면 남은 분신을 모두 녹인다
    public void EndSkill()
    {
        for (int i = 0; i < _clones.Count; i++)
        {
            if (_clones[i].Root.activeSelf && _clones[i].TargetDissolve < 1f) BurnClone(i);
        }
    }

    // ==========================
    // 분신 만들기
    // ==========================
    private Clone GetClone(int index)
    {
        while (_clones.Count <= index)
        {
            _clones.Add(CreateClone($"DualBladeSkillClone_{_clones.Count}"));
        }

        return _clones[index];
    }

    // 원본 메시 조각마다 MeshFilter/MeshRenderer 한 쌍을 만든다. 스킨드 메시는 스냅샷용 메시를 미리 만들어 재사용한다
    private Clone CreateClone(string cloneName)
    {
        var root = new GameObject(cloneName);
        int partCount = _skinnedSources.Length + _meshSources.Length;
        var clone = new Clone
        {
            Root = root,
            Renderers = new MeshRenderer[partCount],
            BakedMeshes = new Mesh[_skinnedSources.Length]
        };

        for (int i = 0; i < partCount; i++)
        {
            var part = new GameObject($"Part_{i}");
            part.transform.SetParent(root.transform, false);
            part.AddComponent<MeshFilter>();

            MeshRenderer meshRenderer = part.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            clone.Renderers[i] = meshRenderer;
        }

        for (int i = 0; i < _skinnedSources.Length; i++)
        {
            clone.BakedMeshes[i] = new Mesh { name = $"{cloneName}_{i}" };
        }

        root.SetActive(false);
        return clone;
    }

    // 지금 보이는 메시 조각만 스냅샷으로 옮긴다. 위치는 플레이어 기준 상대 위치로 맞춘다
    private void BakePose(Clone clone)
    {
        Transform player = transform;

        for (int i = 0; i < _skinnedSources.Length; i++)
        {
            SkinnedMeshRenderer source = _skinnedSources[i];
            MeshRenderer target = clone.Renderers[i];
            bool isVisible = source.enabled && source.gameObject.activeInHierarchy;
            target.gameObject.SetActive(isVisible);
            if (!isVisible) continue;

            source.BakeMesh(clone.BakedMeshes[i], true);
            SetupPart(target, clone.BakedMeshes[i], source.transform, player, Vector3.one);
        }

        for (int i = 0; i < _meshSources.Length; i++)
        {
            MeshRenderer source = _meshSources[i];
            MeshRenderer target = clone.Renderers[_skinnedSources.Length + i];
            MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
            bool isVisible = source.enabled && source.gameObject.activeInHierarchy && sourceFilter != null && sourceFilter.sharedMesh != null;
            target.gameObject.SetActive(isVisible);
            if (!isVisible) continue;

            SetupPart(target, sourceFilter.sharedMesh, source.transform, player, source.transform.lossyScale);
        }
    }

    private void SetupPart(MeshRenderer target, Mesh mesh, Transform source, Transform player, Vector3 scale)
    {
        target.GetComponent<MeshFilter>().sharedMesh = mesh;

        var materials = new Material[mesh.subMeshCount];
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = _cloneMaterial;
        }

        target.sharedMaterials = materials;

        Transform part = target.transform;
        part.localPosition = player.InverseTransformPoint(source.position);
        part.localRotation = Quaternion.Inverse(player.rotation) * source.rotation;
        part.localScale = scale;
    }

    private void ApplyDissolve(Clone clone)
    {
        _propertyBlock.SetFloat(DissolveId, clone.Dissolve);

        foreach (MeshRenderer meshRenderer in clone.Renderers)
        {
            meshRenderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
