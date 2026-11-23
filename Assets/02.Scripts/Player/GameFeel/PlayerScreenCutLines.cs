using UnityEngine;

// 쌍검 스킬 화면 절단선.
// 스킬이 시작되면 화면 가장자리를 어둡게 하고, 돌진 구간(5번)마다 화면을 가로지르는 진홍 대각선(그림자 포함)을 쌓는다.
// 일괄 절단은 선이 부풀고 → 노출 과다 → 고대비 탈색 → 절단 순간 찍어 둔 화면 스냅샷이 모든 선을 경계로 조각나
// 틈이 벌어졌다가 떨어져 나가며(PlayerScreenShatter) 실제 화면이 드러난다. 틈은 검붉게 식고 불꽃이 튄다.
// 메인 카메라 앞에 쿼드 한 장을 붙여 PlayerScreenCut 셰이더로 화면 전체에 그린다. 시간은 히트스톱과 무관하게 실제 시간으로 흐른다
[RequireComponent(typeof(PlayerScreenShatter))]
public class PlayerScreenCutLines : MonoBehaviour
{
    [SerializeField] private Material _material;            // PlayerScreenCut 셰이더 머티리얼 (실행 중에는 사본을 쓴다)
    [SerializeField] private float _darkenStrength = 0.55f; // 스킬 동안 가장자리 어둠의 세기
    [SerializeField] private float _darkenFadeTime = 0.2f;
    [SerializeField] private float _lineRevealTime = 0.08f;  // 선이 가운데부터 화면 끝까지 그어지는 시간
    [SerializeField] private float _releaseTime = 0.35f;     // 일괄 절단 때 화면 조각이 떨어져 나가 원래 화면이 돌아오는 시간
    [SerializeField] private float _releaseFlash = 0.45f;    // 일괄 절단 섬광의 가장 진한 불투명도
    [SerializeField] private float _fadeOutTime = 0.3f;      // 끝난 뒤 선이 사라지는 시간

    // 일괄 절단 순서: 선이 부풂 → 노출 과다 → 고대비 탈색 → 화면 조각의 틈이 벌어진 채 멈춤 → 조각이 떨어짐(_releaseTime) → 틈이 식으며 잔광
    [Header("일괄 절단 타이밍")]
    [SerializeField] private float _swellTime = 0.05f;    // 절단 직전 선이 굵고 밝아지는 시간
    [SerializeField] private float _exposureTime = 0.06f; // 화면이 하얗게 날아가는 시간
    [SerializeField] private float _bleachTime = 0.05f;   // 채도가 빠지고 명암이 강해지는 시간
    [SerializeField] private float _tearTime = 0.11f;     // 화면 조각 사이 틈이 벌어진 채 멈춰 있는 시간
    [SerializeField] private float _seamCoolTime = 0.4f;  // 조각이 떨어지기 시작한 뒤 틈의 빛이 진홍에서 검붉게 식어 꺼지는 시간

    // 화면이 조각나는 순간 절단선을 따라 튀는 불꽃. 카메라 앞 일정 거리의 월드 공간에 뿌린다
    [Header("절단면 불꽃")]
    [SerializeField] private ParticleSystem _sparkPrefab;
    [SerializeField] private int _sparksPerLine = 40;
    [SerializeField] private float _sparkDistance = 1.5f; // 카메라에서 불꽃을 뿌릴 거리
    [SerializeField] private float _minSparkSpeed = 1.5f;
    [SerializeField] private float _maxSparkSpeed = 5f;
    [SerializeField] private float _sparkScatter = 0.35f; // 선 방향 속도에 섞는 무작위 방향 비율

