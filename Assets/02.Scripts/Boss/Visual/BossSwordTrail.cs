using System.Collections.Generic;
using UnityEngine;

// 보스 검을 빠르게 휘두르는 동안 손잡이 쪽부터 칼끝까지 이어지는 초승달 모양 트레일을 그린다.
// 검 오브젝트에 붙인다. 공격 애니메이션 중 칼끝이 보스 몸 기준으로 빠르게 움직일 때만 남기므로 걷기·돌진·회피에는 생기지 않는다.
// 휘두르는 동안 칼날에서 검붉은 조각과 불씨 파티클도 함께 뿌린다.
public class BossSwordTrail : MonoBehaviour
{
    // 한 프레임에 남긴 검의 손잡이 쪽·칼끝 위치 (보스 기준 좌표)
    private readonly struct TrailSample
    {
        public readonly Vector3 BasePosition;
        public readonly Vector3 TipPosition;
        public readonly float Time;
        public readonly float NoiseOffset;
        public readonly int SwingId;

        public TrailSample(
            Vector3 basePosition,
            Vector3 tipPosition,
            float time,
            float noiseOffset,
            int swingId
        )
        {
            BasePosition = basePosition;
            TipPosition = tipPosition;
            Time = time;
            NoiseOffset = noiseOffset;
            SwingId = swingId;
        }
    }

    // 휘두를 때마다 바꾸는 노이즈 시작값의 최대치
    private const float MaxSwingSeed = 100f;

    // 런타임에 만드는 트레일 메시 오브젝트 이름
    private const string ObjectName = "BossSwordTrail (Runtime)";

    // 씬 뷰에서 칼끝 위치를 표시하는 구 크기
    private const float GizmoTipRadius = 0.03f;

    // 피격 조각 속도를 최대 속도의 이 비율부터 무작위로 정한다
    private const float MinHitBurstSpeedRatio = 0.5f;

    // 트레일 셰이더의 전체 투명도 값
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    [Header("트레일 머티리얼 (Boss/SwordTrail 셰이더)")]
    [SerializeField] private Material _material;

    [Header("검 메시 기준 트레일이 시작되는 손잡이 쪽 위치")]
    [SerializeField] private Vector3 _bladeBaseLocal = new Vector3(0f, 0f, 0.2f);

    [Header("검 메시 기준 칼끝 위치")]
    [SerializeField] private Vector3 _bladeTipLocal = new Vector3(0f, 0f, 1.2f);

    [Header("트레일이 남아 있는 시간 (초)")]
    [SerializeField, Min(0.05f)] private float _lifetime = 0.35f;

    [Header("트레일을 남기는 공격 애니메이션 상태 이름 (Base Layer)")]
    [SerializeField]
    private string[] _attackStateNames =
    {
        "ComboAttack1",
        "ComboAttack2",
        "ComboAttack3",
        "ComboAttack4",
        "ComboAttack5",
        "AirAttackCombo",
        "SlamAttack",
        "StealthSlamStart",
        "StealthSlamLoop",
        "StealthSlamEnd"
    };

    [Header("트레일을 남기기 시작하는 칼끝 속도 (보스 몸 기준, m/s)")]
    [SerializeField, Min(0f)] private float _minSwingSpeed = 7f;

    [Header("속도가 떨어진 뒤에도 트레일을 이어서 남기는 시간 (초)")]
    [SerializeField, Min(0f)] private float _stopDelay = 0.05f;

    [Header("두 샘플 사이를 곡선으로 나누는 개수")]
    [SerializeField, Range(1, 12)] private int _subdivisions = 6;

    [Header("저장하는 최대 샘플 수")]
    [SerializeField, Min(2)] private int _maxSamples = 64;

    [Header("칼날에서 튀는 조각 파티클 (비워두면 뿌리지 않는다. World 시뮬레이션, 방출 0)")]
    [SerializeField] private ParticleSystem _splatterPrefab;

    [Header("칼끝이 1m 휘둘릴 때 뿌리는 조각 수")]
    [SerializeField, Min(0f)] private float _splatterPerMeter = 6f;

    [Header("조각이 나오는 칼날 구간 (0 = 손잡이 쪽, 1 = 칼끝)")]
    [SerializeField] private Vector2 _splatterBladeRange = new Vector2(0.45f, 1f);

