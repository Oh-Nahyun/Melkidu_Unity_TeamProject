using System;
using UnityEngine;
using UnityEngine.Serialization;

// 예고 동안 검신을 밝히는 포인트 라이트.
// 재질 에셋을 건드리지 않고 분위기만 더한다.
// 무기 렌더러의 월드 바운즈를 따라가므로 휘두르는 동안에도 칼을 따라간다.
public class EliteWeaponGlow : MonoBehaviour
{
    [Header("색")]
    [Tooltip("일반 공격의 빛 색 (금색 계열).")]
    [FormerlySerializedAs("_parryableColor")]
    [SerializeField] private Color _normalColor = new Color(1f, 0.72f, 0.35f, 1f);

    [Tooltip("강 공격(대시 무적 불가)의 빛 색 (적색 계열).")]
    [SerializeField] private Color _dangerColor = new Color(1f, 0.2f, 0.15f, 1f);

    [Header("밝기")]
    [Tooltip("예고가 끝났을 때의 밝기.")]
    [SerializeField] private float _maxIntensity = 3f;

    [Tooltip("타격 순간 추가로 더해지는 밝기.")]
    [SerializeField] private float _flashIntensity = 6f;

    [Tooltip("빛이 닿는 거리.")]
    [SerializeField] private float _range = 3.5f;

    [Tooltip("예고 때 밝아지는 속도 (1초에 0 → 1).")]
    [SerializeField] private float _chargeSpeed = 3.5f;

    [Tooltip("타격 섬광이 사라지는 속도.")]
    [SerializeField] private float _flashDecay = 9f;

    [Header("대상")]
    [Tooltip("비워두면 이름에 Sword 가 들어간 렌더러를 찾는다.")]
    [SerializeField] private Renderer _weaponRenderer;

    [Tooltip("비워두면 무기 렌더러 바운즈의 중심을 쓴다.")]
    [SerializeField] private Transform _tip;

    private Light _light;
    private float _chargeTarget;
    private float _charge01;
    private float _flash01;

    private void Awake()
    {
        if (_weaponRenderer == null)
        {
            _weaponRenderer = FindWeaponRenderer();
        }

        if (_weaponRenderer == null)
        {
            Debug.LogWarning("[EliteWeaponGlow] 무기 렌더러를 찾지 못했습니다. Weapon Renderer 를 직접 지정하세요.", this);
        }

        var lightObject = new GameObject("EliteWeaponGlow (Runtime)");
        lightObject.transform.SetParent(transform, false);

        _light = lightObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = _normalColor;
        _light.range = _range;
        _light.intensity = 0f;
        _light.shadows = LightShadows.None;
        _light.enabled = false;
    }

    // 예고 시작. 강 공격(빨간 예고)이면 적색, 아니면 금색으로 빛난다.
    public void Charge(bool useDangerColor)
    {
        if (_light == null)
        {
            return;
        }

        _light.color = useDangerColor ? _dangerColor : _normalColor;
        _light.enabled = true;
        _chargeTarget = 1f;
    }

    // 타격 순간 섬광 (AnimEvent_HitOn).
    public void Flash()
    {
        if (_light == null)
        {
            return;
        }

        _light.enabled = true;
        _charge01 = 1f;
        _flash01 = 1f;
    }

    // 공격 종료 또는 예고 취소. 서서히 꺼진다.
    public void Off()
    {
        _chargeTarget = 0f;
    }

    private void LateUpdate()
    {
        if (_light == null)
        {
            return;
        }

        _charge01 = Mathf.MoveTowards(_charge01, _chargeTarget, _chargeSpeed * Time.deltaTime);
        _flash01 = Mathf.MoveTowards(_flash01, 0f, _flashDecay * Time.deltaTime);

        if (!UpdatePosition())
        {
            return;
        }

        _light.intensity = _charge01 * _maxIntensity + _flash01 * _flashIntensity;

        if (_charge01 <= 0f && _flash01 <= 0f && _light.enabled)
        {
            _light.enabled = false;
        }
    }

    private bool UpdatePosition()
    {
        if (_tip != null)
        {
            _light.transform.position = _tip.position;
            return true;
        }

        if (_weaponRenderer == null)
        {
            return false;
        }

        _light.transform.position = _weaponRenderer.bounds.center;
        return true;
    }

    private Renderer FindWeaponRenderer()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        Renderer fallback = null;

        foreach (Renderer renderer in renderers)
        {
            if (renderer.gameObject.name.IndexOf("sword", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return renderer;
            }

            if (fallback != null || renderer.sharedMaterial == null)
            {
                continue;
            }

            if (renderer.sharedMaterial.name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                fallback = renderer;
            }
        }

        return fallback;
    }
}
