using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 가로로 날아가는 초승달 검기 외형(VFX_EliteSlashWave 프리팹). 날아가는 판정은 EliteSwordWave 가 맡고, 이 컴포넌트는 모양만 그린다.
// - 본체 뒤로 같은 모양의 잔상을 몇 장 끌고 다니고, 앞쪽 날에서 불씨·흙 부스러기 파티클을 흩뿌린다.
// - 검기가 끝나면 EliteSwordWave 에서 떨어져 나와 혼자 사라지는 연출(터짐 / 부서짐)을 마치고 지워진다.
// 색은 모두 이 인스펙터에서 정한다. 재질 값은 MaterialPropertyBlock 으로 덮어쓴다.
public class EliteSlashWaveVisual : MonoBehaviour
{
    // 검기가 사라지는 모양.
    public enum EndStyle
    {
        // 순간 밝아지며 넓게 퍼진 뒤 빠르게 부서지고, 불씨·흙이 한꺼번에 튄다.
        Burst = 0,

        // 미끄러지며 흙 얼룩을 따라 뒤쪽부터 천천히 부서져 흩어진다.
        Dissolve = 1,
    }

    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int GhostId = Shader.PropertyToID("_Ghost");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private static readonly int BodyColorId = Shader.PropertyToID("_BodyColor");
    private static readonly int BodyFrontColorId = Shader.PropertyToID("_BodyFrontColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
    private static readonly int EmberColorId = Shader.PropertyToID("_EmberColor");
    private static readonly int DissolveEdgeColorId = Shader.PropertyToID("_DissolveEdgeColor");
    private static readonly int ParticleColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ParticleTextureId = Shader.PropertyToID("_BaseMap");

    private const int ArcSegments = 24;
    private const int DepthSegments = 4;
    private const float SeedRange = 100f;

    // 끝난 뒤 미끄러지는 속도가 1초에 줄어드는 비율 (지수 감속).
    private const float DriftDamping = 6f;

    [Tooltip("검기 재질 (M_EliteSlashWave, Elite/SlashWave 셰이더)")]
    [SerializeField] private Material _material;

    [Header("색")]
    [Tooltip("초승달 몸통 뒤쪽(꼬리) 색")]
    [SerializeField, ColorUsage(false, true)] private Color _bodyBackColor = new Color(0.02f, 0.09f, 0.02f, 1f);

    [Tooltip("초승달 몸통 앞쪽 색")]
    [SerializeField, ColorUsage(false, true)] private Color _bodyFrontColor = new Color(0.04f, 0.34f, 0.05f, 1f);

    [Tooltip("앞쪽 날 테두리 색")]
    [SerializeField, ColorUsage(false, true)] private Color _rimColor = new Color(0.08f, 1.02f, 0.17f, 1f);

    [Tooltip("앞쪽 날 가운데 가장 밝은 심 색")]
    [SerializeField, ColorUsage(false, true)] private Color _coreColor = new Color(0.36f, 1.53f, 0.34f, 1f);

    [Tooltip("몸통 안에서 반짝이는 불씨 색")]
    [SerializeField, ColorUsage(false, true)] private Color _emberColor = new Color(0.1f, 1.53f, 0.2f, 1f);

    [Tooltip("부서질 때 갈라지는 가장자리 색")]
    [SerializeField, ColorUsage(false, true)] private Color _dissolveEdgeColor = new Color(0.07f, 1.7f, 0.26f, 1f);

    [Tooltip("튀는 불씨 파티클 색")]
    [SerializeField, ColorUsage(false, true)] private Color _sparkColor = new Color(0.1f, 1.53f, 0.2f, 1f);

    [Tooltip("튀는 흙 부스러기 파티클 색")]
    [SerializeField] private Color _debrisColor = new Color(0.16f, 0.09f, 0.05f, 1f);

    [Tooltip("사라질 때 피어오르는 흙먼지 색. 알파가 먼지 진하기다.")]
    [SerializeField] private Color _dustColor = new Color(0.3f, 0.2f, 0.13f, 0.55f);

    [Header("모양 (폭 1 기준)")]
    [Tooltip("앞쪽 날이 가운데에서 앞으로 휘어 나오는 정도. 판정 반지름(폭의 절반)에 곱한다.")]
    [SerializeField, Range(0f, 1f)] private float _bulge = 0.3f;

    [Tooltip("초승달 가운데 두께(뒤로 남는 꼬리 길이). 판정 반지름에 곱한다.")]
    [SerializeField, Range(0.05f, 2f)] private float _thickness = 0.75f;

    [Tooltip("앞쪽 날을 따라 세운 빛줄기 띠의 높이 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다. 정면에서 [ㅡ] 모양으로 보이는 부분이다.")]
    [SerializeField, Min(0.01f)] private float _edgeHeight = 0.35f;

    [Header("등장")]
    [Tooltip("날아가기 시작할 때 폭의 비율. 이 폭에서 시작해 아래 거리 동안 원래 폭으로 펼쳐진다.")]
    [SerializeField, Range(0.1f, 1f)] private float _startWidthRatio = 0.55f;

    [Tooltip("다 펼쳐질 때까지 날아가는 거리 (m). 엘리트 크기 1 기준이며 크기 배율이 곱해진다.")]
    [SerializeField, Min(0.01f)] private float _growDistance = 1.2f;

    [Header("잔상")]
    [Tooltip("본체 뒤로 끌고 다니는 잔상 수")]
    [SerializeField, Range(0, 6)] private int _ghostCount = 3;

    [Tooltip("잔상 사이 간격. 판정 반지름에 곱한다. 날아간 거리보다 뒤로는 가지 않아서, 출발할 때는 겹쳐 있다가 펼쳐진다.")]
    [SerializeField, Min(0f)] private float _ghostSpacing = 0.35f;

    [Tooltip("잔상이 하나 뒤로 갈 때마다 남는 밝기 비율")]
    [SerializeField, Range(0f, 1f)] private float _ghostAlphaFalloff = 0.55f;

    [Tooltip("잔상이 하나 뒤로 갈 때마다 줄어드는 폭 비율")]
    [SerializeField, Range(0f, 0.5f)] private float _ghostShrink = 0.08f;

    [Header("사라짐")]
    [Tooltip("사거리 끝에 닿았을 때 사라지는 모양")]
    [SerializeField] private EndStyle _rangeEndStyle = EndStyle.Dissolve;

    [Tooltip("벽에 막히거나, 대상에 맞아 멈추거나, 패링으로 지워질 때 사라지는 모양")]
    [SerializeField] private EndStyle _impactEndStyle = EndStyle.Burst;

    [Tooltip("끝난 뒤에도 이어서 미끄러지는 속도. 날아가던 속도에 곱하며 점점 느려진다.")]
    [SerializeField, Range(0f, 1f)] private float _endDrift = 0.3f;

    [Tooltip("터짐: 사라지는 데 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _burstDuration = 0.22f;

    [Tooltip("터짐: 터질 때 일으킬 카메라 흔들림. 비우면 흔들지 않는다.")]
    [SerializeField] private CameraShakePreset _burstCameraShake;

    [Tooltip("터짐: 카메라 흔들림 세기 배율")]
    [SerializeField, Min(0f)] private float _burstCameraShakeStrength = 1f;

    [Tooltip("터짐: 사라지는 동안 폭이 넓어지는 비율")]
    [SerializeField, Range(0f, 1f)] private float _burstExpand = 0.35f;

    [Tooltip("부서짐: 사라지는 데 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)] private float _dissolveDuration = 0.55f;

    [Tooltip("부서짐: 사거리의 이 비율을 지나면서부터 미리 부서지기 시작한다. 사거리 끝에서 사라질 때만 쓴다.")]
    [SerializeField, Range(0f, 1f)] private float _dissolveStartRatio = 0.7f;

    [Tooltip("부서짐: 사거리 끝에 닿을 때까지 미리 부서져 있는 정도")]
    [SerializeField, Range(0f, 0.9f)] private float _preDissolve = 0.3f;

    [Header("파티클")]
    [Tooltip("앞쪽 날에서 튀는 불씨 (더하기 재질, 늘어진 모양)")]
    [SerializeField] private ParticleSystem _sparks;

    [Tooltip("앞쪽 날에서 떨어지는 흙 부스러기 (작고 어두운 알갱이, 중력)")]
    [SerializeField] private ParticleSystem _debris;

    [Tooltip("사라질 때 피어오르는 흙먼지")]
    [SerializeField] private ParticleSystem _dust;

    [Tooltip("날아가는 동안 1m 마다 튀는 불씨 수")]
    [SerializeField, Min(0f)] private float _sparksPerMeter = 5f;

    [Tooltip("날아가는 동안 1m 마다 떨어지는 흙 부스러기 수")]
    [SerializeField, Min(0f)] private float _debrisPerMeter = 3f;

    [Tooltip("터짐: 한꺼번에 튀는 불씨 / 흙 부스러기 / 흙먼지 수")]
    [SerializeField] private Vector3Int _burstCounts = new Vector3Int(28, 16, 6);

    [Tooltip("부서짐: 사라지는 동안 나눠서 튀는 불씨 / 흙 부스러기 / 흙먼지 수")]
    [SerializeField] private Vector3Int _dissolveCounts = new Vector3Int(8, 14, 5);

    [Tooltip("파티클이 튀는 속도 (m/s). 엘리트 크기 1 기준이며 크기 배율이 곱해진다. x = 뒤로, y = 위로, z = 양옆으로")]
    [SerializeField] private Vector3 _particleSpeed = new Vector3(2.5f, 2f, 1.5f);

    [Tooltip("터질 때 파티클 속도 배율")]
    [SerializeField, Min(0f)] private float _burstSpeedMultiplier = 2f;

    private readonly List<Transform> _layers = new List<Transform>();
    private readonly List<Renderer> _renderers = new List<Renderer>();

    private MaterialPropertyBlock _block;
    private MaterialPropertyBlock _particleBlock;
    private Mesh _mesh;

    private float _halfWidth = 1f;
    private float _sizeScale = 1f;
    private float _seed;

    // 날아가는 동안의 상태. 끝난 뒤에도 마지막 값을 이어 쓴다.
    private float _widthRatio;
    private float _ghostTravel;
    private float _dissolve;
    private float _lastTraveled;
    private float _sparkDebt;
    private float _debrisDebt;

    // 대상에 닿기 직전 번쩍임 (패링 전조). 시작 시각과 길이.
    private float _warningStartTime = float.NegativeInfinity;
    private float _warningDuration;

    // 끝난 뒤 사라지는 연출 상태.
    private bool _released;
    private EndStyle _endStyle;
    private float _endTime;
    private float _endStartDissolve;
    private Vector3 _driftVelocity;
    private Vector3Int _endEmitted;

    // 메시 가운데를 판정 위치로 옮긴 양 (폭 1 기준). 앞쪽 날 위치를 계산할 때도 쓴다.
    private float CenterOffset => _bulge - _thickness * 0.5f;

    private float EndDuration => _endStyle == EndStyle.Burst ? _burstDuration : _dissolveDuration;

    // EliteSwordWave 가 외형을 붙인 직후 부른다. halfWidth 는 크기 배율이 이미 곱해진 판정 반지름이다.
    public void Setup(float halfWidth, float sizeScale)
    {
        _halfWidth = Mathf.Max(0.01f, halfWidth);
        _sizeScale = Mathf.Max(0.01f, sizeScale);
        _seed = Random.Range(0f, SeedRange);

        _particleBlock = new MaterialPropertyBlock();
        SetupParticles(_sparks, EliteTheme.Darken(_sparkColor));
        SetupParticles(_debris, _debrisColor);
        SetupParticles(_dust, _dustColor);

        if (_material == null)
        {
            Debug.LogWarning("[EliteSlashWaveVisual] 검기 재질이 비어 있어 검기 모양을 그리지 않습니다.", this);
            return;
        }

        _block = new MaterialPropertyBlock();
        _mesh = CreateMesh(_bulge, _thickness);

        // 0번이 본체, 1번부터 잔상이다.
        for (int i = 0; i <= _ghostCount; i++)
        {
            CreateLayer(i);
        }

        UpdateTravel(0f, float.MaxValue);
    }

    // 날아간 거리에 따라 펼쳐지고, 잔상을 뒤로 벌리고, 앞쪽 날에서 파티클을 흩뿌린다.
    public void UpdateTravel(float traveled, float range)
    {
        if (_released)
            return;

        float grow = Mathf.Clamp01(traveled / (_growDistance * _sizeScale));
        float easedGrow = 1f - (1f - grow) * (1f - grow);
        _widthRatio = Mathf.Lerp(_startWidthRatio, 1f, easedGrow);
        _ghostTravel = traveled;
        _dissolve = GetPreDissolve(traveled, range);

        float step = Mathf.Max(0f, traveled - _lastTraveled);
        _lastTraveled = traveled;
        EmitWhileFlying(step);

        ApplyLayers(1f, GetWarningFlash(), 1f);
    }

    // 대상에 닿기 직전(패링 전조) 검기가 번쩍인다. duration 뒤 닿는 순간에 번쩍임이 끝난다.
    public void PlayWarning(float duration)
    {
        _warningStartTime = Time.time;
        _warningDuration = Mathf.Max(0.01f, duration);
    }

    private float GetWarningFlash()
    {
        float t = (Time.time - _warningStartTime) / _warningDuration;
        return t >= 0f && t <= 1f ? Mathf.Sin(t * Mathf.PI) : 0f;
    }

    // 검기가 끝날 때 EliteSwordWave 가 부른다. 판정에서 떨어져 나와 사라지는 연출을 마치고 스스로 지워진다.
    public void Release(Vector3 velocity, bool isImpact)
    {
        if (_released)
            return;

        _released = true;
        _endStyle = isImpact ? _impactEndStyle : _rangeEndStyle;
        _endTime = 0f;
        _endStartDissolve = _dissolve;
        _driftVelocity = velocity * _endDrift;
        _endEmitted = Vector3Int.zero;

        transform.SetParent(null, true);

        if (_endStyle == EndStyle.Burst)
        {
            EmitBurst();

            // 날아오던 방향으로 밀리듯 흔든다.
            if (_burstCameraShake != null)
            {
                _burstCameraShake.Play(transform.position, velocity, _burstCameraShakeStrength);
            }
        }

        Destroy(gameObject, EndDuration + GetMaxParticleLifetime());
    }

    private void Update()
    {
        if (!_released)
            return;

        _endTime += Time.deltaTime;
        float t = Mathf.Clamp01(_endTime / EndDuration);

        transform.position += _driftVelocity * Time.deltaTime;
        _driftVelocity *= Mathf.Exp(-DriftDamping * Time.deltaTime);

        if (_endStyle == EndStyle.Burst)
        {
            // 처음에 확 밝아졌다가 넓게 퍼지며 빠르게 부서진다.
            float eased = 1f - (1f - t) * (1f - t);
            _dissolve = Mathf.Lerp(_endStartDissolve, 1f, Mathf.Pow(t, 0.6f));
            ApplyLayers(1f + _burstExpand * eased, 1f - t, (1f - t) * (1f - t));
        }
        else
        {
            _dissolve = Mathf.Lerp(_endStartDissolve, 1f, t);
            ApplyLayers(1f + 0.1f * t, 0f, 1f - t);
            EmitWhileDissolving(t);
        }

        // 다 사라진 뒤에는 파티클이 끝날 때까지 메시만 숨겨 둔다.
        if (t >= 1f)
        {
            SetLayersVisible(false);
        }
    }

    private void OnDestroy()
    {
        if (_mesh != null)
        {
            Destroy(_mesh);
        }
    }

    // 사거리 끝에서 부서지며 사라질 때만, 끝에 닿기 전부터 조금씩 부서져 있게 한다.
    private float GetPreDissolve(float traveled, float range)
    {
        if (_rangeEndStyle != EndStyle.Dissolve || range <= 0f || range >= float.MaxValue)
            return 0f;

        float progress = traveled / range;
        float t = Mathf.InverseLerp(_dissolveStartRatio, 1f, progress);
        return _preDissolve * t * t;
    }

    // expand: 폭 배율, flash: 터지는 섬광, ghostFade: 잔상 밝기 배율.
    private void ApplyLayers(float expand, float flash, float ghostFade)
    {
        if (_mesh == null)
            return;

        float height = _edgeHeight * _sizeScale;
        ApplyColors(_block);

        for (int i = 0; i < _layers.Count; i++)
        {
            // 출발점보다 뒤로 가면 엘리트 몸 안에서 잔상이 보이므로 날아간 거리까지만 벌린다.
            float back = Mathf.Min(_ghostSpacing * _halfWidth * i, _ghostTravel);
            float shrink = Mathf.Max(0.1f, 1f - _ghostShrink * i);
            float width = _halfWidth * _widthRatio * shrink * expand;

            Transform layer = _layers[i];
            layer.localPosition = new Vector3(0f, 0f, -back);
            layer.localScale = new Vector3(width, height, _halfWidth * shrink);

            float alpha = Mathf.Pow(_ghostAlphaFalloff, i) * (i == 0 ? 1f : ghostFade);

            _block.SetFloat(FadeId, alpha);
            _block.SetFloat(GhostId, i == 0 ? 0f : 1f);
            _block.SetFloat(SeedId, _seed + i);
            _block.SetFloat(DissolveId, _dissolve);
            _block.SetFloat(FlashId, i == 0 ? flash : 0f);
            _renderers[i].SetPropertyBlock(_block);
        }
    }

    private void ApplyColors(MaterialPropertyBlock block)
    {
        block.SetColor(BodyColorId, EliteTheme.Darken(_bodyBackColor));
        block.SetColor(BodyFrontColorId, EliteTheme.Darken(_bodyFrontColor));
        block.SetColor(RimColorId, EliteTheme.Darken(_rimColor));
        block.SetColor(CoreColorId, EliteTheme.Darken(_coreColor));
        block.SetColor(EmberColorId, EliteTheme.Darken(_emberColor));
        block.SetColor(DissolveEdgeColorId, EliteTheme.Darken(_dissolveEdgeColor));
    }

    private void SetLayersVisible(bool visible)
    {
        foreach (Renderer layerRenderer in _renderers)
        {
            layerRenderer.enabled = visible;
        }
    }

    // 파티클 크기는 엘리트 크기를 따르고, 색은 이 인스펙터 값으로 칠한다(HDR 이라 재질 색으로 넣는다).
    private void SetupParticles(ParticleSystem particles, Color color)
    {
        if (particles == null)
            return;

        ParticleSystem.MainModule main = particles.main;
        main.startSizeMultiplier *= _sizeScale;

        if (particles.TryGetComponent(out ParticleSystemRenderer particleRenderer))
        {
            _particleBlock.Clear();
            _particleBlock.SetColor(ParticleColorId, color);

            // 블록에 텍스처가 없으면 동그란 입자 텍스처 대신 네모로 그려지므로 재질 텍스처를 함께 넣는다.
            Material material = particleRenderer.sharedMaterial;
            if (material != null && material.HasProperty(ParticleTextureId) && material.GetTexture(ParticleTextureId) != null)
            {
                _particleBlock.SetTexture(ParticleTextureId, material.GetTexture(ParticleTextureId));
            }
            particleRenderer.SetPropertyBlock(_particleBlock);
        }
    }

    private void EmitWhileFlying(float step)
    {
        _sparkDebt += step * _sparksPerMeter / _sizeScale;
        _debrisDebt += step * _debrisPerMeter / _sizeScale;

        int sparkCount = Mathf.FloorToInt(_sparkDebt);
        int debrisCount = Mathf.FloorToInt(_debrisDebt);
        _sparkDebt -= sparkCount;
        _debrisDebt -= debrisCount;

        Emit(_sparks, sparkCount, 1f);
        Emit(_debris, debrisCount, 1f);
    }

    private void EmitBurst()
    {
        Emit(_sparks, _burstCounts.x, _burstSpeedMultiplier);
        Emit(_debris, _burstCounts.y, _burstSpeedMultiplier);
        Emit(_dust, _burstCounts.z, 1f);
    }

    // 부서지는 동안 정해진 수를 시간에 맞춰 나눠 뿌린다.
    private void EmitWhileDissolving(float t)
    {
        var target = new Vector3Int(
            Mathf.RoundToInt(_dissolveCounts.x * t),
            Mathf.RoundToInt(_dissolveCounts.y * t),
            Mathf.RoundToInt(_dissolveCounts.z * t)
        );

        Emit(_sparks, target.x - _endEmitted.x, 1f);
        Emit(_debris, target.y - _endEmitted.y, 1f);
        Emit(_dust, target.z - _endEmitted.z, 1f);
        _endEmitted = target;
    }

    // 앞쪽 날 위의 무작위 지점에서, 뒤·위·바깥쪽으로 튀게 한다.
    private void Emit(ParticleSystem particles, int count, float speedMultiplier)
    {
        if (particles == null || count <= 0)
            return;

        float width = _halfWidth * _widthRatio;
        float speedScale = _sizeScale * speedMultiplier;

        for (int i = 0; i < count; i++)
        {
            float t = Random.Range(-1f, 1f);
            float z = (_bulge * (1f - t * t) - CenterOffset) * _halfWidth;
            var local = new Vector3(t * width, Random.Range(-0.5f, 0.5f) * _edgeHeight * _sizeScale, z);

            Vector3 localVelocity = new Vector3(
                Mathf.Sign(t) * Random.Range(0f, _particleSpeed.z),
                Random.Range(0.2f, 1f) * _particleSpeed.y,
                -Random.Range(0.3f, 1f) * _particleSpeed.x
            ) * speedScale;

            var emitParams = new ParticleSystem.EmitParams
            {
                position = transform.TransformPoint(local),
                velocity = transform.TransformDirection(localVelocity),
                applyShapeToPosition = false,
            };

            particles.Emit(emitParams, 1);
        }
    }

    private float GetMaxParticleLifetime()
    {
        float max = 0f;

        foreach (ParticleSystem particles in new[] { _sparks, _debris, _dust })
        {
            if (particles != null)
            {
                max = Mathf.Max(max, particles.main.startLifetime.constantMax);
            }
        }

        return max;
    }

    private void CreateLayer(int index)
    {
        var layer = new GameObject(index == 0 ? "Body" : $"Ghost{index}");
        layer.layer = gameObject.layer;
        layer.transform.SetParent(transform, false);

        layer.AddComponent<MeshFilter>().sharedMesh = _mesh;

        MeshRenderer meshRenderer = layer.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        // 같은 투명 큐 안에서 뒤쪽 잔상부터 그린다.
        meshRenderer.sortingOrder = -index;

        _layers.Add(layer.transform);
        _renderers.Add(meshRenderer);
    }

    // 폭 2(x: -1~1) 기준 메시. 수평으로 누운 초승달 면과 앞쪽 날을 따라 세운 높이 1 의 띠로 이뤄진다.
    // 로컬 z+ 가 날아가는 방향이다. 띠는 스케일 y 로 높이가 정해지고, 면은 y = 0 이라 높이의 영향을 받지 않는다.
    private static Mesh CreateMesh(float bulge, float thickness)
    {
        int arcVertexCount = ArcSegments + 1;
        int planeVertexCount = arcVertexCount * (DepthSegments + 1);
        int bandVertexCount = arcVertexCount * 3;

        var vertices = new List<Vector3>(planeVertexCount + bandVertexCount);
        var uv = new List<Vector2>(planeVertexCount + bandVertexCount);
        var uv2 = new List<Vector2>(planeVertexCount + bandVertexCount);
        var triangles = new List<int>((ArcSegments * (DepthSegments + 2)) * 6);

        // 초승달 가운데가 판정 위치 근처에 오도록 앞뒤로 옮긴다. CenterOffset 과 같은 값이다.
        float centerOffset = bulge - thickness * 0.5f;

        for (int depthIndex = 0; depthIndex <= DepthSegments; depthIndex++)
        {
            float v = (float)depthIndex / DepthSegments;

            for (int arcIndex = 0; arcIndex <= ArcSegments; arcIndex++)
            {
                float u = (float)arcIndex / ArcSegments;
                float t = u * 2f - 1f;
                float curve = 1f - t * t;

                // 양 끝으로 갈수록 두께가 0 이 되어 뾰족한 초승달이 된다.
                float front = bulge * curve;
                float z = front - (1f - v) * thickness * Mathf.Sqrt(curve) - centerOffset;

                vertices.Add(new Vector3(t, 0f, z));
                uv.Add(new Vector2(u, v));
                uv2.Add(new Vector2(1f, 0f));
            }
        }

        for (int depthIndex = 0; depthIndex < DepthSegments; depthIndex++)
        {
            int row = depthIndex * arcVertexCount;
            int nextRow = row + arcVertexCount;
            AddStrip(triangles, row, nextRow, ArcSegments);
        }

        // 날 띠: 아래(0)·가운데(1)·위(2) 세 줄. 가운데만 밝다.
        int bandStart = vertices.Count;
        for (int level = 0; level < 3; level++)
        {
            float y = (level - 1) * 0.5f;
            float falloff = level == 1 ? 1f : 0f;

            for (int arcIndex = 0; arcIndex <= ArcSegments; arcIndex++)
            {
                float u = (float)arcIndex / ArcSegments;
                float t = u * 2f - 1f;
                float z = bulge * (1f - t * t) - centerOffset;

                vertices.Add(new Vector3(t, y, z));
                uv.Add(new Vector2(u, 1f));
                uv2.Add(new Vector2(falloff, 1f));
            }
        }

        for (int level = 0; level < 2; level++)
        {
            int row = bandStart + level * arcVertexCount;
            AddStrip(triangles, row, row + arcVertexCount, ArcSegments);
        }

        var mesh = new Mesh
        {
            name = "EliteSlashWave",
            hideFlags = HideFlags.DontSave,
        };

        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, uv2);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        return mesh;
    }

    private static void AddStrip(List<int> triangles, int row, int nextRow, int segments)
    {
        for (int i = 0; i < segments; i++)
        {
            triangles.Add(row + i);
            triangles.Add(nextRow + i);
            triangles.Add(row + i + 1);

            triangles.Add(nextRow + i);
            triangles.Add(nextRow + i + 1);
            triangles.Add(row + i + 1);
        }
    }
}
