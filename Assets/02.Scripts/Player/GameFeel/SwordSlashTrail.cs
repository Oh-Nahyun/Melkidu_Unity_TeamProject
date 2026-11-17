using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class SwordSlashTrail : MonoBehaviour
{
    [SerializeField] private float _segmentAngle = 2f;
    [SerializeField] private int _maxStepsPerFrame = 32;
    [SerializeField] private float _directionSharpness = 30f;
    [SerializeField] private AnimationCurve _widthOverLength = AnimationCurve.EaseInOut(0f, 1f, 1f, 0.5f);

    private const int MinSampleCount = 2;

    private readonly struct TrailSample
    {
        public readonly Vector3 Pivot;
        public readonly Vector3 Direction;
        public readonly float Time;

        public TrailSample(Vector3 pivot, Vector3 direction, float time)
        {
            Pivot = pivot;
            Direction = direction;
            Time = time;
        }
    }

    private readonly List<TrailSample> _samples = new List<TrailSample>();
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector2> _uvs = new List<Vector2>();
    private readonly List<Color> _colors = new List<Color>();
    private readonly List<int> _triangles = new List<int>();

    private Mesh _mesh;
    private Transform _bladeTip;
    private Transform _owner;
    private SlashTrailData _data;
    private Vector3 _smoothedDirection;
    private float _emitEndTime;
    private bool _isPlaying;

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
        _emitEndTime = Time.time + data.EmitDuration;

        Vector3 pivot = GetPivot();
        _smoothedDirection = GetBladeDirection(pivot);
        _samples.Add(new TrailSample(pivot, _smoothedDirection, Time.time));
        _isPlaying = true;
    }

    private void LateUpdate()
    {
        if (!_isPlaying) return;

        float now = Time.time;
        bool isEmitting = now <= _emitEndTime && _bladeTip != null && _owner != null;

        if (isEmitting) Emit(now);

        RemoveExpiredSamples(now);

        if (!isEmitting && _samples.Count == 0)
        {
            Destroy(gameObject);
            return;
        }

        BuildMesh(now);
    }

    private void Emit(float now)
    {
        Vector3 pivot = GetPivot();
        Vector3 rawDirection = GetBladeDirection(pivot);
        float blend = 1f - Mathf.Exp(-_directionSharpness * Time.deltaTime);
        _smoothedDirection = Vector3.Slerp(_smoothedDirection, rawDirection, blend).normalized;

        if (_samples.Count == 0)
        {
            _samples.Add(new TrailSample(pivot, _smoothedDirection, now));
            return;
        }

        TrailSample last = _samples[_samples.Count - 1];
        float angle = Vector3.Angle(last.Direction, _smoothedDirection);
        int stepCount = Mathf.Clamp(Mathf.CeilToInt(angle / _segmentAngle), 1, _maxStepsPerFrame);

        for (int i = 1; i <= stepCount; i++)
        {
            float ratio = (float)i / stepCount;
            _samples.Add(new TrailSample(
                Vector3.Lerp(last.Pivot, pivot, ratio),
                Vector3.Slerp(last.Direction, _smoothedDirection, ratio),
                Mathf.Lerp(last.Time, now, ratio)
            ));
        }
    }

    private void RemoveExpiredSamples(float now)
    {
        int expiredCount = 0;

        while (expiredCount < _samples.Count && now - _samples[expiredCount].Time > _data.Lifetime)
        {
            expiredCount++;
        }

        if (expiredCount > 0) _samples.RemoveRange(0, expiredCount);
    }

    private void BuildMesh(float now)
    {
        _mesh.Clear();

        if (_samples.Count < MinSampleCount) return;

        _vertices.Clear();
        _uvs.Clear();
        _colors.Clear();
        _triangles.Clear();

        for (int i = _samples.Count - 1; i >= 0; i--)
        {
            TrailSample sample = _samples[i];
            float age = Mathf.Clamp01((now - sample.Time) / _data.Lifetime);
            float width = Mathf.Min(_data.Width * _widthOverLength.Evaluate(age), _data.Radius);

            _vertices.Add(sample.Pivot + sample.Direction * (_data.Radius - width));
            _vertices.Add(sample.Pivot + sample.Direction * _data.Radius);

            _uvs.Add(new Vector2(age, 0f));
            _uvs.Add(new Vector2(age, 1f));

            _colors.Add(Color.white);
            _colors.Add(Color.white);
        }

        for (int i = 0; i < _samples.Count - 1; i++)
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

    private Vector3 GetPivot()
    {
        return _owner.TransformPoint(_data.PivotOffset);
    }

    private Vector3 GetBladeDirection(Vector3 pivot)
    {
        Vector3 toTip = _bladeTip.position - pivot;
        return toTip.sqrMagnitude > Mathf.Epsilon ? toTip.normalized : _owner.forward;
    }
}
