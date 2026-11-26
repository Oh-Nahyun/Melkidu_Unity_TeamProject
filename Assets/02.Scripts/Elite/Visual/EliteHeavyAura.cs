using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 강 공격(대시 무적 불가) 예고. 예고가 시작되면 몸 표면에서 붉은 증기가 피어올라 휘감고, 마지막 타격이 끝나거나 공격이 끊기면 걷어낸다.
// 증기는 연기 프리팹(VFX_EliteHeavySmoke)의 파티클로 몸 둘레를 휘감고, 테두리 껍질과 붉은 빛이 실루엣을 받친다. 몸 전체를 덮는 불꽃 껍질은 선택이다.
// 테두리는 후처리 뒤에 그려지므로 격노 불꽃에 덮여도 윤곽이 보인다. 격노 중에는 예고 동안 격노 오라를 잠시 어둡게 해 붉은 증기를 앞세운다.
[RequireComponent(typeof(EliteRig))]
public class EliteHeavyAura : MonoBehaviour
{
    private const float TwoPi = Mathf.PI * 2f;

    private static readonly int AppearId = Shader.PropertyToID("_Appear");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int MidColorId = Shader.PropertyToID("_MidColor");
    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    [Header("증기")]
    [Tooltip("몸 표면에서 피어오를 연기 프리팹 (VFX_EliteHeavySmoke). 증기·불길 혀·불티 표시는 프리팹의 EliteHeavySmokeVisual 체크박스로 정한다.")]
    [SerializeField] private GameObject _smokePrefab;

    [Tooltip("격노 중 예고 동안 격노 오라를 얼마나 남길지 (1 = 그대로, 0 = 다 가림)")]
    [SerializeField, Range(0f, 1f)] private float _rageDimWhileHeavy = 0.3f;

    [Tooltip("증기 이펙트 강도. 증기·불티 방출량에 곱한다 (0 = 나오지 않음, 1 = 프리팹 기본, 2 = 두 배)")]
    [SerializeField, Range(0f, 2f)] private float _smokeIntensity = 1f;

    [Header("껍질")]
    [Tooltip("몸 전체를 감쌀 불꽃 껍질 머티리얼 (M_EliteRageShell). 비우면 그리지 않는다. 색은 아래 색으로 덮어쓴다.")]
    [SerializeField] private Material _shellMaterial;

    [Tooltip("몸 윤곽을 빛낼 테두리 머티리얼 (M_EliteHeavyRim)")]
    [SerializeField] private Material _rimMaterial;

    [Tooltip("테두리 밝기. 기운이 다 퍼졌을 때 값이다.")]
    [SerializeField, Min(0f)] private float _rimIntensity = 0.4f;

    [Tooltip("기운을 두를 몸 렌더러 (body2, tentacles 등). 비우면 자식의 모든 SkinnedMeshRenderer 를 쓴다.")]
    [SerializeField] private SkinnedMeshRenderer[] _bodyRenderers;

    [Header("색")]
    [Tooltip("테두리·껍질로 몸을 붉게 물들일지. 끄면 테두리와 껍질을 만들지 않는다")]
    [SerializeField] private bool _useBodyTint = true;

    [SerializeField, ColorUsage(false, true)] private Color _coreColor = new Color(2.4f, 0.12f, 0.08f);
    [SerializeField, ColorUsage(false, true)] private Color _midColor = new Color(1.5f, 0.01f, 0.02f);
    [SerializeField, ColorUsage(false, true)] private Color _edgeColor = new Color(0.25f, 0f, 0.01f);