    [Header("선 배치")]
    [SerializeField] private float _minCutAngle = 15f;         // 수평 기준 선 기울기 범위(도). 이 범위 안에서 무작위로 고른다
    [SerializeField] private float _maxCutAngle = 70f;
    [SerializeField] private float _minCornerLineLength = 0.6f; // 이웃한 두 테두리를 잇는 선의 최소 길이 (화면 대각선 대비). 짧은 모서리 자르기를 막는다
    [SerializeField] private int _candidateCount = 24;          // 선 하나를 고를 때 만들어 보는 후보 수
    [SerializeField] private float _angleSpreadWeight = 0.5f;   // 후보끼리 떨어진 정도를 잴 때 각도 차이(라디안)를 거리로 쳐주는 비율
    [SerializeField] private float _minLineWidthRatio = 0.8f;   // 선 굵기 최소값 = 머티리얼 굵기(최대) × 이 비율
    [SerializeField] private float _minSweepWidthRatio = 1.2f;  // 어두운 띠 길이 = 머티리얼 기본 폭 × 이 범위의 무작위 배율 (선마다 다르다)
    [SerializeField] private float _maxSweepWidthRatio = 2f;

    // 선이 지나는 테두리 종류: 왼쪽·오른쪽 테두리를 지나는 선 / 위·아래 테두리만 지나는 선 / 상관없음
    private enum CutEdgeType
    {
        Side,
        TopBottom,
        Any
    }

    // 테두리 (화면 비율 공간의 사각형 변)
    private enum ScreenEdge
    {
        Left,
        Right,
        Bottom,
        Top
    }

    // 돌진 5구간에 쓰는 테두리 종류 배분 (스킬마다 순서를 섞는다). 이보다 많은 선은 상관없음으로 둔다
    private static readonly CutEdgeType[] EdgeTypePlan =
    {
        CutEdgeType.Side,
        CutEdgeType.Side,
        CutEdgeType.TopBottom,
        CutEdgeType.TopBottom,
        CutEdgeType.Any
    };

    // 셰이더 배열 크기와 같아야 한다
    private const int MaxLines = 8;
    private const float QuadDistanceFromNearPlane = 0.05f;
    private const float MaxAlongShift = 0.15f; // 선이 그어지기 시작하는 지점을 선 방향으로 흩는 범위
    private const int DirectionCount = 2;      // '/'와 '\'를 번갈아 쓴다

    private static readonly int LinesId = Shader.PropertyToID("_Lines");
    private static readonly int LineCountId = Shader.PropertyToID("_LineCount");
    private static readonly int LineAlphaId = Shader.PropertyToID("_LineAlpha");
    private static readonly int DarkenId = Shader.PropertyToID("_Darken");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int CutTimeId = Shader.PropertyToID("_CutTime");
    private static readonly int LineWidthsId = Shader.PropertyToID("_LineWidths");
    private static readonly int LineSweepsId = Shader.PropertyToID("_LineSweeps");
    private static readonly int SwellId = Shader.PropertyToID("_Swell");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int BleachId = Shader.PropertyToID("_Bleach");
    private static readonly int SeamHeatId = Shader.PropertyToID("_SeamHeat");

    private readonly Vector4[] _lines = new Vector4[MaxLines];
    private readonly float[] _lineWidths = new float[MaxLines]; // 선마다 굵기 배율 (최소 비율~1)

    // 선마다 어두운 띠가 지나가는 시작점·종료점(선 기준점에서 선 방향 거리), 선이 생긴 시각, 띠 길이 배율
    private readonly Vector4[] _lineSweeps = new Vector4[MaxLines];
    private readonly float[] _lineStartTimes = new float[MaxLines];
    private readonly Vector2[] _lineMiddles = new Vector2[MaxLines]; // 화면 안에 그어진 선의 가운데 (화면 비율 공간)
    private readonly Vector2[] _lineStarts = new Vector2[MaxLines];  // 화면 안에 그어진 선의 양 끝 (화면 비율 공간, 불꽃 위치용)
    private readonly Vector2[] _lineEnds = new Vector2[MaxLines];
    private readonly CutEdgeType[] _edgeTypes = new CutEdgeType[MaxLines];

