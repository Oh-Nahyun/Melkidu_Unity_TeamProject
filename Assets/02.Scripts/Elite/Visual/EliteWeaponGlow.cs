using System;
using UnityEngine;
using UnityEngine.Serialization;

// 타격 직전에 무기에서 짧게 번쩍이는 공격 예고.
// 포인트 라이트와 십자 섬광(VFX_EliteAttackGlint)을 같은 길이로 함께 켠다.
// 타격 판정이 열리기 Flash Duration 초 전에 EliteAttack 이 호출하므로, 번쩍임이 끝나는 순간이 맞는 순간이다.
// 재질 에셋을 건드리지 않고, 기준점을 따라가므로 휘두르는 동안에도 무기를 따라간다.
[RequireComponent(typeof(EliteRig))]
public class EliteWeaponGlow : MonoBehaviour
{
    [Header("색")]
    [Tooltip("일반 공격의 빛 색 (검붉은 색). 섬광 재질은 알파 블렌딩이라 어두운 색도 그대로 보인다.")]
    [FormerlySerializedAs("_parryableColor")]
    [SerializeField] private Color _normalColor = new Color(0.45f, 0.02f, 0.05f, 1f);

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

    // 십자 섬광 인스턴스와 그 파티클들. 처음 한 번만 만들고 번쩍일 때마다 다시 재생한다.
    private ParticleSystem _glint;
    private ParticleSystem[] _glintParticles = Array.Empty<ParticleSystem>();

    // 프리팹에 지정된 파티클별 투명도. 색을 바꿀 때 투명도는 그대로 둔다.
    private float[] _glintAlphas = Array.Empty<float>();

    // 이번 번쩍임이 따라갈 위치. null 이면 기본 위치(낫 날)를 쓴다.
    private Transform _anchor;
    private float _flashElapsed;
    private bool _isFlashing;

    // 번쩍임 길이(초). EliteAttack 이 타격 몇 초 전에 번쩍일지 정할 때 읽는다.
    public float FlashDuration => _flashDuration;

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
        _light.color = _normalColor;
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

    // 타격 직전의 번쩍임을 시작한다. 강 공격(빨간 예고)이면 적색, 아니면 금색이다.
    // anchor 는 번쩍일 위치(왼손, 무기 끝 등)이고, null 이면 낫 날에서 번쩍인다.
    public void Flash(bool useDangerColor, Transform anchor)
    {
        if (_light == null || _flashDuration <= 0f)
        {
            return;
        }

        Color color = useDangerColor ? _dangerColor : _normalColor;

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

    // 번쩍임을 바로 끈다. 공격이 끊기거나 끝났을 때 쓴다.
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

        // 0 에서 시작해 가운데에서 가장 밝고 다시 0 으로 꺼진다.
        _light.intensity = _flashIntensity * Mathf.Sin(_flashElapsed / _flashDuration * Mathf.PI);
        _light.transform.position = position;

        if (_glint != null)
        {
            _glint.transform.position = GetGlintPosition(position);
        }
    }

    // 십자 섬광을 한 번만 만들어 둔다. 엘리트의 자식이라 엘리트 크기를 그대로 따른다.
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

            // 섬광 길이는 라이트와 같은 값 하나로 맞춘다.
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
