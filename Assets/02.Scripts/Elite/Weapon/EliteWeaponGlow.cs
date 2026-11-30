using System;
using UnityEngine;
using UnityEngine.Serialization;

// 타격 직전 무기 번쩍임 (포인트 라이트 + 십자 섬광). 번쩍임이 끝나는 순간 판정이 열린다.
[RequireComponent(typeof(EliteRig))]
public class EliteWeaponGlow : MonoBehaviour
{
    [Header("색")]
    [Tooltip("일반 공격의 빛 색 (진녹색). 섬광 재질은 알파 블렌딩이라 어두운 색도 그대로 보인다.")]
    [FormerlySerializedAs("_parryableColor")]
    [SerializeField] private Color _normalColor = new Color(0.02f, 0.38f, 0.13f, 1f);

    [Tooltip("강 공격(대시 무적 불가)의 빛 색 (검붉은 색). 일반 공격과 다르게 하면 섬광으로도 구분할 수 있다.")]
    [SerializeField] private Color _dangerColor = new Color(0.45f, 0.02f, 0.05f, 1f);

    [Header("번쩍임")]
    [Tooltip("번쩍임 길이(초). 타격 판정이 열리기 이만큼 전에 시작해서 판정이 열릴 때 끝난다.")]
    [SerializeField] private float _flashDuration = 0.2f;

    [Tooltip("번쩍임이 가장 밝을 때의 라이트 밝기.")]
    [SerializeField] private float _flashIntensity = 6f;

    [Tooltip("빛이 닿는 거리 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _range = 3.5f;

    [Header("십자 섬광")]
    [Tooltip("번쩍일 때 함께 재생할 십자 섬광 프리팹 (VFX_EliteAttackGlint). 비워두면 라이트만 번쩍인다.")]
    [SerializeField] private ParticleSystem _glintPrefab;

    [Tooltip("섬광을 기준점에서 카메라 쪽으로 당기는 거리 (m). 무기 모델에 가려지지 않게 한다. 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField] private float _glintCameraOffset = 0.4f;

    [Header("대상")]
    [Tooltip("비워두면 이름에 Sword 가 들어간 렌더러를 찾는다.")]
    [SerializeField] private Renderer _weaponRenderer;

    [Tooltip("번쩍이는 기본 위치 (낫 날). 비워두면 무기 렌더러 바운즈의 중심을 쓴다.")]
    [SerializeField] private Transform _tip;

    private EliteRig _rig;
    private Light _light;
    private Camera _camera;

    private ParticleSystem _glint;
    private ParticleSystem[] _glintParticles = Array.Empty<ParticleSystem>();

    // 색을 바꿀 때 프리팹의 파티클별 투명도는 유지한다.
    private float[] _glintAlphas = Array.Empty<float>();

    private Transform _anchor;
    private float _flashElapsed;
    private bool _isFlashing;

    public float FlashDuration => _flashDuration;

    // 낫 끝 번쩍임 파티클. 투사체(돌 등)가 대상에 닿기 직전 번쩍일 때도 쓴다.
    public ParticleSystem GlintPrefab => _glintPrefab;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();

        if (_weaponRenderer == null)
        {
            _weaponRenderer = FindWeaponRenderer();
        }

        if (_weaponRenderer == null && _tip == null)
        {
            Debug.LogWarning("[EliteWeaponGlow] 무기 렌더러를 찾지 못했습니다. Weapon Renderer 나 Tip 을 직접 지정하세요.", this);
        }

        var lightObject = new GameObject("EliteWeaponGlow (Runtime)");
        lightObject.transform.SetParent(transform, false);

        _light = lightObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = EliteTheme.Darken(_normalColor);
        _light.range = _range;
        _light.intensity = 0f;
        _light.shadows = LightShadows.None;
        _light.enabled = false;

        CreateGlint();
    }

    private void OnDisable()
    {
        Off();
    }

    // anchor 가 null 이면 낫 날에서 번쩍인다.
    public void Flash(bool useDangerColor, Transform anchor)
    {
        if (_light == null || _flashDuration <= 0f)
        {
            return;
        }

        Color color = useDangerColor ? _dangerColor : EliteTheme.Darken(_normalColor);

        _anchor = anchor;
        _flashElapsed = 0f;
        _isFlashing = true;

        _light.color = color;
        _light.range = _range * _rig.SizeScale;
        _light.intensity = 0f;
        _light.enabled = true;

        if (!TryGetFlashPosition(out Vector3 position))
        {
            return;
        }

        _light.transform.position = position;
        PlayGlint(color, position);
    }

    public void Off()
    {
        _isFlashing = false;

        if (_light != null)
        {
            _light.intensity = 0f;
            _light.enabled = false;
        }

        if (_glint != null)
        {
            _glint.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    // 애니메이터가 뼈대를 움직인 뒤에 따라가야 이번 프레임의 무기 위치에 붙는다.
    private void LateUpdate()
    {
        if (!_isFlashing)
        {
            return;
        }

        _flashElapsed += Time.deltaTime;
        if (_flashElapsed >= _flashDuration)
        {
            Off();
            return;
        }

        if (!TryGetFlashPosition(out Vector3 position))
        {
            return;
        }

        _light.intensity = _flashIntensity * Mathf.Sin(_flashElapsed / _flashDuration * Mathf.PI);
        _light.transform.position = position;

        if (_glint != null)
        {
            _glint.transform.position = GetGlintPosition(position);
        }
    }

    private void CreateGlint()
    {
        if (_glintPrefab == null)
        {
            return;
        }

        _glint = Instantiate(_glintPrefab, transform);
        _glint.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        _glintParticles = _glint.GetComponentsInChildren<ParticleSystem>(true);
        _glintAlphas = new float[_glintParticles.Length];

        for (int i = 0; i < _glintParticles.Length; i++)
        {
            ParticleSystem.MainModule main = _glintParticles[i].main;
            _glintAlphas[i] = main.startColor.color.a;

            main.startLifetime = _flashDuration;
        }
    }

    private void PlayGlint(Color color, Vector3 position)
    {
        if (_glint == null)
        {
            return;
        }

        for (int i = 0; i < _glintParticles.Length; i++)
        {
            ParticleSystem.MainModule main = _glintParticles[i].main;
            main.startColor = new Color(color.r, color.g, color.b, _glintAlphas[i]);
        }

        _glint.transform.position = GetGlintPosition(position);
        _glint.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        _glint.Play(true);
    }

    // 섬광은 무기 모델에 묻히지 않도록 카메라 쪽으로 조금 당겨서 그린다.
    private Vector3 GetGlintPosition(Vector3 position)
    {
        if (_camera == null)
        {
            _camera = Camera.main;
        }

        if (_camera == null)
        {
            return position;
        }

        Vector3 toCamera = _camera.transform.position - position;
        float offset = Mathf.Min(_glintCameraOffset * _rig.SizeScale, toCamera.magnitude);
        return position + toCamera.normalized * offset;
    }

    private bool TryGetFlashPosition(out Vector3 position)
    {
        if (_anchor != null)
        {
            position = _anchor.position;
            return true;
        }

        if (_tip != null)
        {
            position = _tip.position;
            return true;
        }

        if (_weaponRenderer != null)
        {
            position = _weaponRenderer.bounds.center;
            return true;
        }

        position = default;
        return false;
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
