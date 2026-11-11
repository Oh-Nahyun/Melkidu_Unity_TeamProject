using UnityEngine;

// 엘리트 공격 예고(텔레그래프).
// 실제 판정(EliteAttack.AttackData)과 같은 위치/크기의 도형을 지면에 그린다.
// 시간 경과에 따른 충전/펄스/페이드 수치 계산을 담당하고, 렌더링은 EliteTelegraphRenderer 에 위임한다.
public class EliteTelegraph : MonoBehaviour
{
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

    private readonly EliteTelegraphRenderer _renderer = new EliteTelegraphRenderer();

    private Color _color;
    private float _charge01;
    private float _chargeDuration;
    private float _pulse01;
    private float _linger;
    private float _fade01 = 1f;
    private bool _visible;
    private bool _impacted;
    private bool _fading;

    public bool IsShowing => _visible;

    public void Begin(EliteAttack.AttackData attack, float chargeDuration)
    {
        if (attack == null)
        {
            return;
        }

        _renderer.EnsureCreated(transform, _shader, _segments, _edgeWidth);
        if (!_renderer.IsCreated)
        {
            return;
        }

        EliteAttack.AttackShape shape = attack.Shape == EliteAttack.AttackShape.Unset
            ? EliteAttack.AttackShape.ForwardCircle
            : attack.Shape;
        float distance = shape == EliteAttack.AttackShape.AroundSelf ? 0f : attack.Distance;
        float radius = Mathf.Max(0.1f, attack.Radius);
        float length = Mathf.Max(0.5f, attack.ProjectileRange);
        _color = attack.Parryable ? _parryableColor : _dangerColor;

        _charge01 = 0f;
        _chargeDuration = Mathf.Max(0.01f, chargeDuration);
        _pulse01 = 0f;
        _linger = 0f;
        _fade01 = 1f;
        _impacted = false;
        _fading = false;
        _visible = true;

        _renderer.Setup(shape, radius, distance, length);
        RefreshTransform();
        ApplyVisuals();
    }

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

    public void End()
    {
        if (!_visible || _fading)
        {
            return;
        }

        _fading = true;
    }

    public void Cancel()
    {
        Hide();
    }

    private void OnDestroy()
    {
        _renderer.Destroy();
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
        _renderer.RefreshTransform(transform.position, transform.forward, transform.rotation, _groundOffset);
    }

    private void ApplyVisuals()
    {
        _renderer.ApplyVisuals(
            _color, _edgeAlpha, _fillAlpha, _pulseAlpha, _pulseSpread, _charge01, _pulse01, _fade01);
    }

    private void Hide()
    {
        _visible = false;
        _impacted = false;
        _fading = false;
        _pulse01 = 0f;
        _fade01 = 1f;

        _renderer.SetActive(false);
    }
}