    [Header("시간")]
    [Tooltip("기운이 다 퍼지는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _fadeInTime = 0.35f;

    [Tooltip("기운이 걷히는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _fadeOutTime = 0.3f;

    [Tooltip("기운이 맥박처럼 일렁이는 횟수(초당). 0이면 일정하다.")]
    [SerializeField, Min(0f)] private float _pulseSpeed = 2.5f;

    [Tooltip("맥박 폭 (0 = 일정, 1 = 사라졌다 다 자람)")]
    [SerializeField, Range(0f, 1f)] private float _pulseAmount = 0.25f;

    [Header("빛")]
    [Tooltip("몸과 바닥을 붉게 비추는 빛을 켤지")]
    [SerializeField] private bool _useLight = true;

    [SerializeField] private Color _lightColor = new Color(1f, 0.08f, 0.05f);
    [SerializeField, Min(0f)] private float _lightIntensity = 0.6f;

    [Tooltip("빛 범위 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0f)] private float _lightRange = 4f;

    [Tooltip("발밑에서 빛까지 높이 (m). 엘리트 크기 1 기준이다.")]
    [SerializeField] private float _lightHeight = 1.5f;

    // 껍질은 엘리트 자식이 아닌 별도 오브젝트에 둔다. 피격 번쩍임·격노 머티리얼 교체·사망 디졸브가 자식 렌더러를 모아 바꾸기 때문이다.
    private readonly List<Renderer> _shells = new List<Renderer>();
    private readonly List<Renderer> _rims = new List<Renderer>();

    private EliteRig _rig;
    private MaterialPropertyBlock _block;
    private MaterialPropertyBlock _rimBlock;
    private GameObject _shellRoot;
    private Transform _smoke;
    private EliteHeavyRibbons _ribbons;
    private ParticleSystem[] _smokeParticles = new ParticleSystem[0];
    private float[] _smokeBaseRates = new float[0];
    private Light _light;
    private bool _isActive;
    private bool _isVisible;
    private float _strength;

    private void Awake()
    {
        _rig = GetComponent<EliteRig>();
        _block = new MaterialPropertyBlock();
        _block.SetColor(CoreColorId, _coreColor);
        _block.SetColor(MidColorId, _midColor);
        _block.SetColor(EdgeColorId, _edgeColor);
        _block.SetFloat(FadeId, 1f);
        _rimBlock = new MaterialPropertyBlock();

        // 다른 컴포넌트가 만든 껍질(격노 오라 등)이 섞이기 전에 몸 렌더러를 정해 둔다.
        if (_bodyRenderers == null || _bodyRenderers.Length == 0)
        {
            _bodyRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        }

        if (_smokePrefab == null && _shellMaterial == null && _rimMaterial == null)
        {
            Debug.LogWarning("[EliteHeavyAura] 연기·껍질·테두리가 없어 붉은 빛만 켭니다.", this);
        }

        if (_useBodyTint)
        {
            CreateShells(_shellMaterial, "_HeavyShell", _shells);
            CreateShells(_rimMaterial, "_HeavyRim", _rims);
        }

        CreateSmoke();

        if (_useLight)
        {
            CreateLight();
        }

        SetVisible(false);
    }

    private void OnEnable()
    {
        _rig.Died += Stop;
    }

    private void OnDisable()
    {
        _rig.Died -= Stop;
        _isActive = false;
        _strength = 0f;
        SetVisible(false);
        SetSmokeRate(0f);
        RestoreRageAura();
    }

    private void OnDestroy()
    {
        if (_shellRoot != null)
        {
            Destroy(_shellRoot);
        }
    }

    // 이미 켜져 있으면 그대로 둔다.
    public void Play()
    {
        _isActive = true;
    }

    // 바로 끄지 않고 서서히 걷어낸다.
    public void Stop()
    {
        _isActive = false;
    }

    private void Update()
    {
        if (!_isActive && !_isVisible)
            return;

        float duration = _isActive ? _fadeInTime : _fadeOutTime;
        _strength = Mathf.MoveTowards(_strength, _isActive ? 1f : 0f, Time.deltaTime / duration);

        if (!_isActive && _strength <= 0f)
        {
            // 방출만 멈추고 남은 증기는 스스로 흩어지게 둔다.
            SetVisible(false);
            SetSmokeRate(0f);
            RestoreRageAura();
            return;
        }

        SetVisible(true);
        Apply();
    }

    private void Apply()
    {
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * _pulseSpeed * TwoPi);
        float appear = _strength * (1f - _pulseAmount * wave);

        SetSmokeRate(_strength);
        if (_rig.RageAura != null)
        {
            _rig.RageAura.SetDim(Mathf.Lerp(1f, _rageDimWhileHeavy, _strength));
        }

        _block.SetFloat(AppearId, appear);
        _rimBlock.SetFloat(IntensityId, _rimIntensity * appear);
        SetPropertyBlock(_shells, _block);
        SetPropertyBlock(_rims, _rimBlock);

        if (_light != null)
        {
            _light.intensity = _lightIntensity * appear;
            _light.range = _lightRange * _rig.SizeScale;
        }
    }

    private void SetVisible(bool visible)
    {
        _isVisible = visible;

        SetEnabled(_shells, visible);
        SetEnabled(_rims, visible);

        if (_light != null)
        {
            _light.enabled = visible;
        }
    }

    // 씬을 내릴 때는 따로 둔 껍질이 엘리트보다 먼저 지워질 수 있어 null 을 건너뛴다.
    private static void SetEnabled(List<Renderer> renderers, bool enabled)
    {
        foreach (Renderer target in renderers)
        {
            if (target != null)
            {
                target.enabled = enabled;
            }
        }
    }

    private static void SetPropertyBlock(List<Renderer> renderers, MaterialPropertyBlock block)
    {
        foreach (Renderer target in renderers)
        {
            if (target != null)
            {
                target.SetPropertyBlock(block);
            }
        }
    }

    // 껍질은 몸과 같은 뼈대를 쓰므로 자기 위치와 상관없이 몸에 겹쳐 그려진다.
    private void CreateShells(Material material, string suffix, List<Renderer> shells)
    {
        if (material == null)
            return;

        if (_shellRoot == null)
        {
            _shellRoot = new GameObject(name + "_HeavyAura");
        }

        foreach (SkinnedMeshRenderer body in _bodyRenderers)
        {
            if (body == null || body.sharedMesh == null)
                continue;

            var shellObject = new GameObject(body.name + suffix);
            shellObject.layer = body.gameObject.layer;
            shellObject.transform.SetParent(_shellRoot.transform, false);

            SkinnedMeshRenderer shell = shellObject.AddComponent<SkinnedMeshRenderer>();
            shell.sharedMesh = body.sharedMesh;
            shell.bones = body.bones;
            shell.rootBone = body.rootBone;
            shell.localBounds = body.localBounds;
            shell.shadowCastingMode = ShadowCastingMode.Off;
            shell.receiveShadows = false;

            var materials = new Material[body.sharedMesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = material;
            }

            shell.sharedMaterials = materials;
            shells.Add(shell);
        }
    }

    // 연기는 엘리트 자식이 아니라 껍질과 같은 별도 루트에 둔다(피격 번쩍임·사망 디졸브가 자식 렌더러를 모으므로).
    // 증기는 피부가 아니라 발밑 둘레(프리팹의 원 모양)에서 피어올라 몸 주위를 나선으로 감고 올라간다.
    // 파티클은 월드 공간에서 움직이므로 엘리트가 돌진하면 증기가 뒤로 끌려간다. 크기는 Hierarchy 배율로 엘리트 크기를 따른다.
    private void CreateSmoke()
    {
        if (_smokePrefab == null)
            return;

        if (_shellRoot == null)
        {
            _shellRoot = new GameObject(name + "_HeavyAura");
        }

        _smoke = Instantiate(_smokePrefab, _shellRoot.transform).transform;
        // 프리팹의 체크박스로 끈 부분(증기·불길 혀·불티)은 빼고 쓴다.
        EliteHeavySmokeVisual visual = _smoke.GetComponent<EliteHeavySmokeVisual>();
        _ribbons = visual != null ? visual.GetActiveRibbons() : null;
        _smokeParticles = visual != null
            ? visual.GetActiveParticles()
            : _smoke.GetComponentsInChildren<ParticleSystem>(true);
        _smokeBaseRates = new float[_smokeParticles.Length];

        for (int i = 0; i < _smokeParticles.Length; i++)
        {
            ParticleSystem particle = _smokeParticles[i];
            _smokeBaseRates[i] = particle.emission.rateOverTimeMultiplier;
        }

        SetSmokeRate(0f);
        foreach (ParticleSystem particle in _smokeParticles)
        {
            particle.Play(false);
        }
    }

    private void SetSmokeRate(float strength)
    {
        // 증기가 엘리트 둘레를 돌므로(오비탈) 회전 중심을 엘리트 발밑에 맞춘다.
        if (_smoke != null)
        {
            _smoke.SetPositionAndRotation(transform.position, Quaternion.identity);
            _smoke.localScale = Vector3.one * _rig.SizeScale;
        }

        for (int i = 0; i < _smokeParticles.Length; i++)
        {
            if (_smokeParticles[i] == null)
                continue;

            ParticleSystem.EmissionModule emission = _smokeParticles[i].emission;
            emission.rateOverTimeMultiplier = _smokeBaseRates[i] * strength * _smokeIntensity;
        }

        if (_ribbons != null)
        {
            _ribbons.SetStrength(strength * _smokeIntensity);
        }
    }

    private void RestoreRageAura()
    {
        if (_rig != null && _rig.RageAura != null)
        {
            _rig.RageAura.SetDim(1f);
        }
    }

    private void CreateLight()
    {
        var lightObject = new GameObject("HeavyAuraLight");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = new Vector3(0f, _lightHeight, 0f);

        _light = lightObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = _lightColor;
        _light.shadows = LightShadows.None;
        _light.range = _lightRange * _rig.SizeScale;
    }
}