    private PlayerScreenShatter _playerScreenShatter;
    private Camera _camera;
    private GameObject _quad;
    private Material _materialInstance;
    private ParticleSystem _sparks;
    private int _lineCount;
    private float _firstSlopeSign; // 스킬마다 바뀌는 첫 선 방향 (1: '/', -1: '\')
    private float _darken;
    private float _darkenTarget;
    private float _lineAlpha;
    private float _releaseStartTime = float.NegativeInfinity;
    private bool _isActive;
    private bool _isFadingOut;
    private bool _hasShattered; // 이번 일괄 절단에서 화면 조각 분리를 이미 시작했는지

    private void Awake()
    {
        _playerScreenShatter = GetComponent<PlayerScreenShatter>();
    }

    private void OnDestroy()
    {
        if (_materialInstance != null) Destroy(_materialInstance);
        if (_quad != null) Destroy(_quad);
        if (_sparks != null) Destroy(_sparks.gameObject);
    }

    // 스킬 시작: 선을 비우고 화면을 어둡게 한다
    public void Begin()
    {
        if (!EnsureQuad()) return;

        _lineCount = 0;
        _lineAlpha = 1f;
        _darkenTarget = _darkenStrength;
        _releaseStartTime = float.NegativeInfinity;
        _isFadingOut = false;
        _isActive = true;
        _quad.SetActive(true);
        _firstSlopeSign = Random.value < 0.5f ? 1f : -1f;
        ShuffleEdgeTypes();
    }

    // 화면을 가로지르는 대각선을 하나 더한다 (돌진 구간마다 호출).
    // '/'와 '\'를 번갈아 써 좌우 균형을 맞추고, 정해진 테두리 종류에 맞는 긴 선 후보 중 앞선 선들과 가장 멀리 떨어진 것을 고른다
    public void AddCut()
    {
        if (!_isActive || _isFadingOut || _lineCount >= MaxLines) return;

        // 화면 비율을 반영한 공간(높이 1, 너비 aspect)에서 계산한다. 셰이더도 같은 공간을 쓴다
        float aspect = _camera.aspect;
        float minCornerLength = _minCornerLineLength * Mathf.Sqrt((aspect * aspect) + 1f);
        float slopeSign = _lineCount % DirectionCount == 0 ? _firstSlopeSign : -_firstSlopeSign;
        CutEdgeType edgeType = _edgeTypes[_lineCount];

        bool hasCandidate = false;
        float bestScore = float.MinValue;
        float bestAngle = 0f;
        Vector2 bestStart = Vector2.zero;
        Vector2 bestEnd = Vector2.zero;

        for (int i = 0; i < _candidateCount; i++)
        {
            float angle = slopeSign * Random.Range(_minCutAngle, _maxCutAngle) * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var through = new Vector2(Random.Range(0f, aspect), Random.value);

            ClipToScreen(through, direction, aspect, out Vector2 start, out Vector2 end);
            if (!IsLongCut(start, end, aspect, minCornerLength, edgeType)) continue;

            Vector2 middle = (start + end) * 0.5f;
            float score = GetSpreadScore(middle, angle);
            if (score <= bestScore) continue;

            hasCandidate = true;
            bestScore = score;
            bestAngle = angle;
            bestStart = start;
            bestEnd = end;
        }

        var bestDirection = new Vector2(Mathf.Cos(bestAngle), Mathf.Sin(bestAngle));

        // 후보가 하나도 맞지 않으면 화면 가운데를 지나는 선으로 대신한다 (늘 반대편 테두리까지 간다)
        if (!hasCandidate)
        {
            bestAngle = slopeSign * Mathf.Lerp(_minCutAngle, _maxCutAngle, 0.5f) * Mathf.Deg2Rad;
            bestDirection = new Vector2(Mathf.Cos(bestAngle), Mathf.Sin(bestAngle));
            ClipToScreen(new Vector2(aspect * 0.5f, 0.5f), bestDirection, aspect, out bestStart, out bestEnd);
        }

        Vector2 bestMiddle = (bestStart + bestEnd) * 0.5f;
        Vector2 origin = bestMiddle + (bestDirection * Random.Range(-MaxAlongShift, MaxAlongShift));

        // 어두운 띠는 선의 양 끝 중 무작위 한쪽에서 출발한다
        float startAlong = Vector2.Dot(bestStart - origin, bestDirection);
        float endAlong = Vector2.Dot(bestEnd - origin, bestDirection);
        if (Random.value < 0.5f) (startAlong, endAlong) = (endAlong, startAlong);

        _lines[_lineCount] = new Vector4(origin.x / aspect, origin.y, bestAngle, 0f);
        _lineMiddles[_lineCount] = bestMiddle;
        _lineStarts[_lineCount] = bestStart;
        _lineEnds[_lineCount] = bestEnd;
        _lineWidths[_lineCount] = Random.Range(_minLineWidthRatio, 1f);
        float sweepWidthRatio = Random.Range(_minSweepWidthRatio, _maxSweepWidthRatio);
        _lineSweeps[_lineCount] = new Vector4(startAlong, endAlong, Time.unscaledTime, sweepWidthRatio);
        _lineStartTimes[_lineCount] = Time.unscaledTime;
        _lineCount++;
    }

