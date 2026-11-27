using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class SwordSlashTrail : MonoBehaviour
{
    [SerializeField] private float _segmentAngle = 1.5f;
    [SerializeField] private int _maxSubdivisions = 24;
    [SerializeField] private float _directionSharpness = 30f;
    [SerializeField, Range(0f, 1f)] private float _planeLock = 0.85f;
    [SerializeField] private float _reversalAngle = 20f;
    [SerializeField] private float _mainSweepAngle = 45f;
    [SerializeField] private AnimationCurve _widthOverLength = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.5f);
    [SerializeField] private AnimationCurve _fixedArcSweep = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // 지금 보이는 띠의 머리(칼 쪽, 0)부터 꼬리(1)까지의 위치에 따른 굵기·투명도 배율. 기본값 1은 변화 없음
    [SerializeField] private AnimationCurve _widthOverTrail = AnimationCurve.Constant(0f, 1f, 1f);
    [SerializeField] private AnimationCurve _alphaOverTrail = AnimationCurve.Constant(0f, 1f, 1f);

    [Header("파티클")]
    [SerializeField] private ParticleSystem _particles;
    [SerializeField] private float _particlesPerDegree = 0.12f;
    [SerializeField] private Vector2 _particleRadiusRange = new Vector2(0.75f, 1.05f);
    [SerializeField] private Vector2 _particleSpeedRange = new Vector2(0.3f, 1.4f);
    [SerializeField] private float _particleScatter = 0.4f;
    [SerializeField] private float _particleOutwardBias = 0.3f;

    private const int MinKeyCount = 2;
    private const int MaxFixedArcSteps = 64;
    private const float ReversalDot = -0.3f;
    private const float CatmullRomHalf = 0.5f;

    private readonly struct TrailKey
    {
        public readonly Vector3 Pivot;
        public readonly Vector3 Direction;
        public readonly float Time;

        public TrailKey(Vector3 pivot, Vector3 direction, float time)
        {
            Pivot = pivot;
            Direction = direction;
            Time = time;
        }
    }

    private readonly List<TrailKey> _keys = new List<TrailKey>();
    private readonly List<TrailKey> _points = new List<TrailKey>();
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector2> _uvs = new List<Vector2>();
    private readonly List<Color> _colors = new List<Color>();
    private readonly List<float> _trailPositions = new List<float>();
    private readonly List<int> _triangles = new List<int>();

    private Mesh _mesh;
    private Transform _bladeTip;
    private Transform _owner;
    private SlashTrailData _data;
    private Quaternion _arcRotation;
    private Vector3 _smoothedDirection;
    private Vector3 _sweepAxis;
    private float _lastArcAngle;
    private float _pendingParticles;
    private float _startTime;
    private float _emitEndTime;
    private bool _isPlaying;

    private bool IsFixedArc => _data.Shape == SlashShape.FixedArc;

    private void Awake()
    {
        _mesh = new Mesh { name = "SwordSlashTrail" };
        _mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = _mesh;
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }

    public void Play(Transform bladeTip, Transform owner, in SlashTrailData data)
    {
        _bladeTip = bladeTip;
        _owner = owner;
        _data = data;
        _startTime = Time.time;
        _emitEndTime = _startTime + data.EmitDuration;
        _arcRotation = owner.rotation * Quaternion.Euler(data.Pitch, 0f, data.Tilt);
        _lastArcAngle = data.StartAngle;
        _sweepAxis = IsFixedArc ? _arcRotation * Vector3.up : Vector3.zero;

        Vector3 pivot = GetPivot();
        _smoothedDirection = IsFixedArc ? GetArcDirection(data.StartAngle) : GetBladeDirection(pivot);
        _keys.Add(new TrailKey(pivot, _smoothedDirection, _startTime));
        _isPlaying = true;
    }

    private void LateUpdate()
    {
        if (!_isPlaying) return;

        float now = Time.time;
        bool canEmit = _owner != null && (IsFixedArc || _bladeTip != null);
        bool isEmitting = canEmit && now - Time.deltaTime <= _emitEndTime;

        if (isEmitting)
        {
            if (IsFixedArc)
            {
                EmitFixedArc(now);
            }
            else
            {
                EmitFollowBlade(now);
            }
        }

        RemoveExpiredKeys(now);

        if (!isEmitting && (_keys.Count < MinKeyCount || now - _keys[_keys.Count - 1].Time > _data.Lifetime))
        {
            _mesh.Clear();

            if (_particles == null || _particles.particleCount == 0) Destroy(gameObject);

            return;
        }

        BuildMesh(now);
    }

    private void EmitFollowBlade(float now)
    {
        Vector3 pivot = GetPivot();
        Vector3 rawDirection = GetBladeDirection(pivot);
        float blend = 1f - Mathf.Exp(-_directionSharpness * Time.deltaTime);
        _smoothedDirection = Vector3.Slerp(_smoothedDirection, rawDirection, blend).normalized;

        TrailKey last = _keys[_keys.Count - 1];
        float stepAngle = Vector3.Angle(last.Direction, _smoothedDirection);

        if (stepAngle > Mathf.Epsilon)
        {
            Vector3 stepAxis = Vector3.Cross(last.Direction, _smoothedDirection).normalized;
            bool hasSweep = _sweepAxis.magnitude >= _reversalAngle;

            if (hasSweep && Vector3.Dot(stepAxis, _sweepAxis.normalized) < ReversalDot)
            {
                if (_sweepAxis.magnitude >= _mainSweepAngle)
                {
                    _emitEndTime = now;
                    return;
                }

                _keys.Clear();
                _keys.Add(last);
                _sweepAxis = Vector3.zero;
            }

            _sweepAxis += stepAxis * stepAngle;
        }

        _keys.Add(new TrailKey(pivot, _smoothedDirection, now));
        EmitParticles(pivot, last.Direction, _smoothedDirection);
    }

    private void EmitFixedArc(float now)
    {
        float ratio = Mathf.Clamp01((now - _startTime) / _data.EmitDuration);
        float angle = Mathf.Lerp(_data.StartAngle, _data.EndAngle, _fixedArcSweep.Evaluate(ratio));
        Vector3 pivot = GetPivot();
        TrailKey last = _keys[_keys.Count - 1];

        int stepCount = Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(angle - _lastArcAngle) / _segmentAngle), 1, MaxFixedArcSteps);

        for (int i = 1; i <= stepCount; i++)
        {
            float stepRatio = (float)i / stepCount;
            _keys.Add(new TrailKey(
                Vector3.Lerp(last.Pivot, pivot, stepRatio),
                GetArcDirection(Mathf.Lerp(_lastArcAngle, angle, stepRatio)),
                Mathf.Lerp(last.Time, now, stepRatio)
            ));
        }

        EmitParticles(pivot, last.Direction, _keys[_keys.Count - 1].Direction);
        _lastArcAngle = angle;
    }

    private void EmitParticles(Vector3 pivot, Vector3 fromDirection, Vector3 toDirection)
    {
        if (_particles == null) return;

        float angle = Vector3.Angle(fromDirection, toDirection);
        _pendingParticles += angle * _particlesPerDegree;

        int count = Mathf.FloorToInt(_pendingParticles);
        if (count <= 0) return;

        _pendingParticles -= count;
        Vector3 tangent = (toDirection - fromDirection).normalized;
        var emitParams = new ParticleSystem.EmitParams();

        for (int i = 0; i < count; i++)
        {
            float ratio = Random.value;
            Vector3 direction = Vector3.Slerp(fromDirection, toDirection, ratio).normalized;
            float radius = _data.Radius * Random.Range(_particleRadiusRange.x, _particleRadiusRange.y);
            float speed = Random.Range(_particleSpeedRange.x, _particleSpeedRange.y);

            emitParams.position = pivot + direction * radius;
            emitParams.velocity = (tangent + direction * _particleOutwardBias + Random.insideUnitSphere * _particleScatter) * speed;
            _particles.Emit(emitParams, 1);
        }
    }

    private void RemoveExpiredKeys(float now)
    {
        int expiredCount = 0;

        while (expiredCount < _keys.Count - 1 && now - _keys[expiredCount + 1].Time > _data.Lifetime)
        {
            expiredCount++;
        }

        if (expiredCount > 0) _keys.RemoveRange(0, expiredCount);
    }

    private void BuildMesh(float now)
    {
        _mesh.Clear();

        if (_keys.Count < MinKeyCount) return;

        BuildSmoothPoints();

        _vertices.Clear();
        _uvs.Clear();
        _colors.Clear();
        _triangles.Clear();

        BuildTrailPositions();

        for (int i = 0; i < _points.Count; i++)
        {
            TrailKey point = _points[i];
            float age = Mathf.Clamp01((now - point.Time) / _data.Lifetime);
            float trailPosition = _trailPositions[i];
            float width = Mathf.Min(_data.Width * _widthOverLength.Evaluate(age) * _widthOverTrail.Evaluate(trailPosition), _data.Radius);
            var color = new Color(1f, 1f, 1f, _alphaOverTrail.Evaluate(trailPosition));

            _vertices.Add(point.Pivot + point.Direction * (_data.Radius - width));
            _vertices.Add(point.Pivot + point.Direction * _data.Radius);

            _uvs.Add(new Vector2(age, 0f));
            _uvs.Add(new Vector2(age, 1f));

            _colors.Add(color);
            _colors.Add(color);
        }

        for (int i = 0; i < _points.Count - 1; i++)
        {
            int inner = i * 2;

            _triangles.Add(inner);
            _triangles.Add(inner + 1);
            _triangles.Add(inner + 2);
            _triangles.Add(inner + 2);
            _triangles.Add(inner + 1);
            _triangles.Add(inner + 3);
        }

        _mesh.SetVertices(_vertices);
        _mesh.SetUVs(0, _uvs);
        _mesh.SetColors(_colors);
        _mesh.SetTriangles(_triangles, 0);
        _mesh.RecalculateBounds();
    }

    private void BuildSmoothPoints()
    {
        _points.Clear();

        Vector3 axis = _sweepAxis.sqrMagnitude > Mathf.Epsilon ? _sweepAxis.normalized : Vector3.zero;
        int lastIndex = _keys.Count - 1;

        for (int i = lastIndex; i > 0; i--)
        {
            Vector3 d0 = ProjectToSweepPlane(_keys[Mathf.Min(i + 1, lastIndex)].Direction, axis);
            Vector3 d1 = ProjectToSweepPlane(_keys[i].Direction, axis);
            Vector3 d2 = ProjectToSweepPlane(_keys[i - 1].Direction, axis);
            Vector3 d3 = ProjectToSweepPlane(_keys[Mathf.Max(i - 2, 0)].Direction, axis);

            int subdivisions = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(d1, d2) / _segmentAngle), 1, _maxSubdivisions);

            for (int step = 0; step < subdivisions; step++)
            {
                float ratio = (float)step / subdivisions;
                _points.Add(new TrailKey(
                    Vector3.Lerp(_keys[i].Pivot, _keys[i - 1].Pivot, ratio),
                    CatmullRom(d0, d1, d2, d3, ratio).normalized,
                    Mathf.Lerp(_keys[i].Time, _keys[i - 1].Time, ratio)
                ));
            }
        }

        _points.Add(new TrailKey(_keys[0].Pivot, ProjectToSweepPlane(_keys[0].Direction, axis), _keys[0].Time));
    }

    // 칼끝 궤적(바깥 가장자리)을 따라 잰 거리로 각 점의 위치를 머리 0 ~ 꼬리 1로 정규화한다.
    // 나이(시간)와 달리 휘두르는 도중이든 끝난 뒤든 띠의 양 끝이 항상 0과 1이 된다
    private void BuildTrailPositions()
    {
        _trailPositions.Clear();
        _trailPositions.Add(0f);

        float total = 0f;

        for (int i = 1; i < _points.Count; i++)
        {
            Vector3 previous = _points[i - 1].Pivot + _points[i - 1].Direction * _data.Radius;
            Vector3 current = _points[i].Pivot + _points[i].Direction * _data.Radius;
            total += Vector3.Distance(previous, current);
            _trailPositions.Add(total);
        }

        if (total <= Mathf.Epsilon) return;

        for (int i = 1; i < _trailPositions.Count; i++)
        {
            _trailPositions[i] /= total;
        }
    }

    private Vector3 ProjectToSweepPlane(Vector3 direction, Vector3 axis)
    {
        if (axis == Vector3.zero) return direction;

        Vector3 planar = direction - axis * Vector3.Dot(direction, axis);
        if (planar.sqrMagnitude <= Mathf.Epsilon) return direction;

        return Vector3.Slerp(direction, planar.normalized, _planeLock).normalized;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        return CatmullRomHalf * (
            2f * p1
            + (p2 - p0) * t
            + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
            + (3f * p1 - p0 - 3f * p2 + p3) * t3
        );
    }

    private Vector3 GetPivot()
    {
        return _owner.TransformPoint(_data.PivotOffset);
    }

    private Vector3 GetBladeDirection(Vector3 pivot)
    {
        Vector3 toTip = _bladeTip.position - pivot;
        return toTip.sqrMagnitude > Mathf.Epsilon ? toTip.normalized : _owner.forward;
    }

    private Vector3 GetArcDirection(float angle)
    {
        return _arcRotation * (Quaternion.Euler(0f, angle, 0f) * Vector3.forward);
    }
}