    [Header("휘두르는 속도에 곱해 조각에 주는 속도 비율")]
    [SerializeField, Min(0f)] private float _splatterVelocityScale = 0.3f;

    [Header("조각 속도에 더하는 무작위 퍼짐 (m/s)")]
    [SerializeField, Min(0f)] private float _splatterSpread = 1.2f;

    [Header("조각 중 빛나는 불씨의 비율")]
    [SerializeField, Range(0f, 1f)] private float _emberRatio = 0.25f;

    [Header("검붉은 조각 색")]
    [SerializeField] private Color _splatterColor = new Color(0.1f, 0f, 0.008f, 1f);

    [Header("불씨 색")]
    [SerializeField] private Color _emberColor = new Color(1f, 0.16f, 0.12f, 1f);

    [Header("공격 중 칼날에서 튀는 작은 조각 크기 (최소, 최대)")]
    [SerializeField] private Vector2 _swingParticleSize = new Vector2(0.012f, 0.03f);

    [Header("플레이어 피격 시 터지는 큰 조각 크기 (최소, 최대)")]
    [SerializeField] private Vector2 _hitParticleSize = new Vector2(0.05f, 0.12f);

    [Header("플레이어 피격 시 터지는 조각 수")]
    [SerializeField, Min(0)] private int _hitBurstCount = 28;

    [Header("플레이어 피격 시 맞은 방향으로 튀는 조각 속도 (m/s)")]
    [SerializeField, Min(0f)] private float _hitBurstSpeed = 4f;

    [Header("피격 조각 속도에 더하는 무작위 퍼짐 (m/s)")]
    [SerializeField, Min(0f)] private float _hitBurstSpread = 2.5f;

