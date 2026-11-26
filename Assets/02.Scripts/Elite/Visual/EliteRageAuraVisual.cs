using System.Collections.Generic;
using UnityEngine;

// 격노 오라 프리팹(VFX_EliteRageAura) 본체. 바닥 문양·불꽃 껍질·불길·불티·붉은 빛을 함께 켜고, 끌 때는 서서히 사라진 뒤 스스로 지운다.
// 엘리트 자식으로 붙지만 회전은 따라가지 않는다(문양과 불길이 엘리트와 같이 돌지 않게).
public class EliteRageAuraVisual : MonoBehaviour
{
    private static readonly int AppearId = Shader.PropertyToID("_Appear");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    [Header("표시")]
    [Tooltip("바닥 문양을 보여줄지")]
    [SerializeField] private bool _showSigil = true;

    [Tooltip("몸 윤곽을 태우는 불꽃 껍질을 보여줄지")]
    [SerializeField] private bool _showShell = true;

    [Tooltip("몸에서 피어오르는 불길(BodyWisps)을 보여줄지")]
    [SerializeField] private bool _showBodyWisps = true;

    [Tooltip("발밑에서 피어오르는 불길(FootWisps)을 보여줄지")]
    [SerializeField] private bool _showFootWisps = true;

    [Tooltip("흩날리는 불티(Embers)를 보여줄지")]
    [SerializeField] private bool _showEmbers = true;

    [Header("구성")]
    [SerializeField] private ParticleSystem _bodyWisps;
    [SerializeField] private ParticleSystem _footWisps;
    [SerializeField] private ParticleSystem _embers;

    [Tooltip("등장 정도에 따라 방출량이 늘어나는 파티클들")]
    [SerializeField] private ParticleSystem[] _particles;

    [Tooltip("엘리트 몸 표면에서 뿜는 파티클들. Play 때 받은 몸 렌더러로 방출 모양을 바꾼다. 몸 렌더러가 없으면 프리팹에 저장된 모양을 쓴다")]
    [SerializeField] private ParticleSystem[] _bodyParticles;

    [Tooltip("바닥 문양 (Melkidu/VFX/EliteRageSigil)")]
    [SerializeField] private Renderer _sigil;

    [Tooltip("몸 윤곽을 태우는 껍질 머티리얼 (Melkidu/VFX/EliteRageShell). Play 때 받은 몸 렌더러마다 같은 뼈대로 한 번 더 그린다")]
    [SerializeField] private Material _shellMaterial;

    [Tooltip("몸과 바닥을 붉게 비추는 빛")]
    [SerializeField] private Light _light;

    [SerializeField, Min(0f)] private float _lightIntensity = 3f;

    [Tooltip("빛이 일렁이는 속도")]
    [SerializeField, Min(0f)] private float _flickerSpeed = 8f;

    [Tooltip("빛이 일렁이는 폭 (0 = 일정, 1 = 꺼졌다 두 배까지)")]
    [SerializeField, Range(0f, 1f)] private float _flickerAmount = 0.3f;

