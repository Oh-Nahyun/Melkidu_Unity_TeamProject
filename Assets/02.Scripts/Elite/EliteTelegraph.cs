using UnityEngine;
using UnityEngine.Rendering;

// 엘리트 공격 예고(텔레그래프).
// 실제 판정(EliteAttack.AttackData)과 같은 위치/크기의 도형을 지면에 그린다.
// - 원형 공격 : 정면 또는 자신 주변의 원
// - 검기 공격 : 정면으로 뻗는 직선 레인
// - 테두리: 처음부터 최종 크기로 표시 (맞는 범위)
// - 안쪽 원판/레인: 예고 시간 동안 차오른다 (다 차면 공격 모션이 시작된다)
// - 타격 순간(AnimEvent_HitOn): 테두리가 한 번 퍼지며 번쩍인다 (다단 히트는 횟수만큼)
// 메시와 재질을 런타임에 만들기 때문에 에셋 작업이 필요 없다.
public class EliteTelegraph : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [Header("색")]
    [Tooltip("패링 가능한 공격의 색 (금색 계열).")]
    [SerializeField] private Color _parryableColor = new Color(1f, 0.78f, 0.3f, 1f);

    [Tooltip("패링 불가 공격의 색 (적색 계열). '막지 말고 피하라'는 뜻으로 쓴다.")]
    [SerializeField] private Color _dangerColor = new Color(1f, 0.22f, 0.18f, 1f);

    [Header("모양")]
    [Tooltip("지면에서 띄우는 높이. z-fighting 방지용.")]
    [SerializeField] private float _groundOffset = 0.03f;

    [Tooltip("원을 구성하는 선분 수.")]
    [SerializeField, Range(12, 128)] private int _segments = 64;

    [Tooltip("테두리 두께 (반지름 대비 비율).")]
    [SerializeField, Range(0.01f, 0.3f)] private float _edgeWidth = 0.05f;

    [Tooltip("안쪽 원판/레인 불투명도.")]
    [SerializeField, Range(0f, 1f)] private float _fillAlpha = 0.18f;

    [Tooltip("테두리 불투명도.")]
    [SerializeField, Range(0f, 1f)] private float _edgeAlpha = 0.95f;

    [Tooltip("타격 순간 퍼지는 테두리의 불투명도.")]
    [SerializeField, Range(0f, 1f)] private float _pulseAlpha = 0.8f;

    [Tooltip("타격 순간 테두리가 퍼지는 거리 (반지름 대비 비율).")]
    [SerializeField, Range(0f, 1f)] private float _pulseSpread = 0.18f;

    [Tooltip("타격 펄스 지속 시간 (초).")]
    [SerializeField] private float _pulseDuration = 0.18f;

    [Tooltip("마지막 타격 후 표시가 사라지기 시작할 때까지의 시간 (초).")]
    [SerializeField] private float _lingerAfterHit = 0.35f;

    [Tooltip("사라지는 시간 (초).")]
    [SerializeField] private float _fadeDuration = 0.2f;

    [Header("셰이더")]
    [Tooltip("비워두면 URP Unlit 을 찾아서 쓴다.")]
    [SerializeField] private Shader _shader;

    private Transform _root;
    private Transform _edgeTransform;
    private Transform _fillTransform;
    private Transform _pulseTransform;
    private Material _edgeMaterial;
    private Material _fillMaterial;
    private Material _pulseMaterial;

    private Mesh _ringMesh;
    private Mesh _discMesh;
    private Mesh _laneMesh;
    private Mesh _laneFrameMesh;

    private EliteAttack.AttackShape _shape;
    private Color _color;
    private float _radius;
    private float _distance;
    private float _length;

    private float _charge01;
    private float _chargeDuration;
    private float _pulse01;
    private float _linger;
    private float _fade01 = 1f;
    private bool _visible;
    private bool _impacted;
    private bool _fading;

    public bool IsShowing => _visible;

    // 공격 데이터를 받아 예고를 시작한다. chargeDuration 동안 표시가 차오른다.
    public void Begin(EliteAttack.AttackData attack, float chargeDuration)
    {
        if (attack == null)
        {
            return;
        }

        EnsureCreated();

        if (_root == null)
        {
            return;
        }

        _shape = attack.Shape == EliteAttack.AttackShape.Unset
            ? EliteAttack.AttackShape.ForwardCircle
            : attack.Shape;
        _distance = _shape == EliteAttack.AttackShape.AroundSelf ? 0f : attack.Distance;
        _radius = Mathf.Max(0.1f, attack.Radius);
        _length = Mathf.Max(0.5f, attack.ProjectileRange);
        _color = attack.Parryable ? _parryableColor : _dangerColor;

        _charge01 = 0f;
        _chargeDuration = Mathf.Max(0.01f, chargeDuration);
        _pulse01 = 0f;
        _linger = 0f;
        _fade01 = 1f;
        _impacted = false;
        _fading = false;
        _visible = true;

        _root.gameObject.SetActive(true);
        SelectMeshes();
        RefreshTransform();
        ApplyVisuals();
    }

    // 애니메이션 이벤트(AnimEvent_HitOn)에서 호출. 타격 순간을 표시한다.
    public void Impact()
    {
        if (!_visible)
        {
            return;
        }

        _charge01 = 1f;
        _pulse01 = 1f;
        _linger = _lingerAfterHit;
        _impacted = true;
        _fading = false;
        _fade01 = 1f;

        ApplyVisuals();
    }

    // 공격이 끝났을 때. 서서히 사라진다.
    public void End()
    {
        if (!_visible || _fading)
        {
            return;
        }

        _fading = true;
    }

    // 피격/그로기/사망 등으로 예고 자체가 취소됐을 때. 즉시 숨긴다.
    public void Cancel()
    {
        Hide();
    }

    private void OnDestroy()
    {
        if (_ringMesh != null)
        {
            Destroy(_ringMesh);
        }

        if (_discMesh != null)
        {
            Destroy(_discMesh);
        }

        if (_laneMesh != null)
        {
            Destroy(_laneMesh);
        }

        if (_laneFrameMesh != null)
        {
            Destroy(_laneFrameMesh);
        }

        if (_edgeMaterial != null)
        {
            Destroy(_edgeMaterial);
        }

        if (_fillMaterial != null)
        {
            Destroy(_fillMaterial);
        }

        if (_pulseMaterial != null)
        {
            Destroy(_pulseMaterial);
        }
    }

    private void LateUpdate()
    {
        if (!_visible)
        {
            return;
        }

        RefreshTransform();
        TickTimers();

        if (!_visible)
        {
            return;
        }

        ApplyVisuals();
    }

    private void TickTimers()
    {
        float deltaTime = Time.deltaTime;

        if (_fading)
        {
            _fade01 -= deltaTime / Mathf.Max(0.01f, _fadeDuration);

            if (_fade01 <= 0f)
            {
                Hide();
            }

            return;
        }

        if (_charge01 < 1f)
        {
            _charge01 = Mathf.Min(1f, _charge01 + deltaTime / _chargeDuration);
        }

        if (_pulse01 > 0f)
        {
            _pulse01 = Mathf.Max(0f, _pulse01 - deltaTime / Mathf.Max(0.01f, _pulseDuration));
        }

        // 타격이 한 번이라도 들어갔으면 마지막 타격 뒤 일정 시간이 지나 사라진다.
        if (_impacted)
        {
            _linger -= deltaTime;

            if (_linger <= 0f)
            {
                _fading = true;
            }
        }
    }

    private void RefreshTransform()
    {
        if (_root == null)
        {
            return;
        }

        _root.position = transform.position + Vector3.up * _groundOffset + transform.forward * _distance;

        // 원은 회전해도 모양이 같고, 레인은 이 회전으로 정면을 향한다.
        _root.rotation = transform.rotation;
    }

    private void ApplyVisuals()
    {
        if (_root == null)
        {
            return;
        }

        float fade = Mathf.Clamp01(_fade01);

        if (_shape == EliteAttack.AttackShape.Projectile)
        {
            ApplyLaneVisuals();
        }
        else
        {
            ApplyCircleVisuals();
        }

        Color edge = _color;
        edge.a = _edgeAlpha * fade;
        _edgeMaterial.SetColor(BaseColorId, edge);

        Color fill = _color;
        fill.a = _fillAlpha * fade;
        _fillMaterial.SetColor(BaseColorId, fill);

        var pulse = Color.Lerp(_color, Color.white, 0.55f);
        pulse.a = _pulseAlpha * _pulse01 * fade;
        _pulseMaterial.SetColor(BaseColorId, pulse);
    }

    private void ApplyCircleVisuals()
    {
        float fillScale = _radius * Mathf.Clamp01(_charge01);
        float pulseScale = _radius * Mathf.Lerp(1f, 1f + _pulseSpread, 1f - _pulse01);

        _edgeTransform.localScale = new Vector3(_radius, 1f, _radius);
        _fillTransform.localScale = new Vector3(fillScale, 1f, fillScale);
        _pulseTransform.localScale = new Vector3(pulseScale, 1f, pulseScale);
    }

    private void ApplyLaneVisuals()
    {
        float width = _radius * 2f;
        float fillLength = Mathf.Max(0.01f, _length * Mathf.Clamp01(_charge01));
        float pulseWidth = width * Mathf.Lerp(1f, 1f + _pulseSpread, 1f - _pulse01);

        _edgeTransform.localScale = new Vector3(width, 1f, _length);
        _fillTransform.localScale = new Vector3(width, 1f, fillLength);
        _pulseTransform.localScale = new Vector3(pulseWidth, 1f, _length);
    }

    private void Hide()
    {
        _visible = false;
        _impacted = false;
        _fading = false;
        _pulse01 = 0f;
        _fade01 = 1f;

        if (_root != null)
        {
            _root.gameObject.SetActive(false);
        }
    }

    private void SelectMeshes()
    {
        bool lane = _shape == EliteAttack.AttackShape.Projectile;

        _edgeTransform.GetComponent<MeshFilter>().sharedMesh = lane ? _laneFrameMesh : _ringMesh;
        _fillTransform.GetComponent<MeshFilter>().sharedMesh = lane ? _laneMesh : _discMesh;
        _pulseTransform.GetComponent<MeshFilter>().sharedMesh = lane ? _laneFrameMesh : _ringMesh;
    }

    private void EnsureCreated()
    {
        if (_root != null)
        {
            return;
        }

        Shader shader = _shader != null ? _shader : Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
        {
            Debug.LogWarning("[EliteTelegraph] URP Unlit 셰이더를 찾지 못해 예고 표시를 만들 수 없습니다.", this);
            return;
        }

        var rootObject = new GameObject("EliteTelegraph (Runtime)");
        _root = rootObject.transform;
        _root.SetParent(transform, false);

        _ringMesh = EliteTelegraphMesh.CreateRing(_segments, 1f - _edgeWidth, 1f);
        _discMesh = EliteTelegraphMesh.CreateDisc(_segments);
        _laneMesh = EliteTelegraphMesh.CreateLane();
        _laneFrameMesh = EliteTelegraphMesh.CreateLaneFrame(_edgeWidth);

        _edgeTransform = CreateRenderer("Edge", _ringMesh, shader, out _edgeMaterial);
        _fillTransform = CreateRenderer("Fill", _discMesh, shader, out _fillMaterial);
        _pulseTransform = CreateRenderer("Pulse", _ringMesh, shader, out _pulseMaterial);

        // 원판이 테두리 위에 겹쳐 그려지지 않게 살짝 내린다.
        _fillTransform.localPosition = new Vector3(0f, -0.002f, 0f);

        _edgeTransform.GetComponent<MeshRenderer>().sortingOrder = 1;
        _fillTransform.GetComponent<MeshRenderer>().sortingOrder = 0;
        _pulseTransform.GetComponent<MeshRenderer>().sortingOrder = 2;

        _root.gameObject.SetActive(false);
    }

    private Transform CreateRenderer(string name, Mesh mesh, Shader shader, out Material material)
    {
        var childObject = new GameObject(name);
        Transform child = childObject.transform;
        child.SetParent(_root, false);

        MeshFilter filter = childObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer meshRenderer = childObject.AddComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        material = EliteEffectMaterial.CreateTransparent(shader, "EliteTelegraph (Runtime)", false);
        meshRenderer.sharedMaterial = material;

        return child;
    }
}