    // 테두리 종류 배분 순서를 섞는다
    private void ShuffleEdgeTypes()
    {
        for (int i = 0; i < MaxLines; i++)
        {
            _edgeTypes[i] = i < EdgeTypePlan.Length ? EdgeTypePlan[i] : CutEdgeType.Any;
        }

        for (int i = EdgeTypePlan.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (_edgeTypes[i], _edgeTypes[j]) = (_edgeTypes[j], _edgeTypes[i]);
        }
    }

    // 점 through를 지나는 직선이 화면 사각형에 들어왔다가 나가는 두 점을 구한다 (through는 화면 안)
    private static void ClipToScreen(Vector2 through, Vector2 direction, float aspect, out Vector2 start, out Vector2 end)
    {
        float tMin = float.NegativeInfinity;
        float tMax = float.PositiveInfinity;
        ClipAxis(through.x, direction.x, aspect, ref tMin, ref tMax);
        ClipAxis(through.y, direction.y, 1f, ref tMin, ref tMax);

        start = through + (direction * tMin);
        end = through + (direction * tMax);
    }

    private static void ClipAxis(float position, float direction, float size, ref float tMin, ref float tMax)
    {
        if (Mathf.Abs(direction) <= Mathf.Epsilon) return;

        float toLow = -position / direction;
        float toHigh = (size - position) / direction;
        tMin = Mathf.Max(tMin, Mathf.Min(toLow, toHigh));
        tMax = Mathf.Min(tMax, Mathf.Max(toLow, toHigh));
    }

    // value가 [start, start + duration) 구간 안에 있는지
    private static bool IsBetween(float value, float start, float duration)
    {
        return value >= start && value < start + duration;
    }

    // 반대편 테두리끼리 잇거나, 이웃한 테두리를 잇더라도 충분히 길어야 한다 (모서리만 자르는 짧은 선 제외).
    // 그리고 정해진 테두리 종류와 맞아야 한다
    private static bool IsLongCut(Vector2 start, Vector2 end, float aspect, float minCornerLength, CutEdgeType edgeType)
    {
        ScreenEdge startEdge = GetEdge(start, aspect);
        ScreenEdge endEdge = GetEdge(end, aspect);
        bool startsOnSide = startEdge is ScreenEdge.Left or ScreenEdge.Right;
        bool endsOnSide = endEdge is ScreenEdge.Left or ScreenEdge.Right;
        bool isOpposite = startsOnSide == endsOnSide && startEdge != endEdge;

        if (!isOpposite && Vector2.Distance(start, end) < minCornerLength) return false;

        return edgeType switch
        {
            CutEdgeType.Side => startsOnSide || endsOnSide,
            CutEdgeType.TopBottom => !startsOnSide && !endsOnSide,
            _ => true
        };
    }

