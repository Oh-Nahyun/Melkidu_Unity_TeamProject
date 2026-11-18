using UnityEngine;

// 그로기 이펙트(VFX_NormalMonsterGroggy)의 룬 문자를 기울어진 타원 궤도로 공전시킨다.
// 궤도의 기울기는 이 컴포넌트가 붙은 오브젝트의 회전으로 정하고, 궤도 선(LineRenderer)도 같은 타원으로 그린다.
// 룬은 늘 카메라를 바라본다. 룬 문자는 가로로 나란한 아틀라스 한 장에서 룬마다 다른 칸을 잘라 쓴다.
// 나타날 때는 궤도가 작은 크기에서 살짝 튀어 오르듯 커지며 밝아지고,
// 사라질 때는 궤도가 줄어들며 어두워진다. 연기·불씨는 새로 나오지 않고 이미 나온 것만 흩어진다.
public class NormalMonsterGroggyRuneOrbit : MonoBehaviour
{
    // 한 바퀴를 360도로 본다.
    private const float FullCircleDegrees = 360f;

    // 나타날 때 크기가 목표를 살짝 넘었다 돌아오는 정도(EaseOutBack 계수).
    private const float AppearOvershoot = 1.70158f;

    // 룬 색에 투명도를 곱해 넣는 셰이더 속성(URP Particles/Unlit).
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Tooltip("궤도를 도는 룬. 같은 간격으로 배치한다")]
    [SerializeField]
    private Transform[] _runes;

    [Tooltip("룬 문자 아틀라스의 가로 칸 수. 룬마다 순서대로 한 칸씩 쓴다")]
    [SerializeField, Min(1)]
    private int _atlasColumns = 3;

    [Tooltip("궤도 선. 비워 두면 선을 그리지 않는다")]
    [SerializeField]
    private LineRenderer[] _orbitLines;

    [Tooltip("궤도 선을 이루는 점 수")]
    [SerializeField, Min(8)]
    private int _orbitLineSegments = 64;

    [Tooltip("타원 궤도의 가로 반지름(로컬 X)")]
    [SerializeField, Min(0f)]
    private float _radiusX = 0.75f;

    [Tooltip("타원 궤도의 세로 반지름(로컬 Z)")]
    [SerializeField, Min(0f)]
    private float _radiusZ = 0.55f;

    [Tooltip("공전 속도(도/초)")]
    [SerializeField]
    private float _angularSpeed = 120f;

    [Tooltip("룬 크기가 커졌다 작아지는 비율. 0이면 크기가 변하지 않는다")]
    [SerializeField, Range(0f, 0.5f)]
    private float _pulseAmount = 0.06f;

    [Tooltip("룬 크기가 커졌다 작아지는 속도(회/초)")]
    [SerializeField, Min(0f)]
    private float _pulseFrequency = 1.5f;

    [Header("나타나기·사라지기")]

    [Tooltip("나타나는 데 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)]
    private float _appearDuration = 0.3f;

    [Tooltip("사라지는 데 걸리는 시간(초). 연기·불씨는 이 뒤에도 남은 수명만큼 흩어진다")]
    [SerializeField, Min(0.01f)]
    private float _disappearDuration = 0.35f;

    [Tooltip("나타나기 시작할 때 궤도 크기 비율")]
    [SerializeField, Range(0f, 1f)]
    private float _appearStartScale = 0.3f;

    [Tooltip("다 사라졌을 때 궤도 크기 비율")]
    [SerializeField, Range(0f, 1f)]
    private float _disappearEndScale = 0.5f;

    private Vector3[] _runeBaseScales;
    private Renderer[] _runeRenderers;
    private Color _runeBaseColor = Color.white;
    private Color[] _lineBaseColors;
    private ParticleSystem[] _particles;
    private MaterialPropertyBlock _propertyBlock;
    private Vector3 _baseScale;

    // 룬마다 아틀라스 칸에 맞춰 UV를 바꾼 메시. 이 컴포넌트가 만들었으므로 파괴될 때 함께 지운다.
    private Mesh[] _runeMeshes;

    private Camera _camera;
    private float _angle;

    // 0이면 완전히 사라진 상태, 1이면 다 나타난 상태.
    private float _visibility;
    private bool _isAppearing;

    // 사라지기가 끝나고 연기·불씨도 다 흩어졌으면 true. 이때 이펙트를 꺼도 끊겨 보이지 않는다.
    public bool IsFinished => !_isAppearing && _visibility <= 0f && !IsAnyParticleAlive();

    private void Awake()
    {
        _baseScale = transform.localScale;
        _propertyBlock = new MaterialPropertyBlock();
        _particles = GetComponentsInChildren<ParticleSystem>(true);
        CacheRunes();
        CacheLineColors();
        ApplyAtlasTiles();
        BuildOrbitLines();
    }

    private void OnDestroy()
    {
        if (_runeMeshes == null)
            return;

        foreach (Mesh mesh in _runeMeshes)
        {
            if (mesh != null)
            {
                Destroy(mesh);
            }
        }
    }

    // 켤 때마다 보이지 않는 상태에서 같은 자리부터 시작한다. Appear를 불러야 나타난다.
    private void OnEnable()
    {
        _angle = 0f;
        _visibility = 0f;
        _isAppearing = false;
        _camera = Camera.main;
        SetParticlesEmitting(false, true);
        ApplyVisibility();
        UpdateRunes(0f);
    }

    private void LateUpdate()
    {
        float duration = _isAppearing ? _appearDuration : _disappearDuration;
        _visibility = Mathf.MoveTowards(_visibility, _isAppearing ? 1f : 0f, Time.deltaTime / duration);
        _angle += _angularSpeed * Time.deltaTime;

        ApplyVisibility();
        UpdateRunes(Time.time);
    }

    // 나타나기 시작한다. 사라지는 중에 부르면 그 자리에서 다시 커진다.
    public void Appear()
    {
        _isAppearing = true;
        SetParticlesEmitting(true, false);
    }

    // 사라지기 시작한다. 연기·불씨는 더 나오지 않고 이미 나온 것만 남은 수명 동안 흩어진다.
    public void Disappear()
    {
        _isAppearing = false;
        SetParticlesEmitting(false, false);
    }

    // 지금 보이는 정도에 맞춰 궤도 크기와 룬·선의 투명도를 바꾼다.
    private void ApplyVisibility()
    {
        float scale = _isAppearing
            ? Mathf.LerpUnclamped(_appearStartScale, 1f, EaseOutBack(_visibility))
            : Mathf.Lerp(_disappearEndScale, 1f, Mathf.SmoothStep(0f, 1f, _visibility));
        transform.localScale = _baseScale * scale;

        Color runeColor = _runeBaseColor;
        runeColor.a *= _visibility;
        _propertyBlock.SetColor(BaseColorId, runeColor);
        foreach (Renderer runeRenderer in _runeRenderers)
        {
            if (runeRenderer != null)
            {
                runeRenderer.SetPropertyBlock(_propertyBlock);
            }
        }

        for (int i = 0; i < _lineBaseColors.Length; i++)
        {
            if (_orbitLines[i] == null)
                continue;

            Color lineColor = _lineBaseColors[i];
            lineColor.a *= _visibility;
            _orbitLines[i].startColor = lineColor;
            _orbitLines[i].endColor = lineColor;
        }
    }

    private void UpdateRunes(float time)
    {
        if (_runes == null || _runes.Length == 0)
            return;

        float step = FullCircleDegrees / _runes.Length;
        float pulse = 1f + _pulseAmount * Mathf.Sin(time * _pulseFrequency * 2f * Mathf.PI);
        for (int i = 0; i < _runes.Length; i++)
        {
            Transform rune = _runes[i];
            if (rune == null)
                continue;

            rune.localPosition = GetOrbitPoint((_angle + step * i) * Mathf.Deg2Rad);
            rune.localScale = _runeBaseScales[i] * pulse;
            if (_camera != null)
            {
                rune.rotation = _camera.transform.rotation;
            }
        }
    }

    private Vector3 GetOrbitPoint(float radian)
    {
        return new Vector3(Mathf.Cos(radian) * _radiusX, 0f, Mathf.Sin(radian) * _radiusZ);
    }

    // 0→1로 가며 목표를 살짝 넘었다가 1에 멈춘다.
    private static float EaseOutBack(float t)
    {
        float overshoot = AppearOvershoot + 1f;
        float x = t - 1f;
        return 1f + overshoot * x * x * x + AppearOvershoot * x * x;
    }

    private void SetParticlesEmitting(bool isEmitting, bool clear)
    {
        foreach (ParticleSystem particle in _particles)
        {
            if (isEmitting)
            {
                particle.Play(false);
            }
            else
            {
                particle.Stop(false, clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    private bool IsAnyParticleAlive()
    {
        foreach (ParticleSystem particle in _particles)
        {
            if (particle.IsAlive(false))
                return true;
        }

        return false;
    }

    private void CacheRunes()
    {
        int count = _runes == null ? 0 : _runes.Length;
        _runeBaseScales = new Vector3[count];
        _runeRenderers = new Renderer[count];
        for (int i = 0; i < count; i++)
        {
            if (_runes[i] == null)
            {
                _runeBaseScales[i] = Vector3.one;
                continue;
            }

            _runeBaseScales[i] = _runes[i].localScale;
            _runeRenderers[i] = _runes[i].GetComponent<Renderer>();
        }

        // 룬은 머티리얼 하나를 같이 쓰므로 첫 룬의 색을 기준으로 삼는다.
        foreach (Renderer runeRenderer in _runeRenderers)
        {
            if (runeRenderer != null && runeRenderer.sharedMaterial != null && runeRenderer.sharedMaterial.HasProperty(BaseColorId))
            {
                _runeBaseColor = runeRenderer.sharedMaterial.GetColor(BaseColorId);
                break;
            }
        }
    }

    private void CacheLineColors()
    {
        if (_orbitLines == null)
        {
            _orbitLines = new LineRenderer[0];
        }

        _lineBaseColors = new Color[_orbitLines.Length];
        for (int i = 0; i < _orbitLines.Length; i++)
        {
            _lineBaseColors[i] = _orbitLines[i] != null ? _orbitLines[i].startColor : Color.clear;
        }
    }

    // 룬마다 아틀라스의 다른 칸을 보이게 한다. 머티리얼은 하나만 쓰고 메시 UV로 칸을 고른다.
    // URP 파티클 셰이더는 텍스처 타일링·오프셋을 쓰지 않아서 머티리얼 값으로는 칸을 고를 수 없다.
    private void ApplyAtlasTiles()
    {
        if (_runes == null)
            return;

        _runeMeshes = new Mesh[_runes.Length];
        float tileWidth = 1f / _atlasColumns;
        for (int i = 0; i < _runes.Length; i++)
        {
            if (_runes[i] == null || !_runes[i].TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                continue;

            Mesh mesh = Instantiate(filter.sharedMesh);
            Vector2[] uvs = mesh.uv;
            float offset = tileWidth * (i % _atlasColumns);
            for (int v = 0; v < uvs.Length; v++)
            {
                uvs[v].x = offset + uvs[v].x * tileWidth;
            }

            mesh.uv = uvs;
            filter.sharedMesh = mesh;
            _runeMeshes[i] = mesh;
        }
    }

    // 궤도 선을 룬이 도는 타원과 같은 모양으로 그린다.
    private void BuildOrbitLines()
    {
        var points = new Vector3[_orbitLineSegments];
        for (int i = 0; i < _orbitLineSegments; i++)
        {
            points[i] = GetOrbitPoint(2f * Mathf.PI * i / _orbitLineSegments);
        }

        foreach (LineRenderer line in _orbitLines)
        {
            if (line == null)
                continue;

            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = points.Length;
            line.SetPositions(points);
        }
    }
}