    [Tooltip("Stop 뒤 문양과 빛이 사라지는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _fadeOutTime = 0.6f;

    private readonly List<Renderer> _shells = new List<Renderer>();
    private MaterialPropertyBlock _block;
    private float[] _baseRates;
    private float _flickerSeed;
    private float _appear = 1f;
    private float _fade = 1f;

    // 다른 연출이 잠시 낮출 때의 배율 (1 = 그대로). 방출량·껍질·문양·빛에 함께 곱한다.
    private float _dim = 1f;
    private bool _isStopping;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        _flickerSeed = Random.value * 100f;
        HideDisabledParts();

        _baseRates = new float[_particles.Length];
        for (int i = 0; i < _particles.Length; i++)
        {
            _baseRates[i] = _particles[i].emission.rateOverTimeMultiplier;
        }
    }

    // 끈 부분은 오브젝트를 끄고 목록에서 빼서, 재생·방출량 조절·남은 불꽃 확인에서 모두 빠지게 한다.
    private void HideDisabledParts()
    {
        if (!_showSigil && _sigil != null)
        {
            _sigil.gameObject.SetActive(false);
            _sigil = null;
        }

        if (!_showShell)
        {
            _shellMaterial = null;
        }

        var hidden = new List<ParticleSystem>();
        CollectHidden(_bodyWisps, _showBodyWisps, hidden);
        CollectHidden(_footWisps, _showFootWisps, hidden);
        CollectHidden(_embers, _showEmbers, hidden);
        if (hidden.Count == 0)
            return;

        foreach (ParticleSystem particle in hidden)
        {
            particle.gameObject.SetActive(false);
        }

        _particles = Without(_particles, hidden);
        _bodyParticles = Without(_bodyParticles, hidden);
    }

    private static void CollectHidden(ParticleSystem particle, bool show, List<ParticleSystem> hidden)
    {
        if (!show && particle != null)
        {
            hidden.Add(particle);
        }
    }

    private static ParticleSystem[] Without(ParticleSystem[] particles, List<ParticleSystem> removed)
    {
        var kept = new List<ParticleSystem>(particles.Length);
        foreach (ParticleSystem particle in particles)
        {
            if (!removed.Contains(particle))
            {
                kept.Add(particle);
            }
        }

        return kept.ToArray();
    }

    // appear: 처음 등장 정도 (0 = 보이지 않음, 1 = 다 자람)
    // emitter: 불길을 뿜을 몸 (null이면 프리팹 모양), shellTargets: 윤곽을 태울 몸 렌더러들
    public void Play(float appear, SkinnedMeshRenderer emitter, SkinnedMeshRenderer[] shellTargets)
    {
        BindBody(emitter);
        CreateShells(shellTargets);
        LockRotation();
        SetAppear(appear);

        foreach (ParticleSystem particle in _particles)
        {
            particle.Play();
        }
    }

    public void SetAppear(float appear)
    {
        _appear = Mathf.Clamp01(appear);

        for (int i = 0; i < _particles.Length; i++)
        {
            ParticleSystem.EmissionModule emission = _particles[i].emission;
            emission.rateOverTimeMultiplier = _baseRates[i] * _appear * _dim;
        }

        ApplyVisuals();
    }

    public void SetDim(float dim)
    {
        _dim = Mathf.Clamp01(dim);
        SetAppear(_appear);
    }

    // 방출을 멈추고 남은 불꽃이 다 꺼지면 스스로 지운다.
    public void Stop()
    {
        if (_isStopping)
            return;

        _isStopping = true;
        foreach (ParticleSystem particle in _particles)
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void Update()
    {
        if (_isStopping)
        {
            _fade = Mathf.Max(0f, _fade - Time.deltaTime / _fadeOutTime);
            if (_fade <= 0f && !HasAliveParticles())
            {
                Destroy(gameObject);
                return;
            }
        }

        ApplyVisuals();
    }

    // 부모(엘리트)가 이번 프레임에 돈 뒤에 되돌려야 화면에 회전이 보이지 않는다.
    private void LateUpdate()
    {
        LockRotation();
    }

    private void LockRotation()
    {
        transform.rotation = Quaternion.identity;
    }

    private void BindBody(SkinnedMeshRenderer body)
    {
        if (body == null)
            return;

        foreach (ParticleSystem particle in _bodyParticles)
        {
            ParticleSystem.ShapeModule shape = particle.shape;
            shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            shape.skinnedMeshRenderer = body;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.position = Vector3.zero;
            shape.rotation = Vector3.zero;
            shape.scale = Vector3.one;
        }
    }

    // 껍질은 몸과 같은 뼈대를 쓰므로 자기 위치와 상관없이 몸에 겹쳐 그려진다. 오라가 지워질 때 함께 사라진다.
    private void CreateShells(SkinnedMeshRenderer[] targets)
    {
        if (_shellMaterial == null || targets == null)
            return;

        foreach (SkinnedMeshRenderer target in targets)
        {
            if (target == null || target.sharedMesh == null)
                continue;

            var shellObject = new GameObject(target.name + "_RageShell");
            shellObject.layer = target.gameObject.layer;
            shellObject.transform.SetParent(transform, false);

            SkinnedMeshRenderer shell = shellObject.AddComponent<SkinnedMeshRenderer>();
            shell.sharedMesh = target.sharedMesh;
            shell.bones = target.bones;
            shell.rootBone = target.rootBone;
            shell.localBounds = target.localBounds;
            shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shell.receiveShadows = false;

            var materials = new Material[target.sharedMesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = _shellMaterial;
            }

            shell.sharedMaterials = materials;
            _shells.Add(shell);
        }
    }

    private void ApplyVisuals()
    {
        float strength = _appear * _fade * _dim;

        ApplyAppear(_sigil);
        foreach (Renderer shell in _shells)
        {
            ApplyAppear(shell);
        }

        if (_light != null)
        {
            float flicker = Mathf.PerlinNoise(_flickerSeed, Time.time * _flickerSpeed) * 2f - 1f;
            _light.intensity = _lightIntensity * strength * (1f + flicker * _flickerAmount);
        }
    }

    private void ApplyAppear(Renderer target)
    {
        if (target == null)
            return;

        target.GetPropertyBlock(_block);
        _block.SetFloat(AppearId, _appear);
        _block.SetFloat(FadeId, _fade * _dim);
        target.SetPropertyBlock(_block);
    }

    private bool HasAliveParticles()
    {
        foreach (ParticleSystem particle in _particles)
        {
            if (particle.IsAlive(true))
                return true;
        }

        return false;
    }
}