    // 화면 테두리 위의 점이 어느 변에 있는지 (가장 가까운 변)
    private static ScreenEdge GetEdge(Vector2 point, float aspect)
    {
        ScreenEdge edge = ScreenEdge.Left;
        float nearest = point.x;

        if (aspect - point.x < nearest)
        {
            nearest = aspect - point.x;
            edge = ScreenEdge.Right;
        }

        if (point.y < nearest)
        {
            nearest = point.y;
            edge = ScreenEdge.Bottom;
        }

        if (1f - point.y < nearest) edge = ScreenEdge.Top;

        return edge;
    }

    // 앞선 선들과 가장 가까운 것까지의 거리 (가운데 위치 + 각도 차이). 클수록 고르게 퍼진다
    private float GetSpreadScore(Vector2 middle, float angle)
    {
        if (_lineCount == 0) return 0f;

        float nearest = float.MaxValue;
        for (int i = 0; i < _lineCount; i++)
        {
            float distance = Vector2.Distance(middle, _lineMiddles[i]) + (Mathf.Abs(angle - _lines[i].z) * _angleSpreadWeight);
            nearest = Mathf.Min(nearest, distance);
        }

        return nearest;
    }

    // 일괄 절단: 지금 화면을 스냅샷으로 찍어 두고, 노출·탈색 뒤 그 스냅샷이 선을 따라 조각나 떨어진다
    public void Release()
    {
        if (!_isActive) return;

        _playerScreenShatter.Capture();
        _releaseStartTime = Time.unscaledTime;
        _hasShattered = false;
        _isFadingOut = true;
        _darkenTarget = 0f;
    }

    // 스킬이 끊기면 절단 없이 조용히 사라진다
    public void End()
    {
        if (!_isActive) return;

        _playerScreenShatter.Stop();
        _isFadingOut = true;
        _darkenTarget = 0f;
    }

    private void Update()
    {
        if (!_isActive) return;

        float now = Time.unscaledTime;
        float deltaTime = Time.unscaledDeltaTime;

        _darken = Mathf.MoveTowards(_darken, _darkenTarget, _darkenStrength / Mathf.Max(_darkenFadeTime, Mathf.Epsilon) * deltaTime);

        for (int i = 0; i < _lineCount; i++)
        {
            _lines[i].w = Mathf.Clamp01((now - _lineStartTimes[i]) / Mathf.Max(_lineRevealTime, Mathf.Epsilon));
        }

        // 일괄 절단 경과 시간. 절단 전·스킬이 끊긴 경우엔 시작 시각이 -∞라 +∞가 되어 모든 단계 값이 0이 된다
        float elapsed = now - _releaseStartTime;
        float exposureStart = _swellTime;
        float bleachStart = exposureStart + _exposureTime;
        float tearStart = bleachStart + _bleachTime;
        float fallStart = tearStart + _tearTime;
        float fallEnd = fallStart + _releaseTime;

        float swell = Mathf.Clamp01(elapsed / Mathf.Max(_swellTime, Mathf.Epsilon)) * (elapsed < tearStart ? 1f : 0f);
        float exposure = IsBetween(elapsed, exposureStart, _exposureTime) ? 1f : 0f;
        float bleach = IsBetween(elapsed, bleachStart, _bleachTime) ? 1f : 0f;
        float heat = elapsed < tearStart ? 0f : 1f - Mathf.Clamp01((elapsed - fallStart) / Mathf.Max(_seamCoolTime, Mathf.Epsilon));
        bool isReleasing = elapsed < fallEnd;

        // 조각 분리 시작: 선은 스냅샷 조각에 찍혀 함께 떨어지므로 화면 위의 선은 바로 지운다
        if (!_hasShattered && isReleasing && elapsed >= tearStart)
        {
            _hasShattered = true;
            _lineAlpha = 0f;
            _playerScreenShatter.Play(_lines, _lineCount, _tearTime, _releaseTime);
            EmitSparks();
        }

        // 절단 중에는 선을 또렷하게 두고, 그 뒤에 사라지게 한다
        if (_isFadingOut && !isReleasing)
        {
            _lineAlpha = Mathf.MoveTowards(_lineAlpha, 0f, deltaTime / Mathf.Max(_fadeOutTime, Mathf.Epsilon));
        }

        _materialInstance.SetVectorArray(LinesId, _lines);
        _materialInstance.SetFloatArray(LineWidthsId, _lineWidths);
        _materialInstance.SetVectorArray(LineSweepsId, _lineSweeps);
        _materialInstance.SetFloat(LineCountId, _lineCount);
        _materialInstance.SetFloat(LineAlphaId, _lineAlpha);
        _materialInstance.SetFloat(DarkenId, _darken);
        _materialInstance.SetFloat(FlashId, heat * heat * _releaseFlash); // 달아오른 틈이 주변을 비추는 빛. 틈과 함께 식는다
        _materialInstance.SetFloat(SwellId, swell);
        _materialInstance.SetFloat(ExposureId, exposure);
        _materialInstance.SetFloat(BleachId, bleach);
        _materialInstance.SetFloat(SeamHeatId, heat);
        _materialInstance.SetFloat(CutTimeId, now); // 선 밝기 흐름도 히트스톱과 무관하게 움직인다

        if (_isFadingOut && !isReleasing && _lineAlpha <= 0f && _darken <= 0f && heat <= 0f)
        {
            _isActive = false;
            _quad.SetActive(false);
        }
    }

