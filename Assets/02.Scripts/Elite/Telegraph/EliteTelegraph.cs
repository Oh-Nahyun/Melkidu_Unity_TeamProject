using System;
using UnityEngine;
using UnityEngine.Serialization;

// 엘리트 공격 예고. 실제 판정과 같은 도형을 지면에 그리고, 렌더링은 EliteTelegraphRenderer 에 맡긴다.
public class EliteTelegraph : MonoBehaviour
{
    // 콤보 타격 간격 중 사라져 있는 시간의 최대 비율. 나머지 시간은 다음 예고가 차오르는 데 쓴다.
    private const float MaxHideRatio = 0.5f;

    [Header("색")]
    [Tooltip("일반 공격의 색 (금색 계열).")]
    [FormerlySerializedAs("_parryableColor")]
    [SerializeField] private Color _normalColor = new Color(1f, 0.78f, 0.3f, 1f);

    [Tooltip("강 공격(대시 무적 불가)의 색 (적색 계열). 대시로 피할 수 없으니 패링하거나 범위 밖으로 벗어나야 한다.")]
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

    [Tooltip("콤보 공격에서 타격 후 예고가 사라졌다가 다음 타격 예고로 다시 나타나기까지의 시간 (초).")]
    [SerializeField] private float _comboHideDuration = 0.15f;

    [Header("셰이더")]
    [Tooltip("비워두면 URP Unlit 을 찾아서 쓴다.")]
    [SerializeField] private Shader _shader;

    private readonly EliteTelegraphRenderer _renderer = new EliteTelegraphRenderer();

    private EliteRig _rig;
    private Color _color;
    private float _charge01;
    private float _chargeDuration;
    private float _pulse01;
    private float _linger;
    private float _fade01 = 1f;
    private bool _visible;
    private bool _impacted;
    private bool _fading;

    private float _rechargeGap;
    private float _rechargeElapsed;
    private float _nextChargeDuration;
    private bool _isWaitingRecharge;

    public bool IsShowing => _visible;

    // 모든 엘리트의 바닥 예고를 한꺼번에 켜고 끈다. 끄면 판정·무기 번쩍임은 그대로 두고 바닥 표시만 그리지 않는다.
    // 에디터에서는 Tools > Elite > 바닥 예고 표시 메뉴가 바꾼다.
    public static bool IsGroundTelegraphEnabled { get; private set; } = true;

    // 바닥 예고 일괄 설정이 바뀌었을 때. 이미 그리고 있던 예고를 바로 지우기 위해 각 엘리트가 구독한다.
    private static event Action GroundTelegraphToggled;

    public static void SetGroundTelegraphEnabled(bool isEnabled)
    {
        if (IsGroundTelegraphEnabled == isEnabled)
        {
            return;
        }

        IsGroundTelegraphEnabled = isEnabled;
        GroundTelegraphToggled?.Invoke();
    }

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
    }

    private void OnEnable()
    {
        GroundTelegraphToggled += OnGroundTelegraphToggled;
    }

    private void OnDisable()
    {
        GroundTelegraphToggled -= OnGroundTelegraphToggled;
    }

    private void OnGroundTelegraphToggled()
    {
        if (!IsGroundTelegraphEnabled && _visible)
        {
            Hide();
        }
    }

    public void Begin(EliteAttackData attack, float chargeDuration)
    {
        if (attack == null)
        {
            return;
        }

        // 바닥 예고를 그리지 않는 공격이거나 일괄로 꺼 두었으면, 이전 공격의 예고가 이번 타격에 반응하지 않게 지운다.
        if (!attack.UsesGroundTelegraph || !IsGroundTelegraphEnabled)
        {
            if (_visible)
            {
                Hide();
            }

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

        if (EliteAttackHitbox.IsLane(attack))
        {
            shape = EliteAttack.AttackShape.Projectile;
        }
        float distance = shape == EliteAttack.AttackShape.AroundSelf ? 0f : attack.Distance;
        float radius = Mathf.Max(0.1f, attack.Radius);
        float length = Mathf.Max(0.5f, attack.ProjectileRange);
        _color = attack.UsesDangerWarning ? _dangerColor : _normalColor;

        _charge01 = 0f;
        _chargeDuration = Mathf.Max(0.01f, chargeDuration);
        _pulse01 = 0f;
        _linger = 0f;
        _fade01 = 1f;
        _impacted = false;
        _fading = false;
        _isWaitingRecharge = false;
        _visible = true;

        _renderer.Setup(shape, radius, distance, length, attack.FanAngle);
        RefreshTransform();
        ApplyVisuals();
    }

    // nextHitDelay 가 0보다 크면 콤보의 다음 타격 시점까지 사라졌다가 다시 차오른다.
    public void Impact(float nextHitDelay = 0f)
    {
        if (!_visible)
        {
            return;
        }

        _charge01 = 1f;
        _pulse01 = 1f;
        _fading = false;
        _fade01 = 1f;

        if (nextHitDelay > 0f)
        {
            _impacted = false;
            _isWaitingRecharge = true;
            _rechargeElapsed = 0f;
            _rechargeGap = Mathf.Min(Mathf.Max(0.01f, _comboHideDuration), nextHitDelay * MaxHideRatio);
            _nextChargeDuration = nextHitDelay - _rechargeGap;
        }
        else
        {
            _isWaitingRecharge = false;
            _linger = _lingerAfterHit;
            _impacted = true;
        }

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

        if (_pulse01 > 0f)
        {
            _pulse01 = Mathf.Max(0f, _pulse01 - deltaTime / Mathf.Max(0.01f, _pulseDuration));
        }

        if (_isWaitingRecharge)
        {
            TickRecharge(deltaTime);
            return;
        }

        if (_charge01 < 1f)
        {
            _charge01 = Mathf.Min(1f, _charge01 + deltaTime / _chargeDuration);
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

    private void TickRecharge(float deltaTime)
    {
        _rechargeElapsed += deltaTime;
        _fade01 = 1f - Mathf.Clamp01(_rechargeElapsed / _rechargeGap);

        if (_rechargeElapsed < _rechargeGap)
        {
            return;
        }

        _isWaitingRecharge = false;
        _charge01 = 0f;
        _chargeDuration = Mathf.Max(0.01f, _nextChargeDuration);
        _fade01 = 1f;
    }

    private void RefreshTransform()
    {
        float sizeScale = _rig != null ? _rig.SizeScale : 1f;
        _renderer.RefreshTransform(
            transform.position, transform.forward, transform.rotation, _groundOffset, sizeScale);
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
        _isWaitingRecharge = false;
        _pulse01 = 0f;
        _fade01 = 1f;

        _renderer.SetActive(false);
    }
}