    [Header("공격 애니메이션이 끝난 뒤 트레일이 사라지는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _endFadeDuration = 0.08f;

    private readonly List<TrailSample> _samples = new List<TrailSample>();
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector2> _uvs = new List<Vector2>();
    private readonly List<Vector2> _noiseUvs = new List<Vector2>();
    private readonly List<int> _triangles = new List<int>();

    // 칼끝 속도를 보스 몸 기준으로 재기 위한 보스 루트
    private Transform _bossRoot;

    // 지금 공격 애니메이션 중인지 확인하기 위한 보스 애니메이터와 공격 상태 해시
    private Animator _animator;
    private readonly HashSet<int> _attackStateHashes = new HashSet<int>();

    private GameObject _trailObject;
    private MeshRenderer _trailRenderer;
    private Mesh _mesh;

    // 보스를 따라 움직이지 않고 월드에 남아 날아가는 조각 파티클
    private ParticleSystem _splatter;

    // 프레임마다 소수점 아래로 남은 조각 수를 다음 프레임에 이어서 쓴다
    private float _splatterBudget;

    // 공격이 끝났을 때 트레일 전체를 흐리게 하는 값 (1 = 그대로, 0 = 안 보임)
    private MaterialPropertyBlock _propertyBlock;
    private float _fade = 1f;

    // 보스 공격에 플레이어가 실제로 맞았는지 확인하기 위한 플레이어 체력과 이번 프레임에 받은 피격 정보
    private PlayerHealth _playerHealth;
    private float _lastPlayerHealth;
    private bool _hasPendingHit;
    private DamageInfo _pendingHit;

    private Vector3 _previousBase;
    private Vector3 _previousTip;
    private bool _hasPrevious;

    private float _lastFastTime = float.NegativeInfinity;
    private bool _isEmitting;
    private int _swingId;
    private float _swingStartTime;
    private float _swingSeed;

    private void Awake()
    {
        BossController boss = GetComponentInParent<BossController>();

        // 던진 검처럼 보스 밖으로 복제된 검에는 트레일을 그리지 않는다
        if (boss == null || _material == null)
        {
            enabled = false;
            return;
        }

        _bossRoot = boss.transform;
        _animator = boss.GetComponentInChildren<Animator>();

        foreach (string stateName in _attackStateNames)
        {
            _attackStateHashes.Add(Animator.StringToHash(stateName));
        }

        CreateTrailObject();

        if (_splatterPrefab != null)
            _splatter = Instantiate(_splatterPrefab);

        _playerHealth = FindFirstObjectByType<PlayerHealth>();
    }

    private void Start()
    {
        if (_playerHealth != null)
            _lastPlayerHealth = _playerHealth.CurrentHealth;
    }

    private void OnEnable()
    {
        _hasPrevious = false;
        _isEmitting = false;

        if (_playerHealth != null)
            _playerHealth.DamageReceivedEvent += HandlePlayerDamageReceived;
    }

    // 검을 던지거나 보스가 꺼지면 남은 트레일을 바로 지운다
    private void OnDisable()
    {
        if (_playerHealth != null)
            _playerHealth.DamageReceivedEvent -= HandlePlayerDamageReceived;

        _samples.Clear();
        _hasPrevious = false;
        _isEmitting = false;
        _hasPendingHit = false;

        if (_trailRenderer != null)
            _trailRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (_trailObject != null)
            Destroy(_trailObject);

        if (_mesh != null)
            Destroy(_mesh);

        if (_splatter != null)
            Destroy(_splatter.gameObject);
    }

    private void CreateTrailObject()
    {
        _mesh = new Mesh { name = ObjectName };
        _mesh.MarkDynamic();

        // 보스가 날아오르거나 돌진해도 궤적이 이동 경로를 따라 늘어나지 않고 보스 주위의 초승달로 남도록,
        // 보스 루트 아래에 두고 정점을 보스 기준 좌표로 넣는다
        _trailObject = new GameObject(ObjectName);
        _trailObject.transform.SetParent(_bossRoot, false);
        _trailObject.AddComponent<MeshFilter>().sharedMesh = _mesh;

        _trailRenderer = _trailObject.AddComponent<MeshRenderer>();
        _trailRenderer.sharedMaterial = _material;
        _trailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _trailRenderer.receiveShadows = false;
        _trailRenderer.enabled = false;

        _propertyBlock = new MaterialPropertyBlock();
    }

    // 애니메이터가 뼈대를 움직인 뒤의 검 위치를 써야 궤적이 검과 어긋나지 않는다
    private void LateUpdate()
    {
        Vector3 basePosition = _bossRoot.InverseTransformPoint(transform.TransformPoint(_bladeBaseLocal));
        Vector3 tipPosition = _bossRoot.InverseTransformPoint(transform.TransformPoint(_bladeTipLocal));
        bool isAttacking = IsInAttackState();

        CheckPlayerHit();
        UpdateEmitting(tipPosition, isAttacking);
        UpdateFade(isAttacking);

        if (_isEmitting)
        {
            AddSample(basePosition, tipPosition);
            EmitSplatter(basePosition, tipPosition);
        }

        _previousBase = basePosition;
        _previousTip = tipPosition;
        _hasPrevious = true;

        RemoveExpiredSamples();
        BuildMesh();
    }

    // 칼끝 위치는 보스 기준 좌표라 몸 이동·회전은 빠지고 팔을 휘두른 속도만 남는다
    private void UpdateEmitting(Vector3 tipPosition, bool isAttacking)
    {
        float deltaTime = Time.deltaTime;

        if (_hasPrevious && deltaTime > 0f && isAttacking)
        {
            float distance = Vector3.Distance(tipPosition, _previousTip) * _bossRoot.lossyScale.x;

            if (distance / deltaTime >= _minSwingSpeed)
                _lastFastTime = Time.time;
        }

        bool shouldEmit = Time.time - _lastFastTime <= _stopDelay;

        if (shouldEmit && !_isEmitting)
            StartSwing();

        _isEmitting = shouldEmit;
    }

    // 공격 애니메이션이 끝나면 남은 트레일을 짧게 흐리게 한 뒤 지운다. 다음 공격이 시작되면 다시 또렷하게 보인다
    private void UpdateFade(bool isAttacking)
    {
        if (isAttacking)
        {
            _fade = 1f;
            return;
        }

        if (_samples.Count == 0) return;

        _fade -= Time.deltaTime / _endFadeDuration;

        if (_fade > 0f) return;

        _fade = 0f;
        _samples.Clear();
    }

    // 돌진·회피처럼 검이 빠르게 움직여도 공격이 아닌 동작에는 트레일을 남기지 않는다.
    // 다른 상태에서 공격으로 넘어가는 전환 중에는 아직 이전 상태이므로 남기지 않는다
    private bool IsInAttackState()
    {
        if (_animator == null) return true;

        return _attackStateHashes.Contains(_animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
    }

    // 새로 휘두를 때는 이전 궤적과 잇지 않고, 직전 프레임 위치부터 시작해 첫 프레임부터 띠가 보이게 한다
    private void StartSwing()
    {
        _swingId++;
        _swingStartTime = Time.time;
        _swingSeed = Random.Range(0f, MaxSwingSeed);

        if (_hasPrevious)
            AddSample(_previousBase, _previousTip);
    }

    private void AddSample(Vector3 basePosition, Vector3 tipPosition)
    {
        if (_samples.Count >= _maxSamples)
            _samples.RemoveAt(0);

        float noiseOffset = _swingSeed + (Time.time - _swingStartTime) / _lifetime;
        _samples.Add(new TrailSample(basePosition, tipPosition, Time.time, noiseOffset, _swingId));
    }

    // 이번 프레임에 칼날이 쓸고 지나간 면 위에서 휘두르는 방향으로 검붉은 조각과 불씨를 뿌린다
    private void EmitSplatter(Vector3 basePosition, Vector3 tipPosition)
    {
        float deltaTime = Time.deltaTime;

        if (_splatter == null || !_hasPrevious || deltaTime <= 0f) return;

        Vector3 swing = _bossRoot.TransformVector(tipPosition - _previousTip);
        _splatterBudget += swing.magnitude * _splatterPerMeter;

        int count = (int)_splatterBudget;
        _splatterBudget -= count;

        Vector3 swingVelocity = swing / deltaTime * _splatterVelocityScale;

        for (int i = 0; i < count; i++)
        {
            float frameLerp = Random.value;
            float bladeLerp = Random.Range(_splatterBladeRange.x, _splatterBladeRange.y);

            var from = Vector3.Lerp(_previousBase, _previousTip, bladeLerp);
            var to = Vector3.Lerp(basePosition, tipPosition, bladeLerp);

            var emitParams = new ParticleSystem.EmitParams
            {
                position = _bossRoot.TransformPoint(Vector3.Lerp(from, to, frameLerp)),
                velocity = swingVelocity * bladeLerp + Random.insideUnitSphere * _splatterSpread,
                startColor = (Random.value < _emberRatio) ? _emberColor : _splatterColor,
                startSize = Random.Range(_swingParticleSize.x, _swingParticleSize.y),
                applyShapeToPosition = false
            };

            _splatter.Emit(emitParams, 1);
        }
    }

    // 보스 공격 중에 들어온 피격만 기록한다. 실제로 맞았는지는 체력 변화를 보고 LateUpdate 에서 판단한다
    private void HandlePlayerDamageReceived(DamageInfo damageInfo)
    {
        if (!IsInAttackState()) return;

        _pendingHit = damageInfo;
        _hasPendingHit = true;
    }

    // 가드는 회색 체력이 남고 패링·무적은 체력이 줄지 않으므로, 체력이 줄고 회색 체력이 없을 때만 실제 피격으로 본다
    private void CheckPlayerHit()
    {
        if (_playerHealth == null) return;

        float health = _playerHealth.CurrentHealth;
        bool isRealHit = _hasPendingHit && health < _lastPlayerHealth && _playerHealth.GrayHealth <= 0f;

        if (isRealHit)
            EmitHitBurst(_pendingHit);

        _hasPendingHit = false;
        _lastPlayerHealth = health;
    }

    // 플레이어가 맞은 위치에서 맞은 방향으로 큰 검붉은 조각과 불씨를 터뜨린다
    private void EmitHitBurst(in DamageInfo damageInfo)
    {
        if (_splatter == null) return;

        Vector3 direction = (damageInfo.HitDirection.sqrMagnitude > 0f) ? damageInfo.HitDirection.normalized : _bossRoot.forward;

        for (int i = 0; i < _hitBurstCount; i++)
        {
            var emitParams = new ParticleSystem.EmitParams
            {
                position = damageInfo.HitPoint,
                velocity = direction * (_hitBurstSpeed * Random.Range(MinHitBurstSpeedRatio, 1f))
                    + Random.insideUnitSphere * _hitBurstSpread,
                startColor = (Random.value < _emberRatio) ? _emberColor : _splatterColor,
                startSize = Random.Range(_hitParticleSize.x, _hitParticleSize.y),
                applyShapeToPosition = false
            };

            _splatter.Emit(emitParams, 1);
        }
    }

    private void RemoveExpiredSamples()
    {
        int expiredCount = 0;

        while (expiredCount < _samples.Count && Time.time - _samples[expiredCount].Time >= _lifetime)
        {
            expiredCount++;
        }

        if (expiredCount > 0)
            _samples.RemoveRange(0, expiredCount);
    }

    private void BuildMesh()
    {
        _vertices.Clear();
        _uvs.Clear();
        _noiseUvs.Clear();
        _triangles.Clear();

        int runStart = 0;

        for (int i = 1; i <= _samples.Count; i++)
        {
            bool isRunEnd = i == _samples.Count || _samples[i].SwingId != _samples[runStart].SwingId;

            if (!isRunEnd) continue;

            AddRun(runStart, i - runStart);
            runStart = i;
        }

        bool hasMesh = _triangles.Count > 0;
        _trailRenderer.enabled = hasMesh;

        if (!hasMesh) return;

        _propertyBlock.SetFloat(FadeId, _fade);
        _trailRenderer.SetPropertyBlock(_propertyBlock);

        _mesh.Clear();
        _mesh.SetVertices(_vertices);
        _mesh.SetUVs(0, _uvs);
        _mesh.SetUVs(1, _noiseUvs);
        _mesh.SetTriangles(_triangles, 0);
        _mesh.RecalculateBounds();
    }

    // 같은 휘두르기에서 나온 샘플들을 Catmull-Rom 곡선으로 이어 부드러운 호를 만든다
    private void AddRun(int start, int count)
    {
        if (count < 2) return;

        int firstVertex = _vertices.Count;

        for (int i = 0; i < count - 1; i++)
        {
            TrailSample p0 = _samples[start + Mathf.Max(i - 1, 0)];
            TrailSample p1 = _samples[start + i];
            TrailSample p2 = _samples[start + i + 1];
            TrailSample p3 = _samples[start + Mathf.Min(i + 2, count - 1)];

            bool isLastSegment = i == count - 2;
            int steps = isLastSegment ? _subdivisions + 1 : _subdivisions;

            for (int step = 0; step < steps; step++)
            {
                float t = (float)step / _subdivisions;

                Vector3 basePosition = CatmullRom(p0.BasePosition, p1.BasePosition, p2.BasePosition, p3.BasePosition, t);
                Vector3 tipPosition = CatmullRom(p0.TipPosition, p1.TipPosition, p2.TipPosition, p3.TipPosition, t);
                float time = Mathf.Lerp(p1.Time, p2.Time, t);
                float noiseOffset = Mathf.Lerp(p1.NoiseOffset, p2.NoiseOffset, t);
                float age = Mathf.Clamp01((Time.time - time) / _lifetime);

                _vertices.Add(basePosition);
                _vertices.Add(tipPosition);
                _uvs.Add(new Vector2(age, 0f));
                _uvs.Add(new Vector2(age, 1f));
                _noiseUvs.Add(new Vector2(noiseOffset, 0f));
                _noiseUvs.Add(new Vector2(noiseOffset, 0f));
            }
        }

        int pointCount = (_vertices.Count - firstVertex) / 2;

        for (int i = 0; i < pointCount - 1; i++)
        {
            int current = firstVertex + i * 2;
            int next = current + 2;

            _triangles.Add(current);
            _triangles.Add(current + 1);
            _triangles.Add(next);

            _triangles.Add(next);
            _triangles.Add(current + 1);
            _triangles.Add(next + 1);
        }
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (2f * p1
            + (p2 - p0) * t
            + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
            + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.TransformPoint(_bladeBaseLocal), transform.TransformPoint(_bladeTipLocal));
        Gizmos.DrawWireSphere(transform.TransformPoint(_bladeTipLocal), GizmoTipRadius);
    }
}