    // 화면에 그어진 선마다 선을 카메라 앞 월드 위치로 옮기고, 그 위에서 선 방향 양쪽으로 불꽃을 튀긴다
    private void EmitSparks()
    {
        if (_sparkPrefab == null || _sparksPerLine <= 0) return;

        if (_sparks == null) _sparks = Instantiate(_sparkPrefab);

        float aspect = _camera.aspect;
        var emitParams = new ParticleSystem.EmitParams { applyShapeToPosition = false };

        for (int i = 0; i < _lineCount; i++)
        {
            Vector3 start = ToSparkWorldPoint(_lineStarts[i], aspect);
            Vector3 end = ToSparkWorldPoint(_lineEnds[i], aspect);
            Vector3 along = (end - start).normalized;

            for (int j = 0; j < _sparksPerLine; j++)
            {
                float side = Random.value < 0.5f ? 1f : -1f;
                Vector3 direction = ((along * side) + (Random.insideUnitSphere * _sparkScatter)).normalized;
                emitParams.position = Vector3.Lerp(start, end, Random.value);
                emitParams.velocity = direction * Random.Range(_minSparkSpeed, _maxSparkSpeed);
                _sparks.Emit(emitParams, 1);
            }
        }
    }

    // 화면 비율 공간의 점을 카메라에서 _sparkDistance 떨어진 월드 위치로 바꾼다
    private Vector3 ToSparkWorldPoint(Vector2 screenPoint, float aspect)
    {
        return _camera.ViewportToWorldPoint(new Vector3(screenPoint.x / aspect, screenPoint.y, _sparkDistance));
    }

    // 메인 카메라 바로 앞에 화면을 덮는 쿼드를 처음 한 번 만든다
    private bool EnsureQuad()
    {
        if (_quad != null) return true;
        if (_material == null) return false;

        _camera = Camera.main;
        if (_camera == null) return false;

        _materialInstance = new Material(_material);

        _quad = new GameObject("DualBladeSkillScreenCut");
        _quad.transform.SetParent(_camera.transform, false);
        _quad.transform.localPosition = new Vector3(0f, 0f, _camera.nearClipPlane + QuadDistanceFromNearPlane);
        _quad.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

        MeshRenderer quadRenderer = _quad.AddComponent<MeshRenderer>();
        quadRenderer.sharedMaterial = _materialInstance;
        quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        quadRenderer.receiveShadows = false;

        _quad.SetActive(false);
        return true;
    }
}
