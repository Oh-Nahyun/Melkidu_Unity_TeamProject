using UnityEngine;
using UnityEngine.Rendering;

public class PlayerRageVisual : MonoBehaviour
{
    [Header("화면")]
    [SerializeField] private Volume _rageVolume;
    [SerializeField] private float _chargeScreenWeight = 0.25f;
    [SerializeField] private float _releaseScreenWeight = 1f;
    [SerializeField] private float _sustainScreenWeight = 0f;
    [SerializeField] private float _screenReturnSpeed = 1.6f;

    [Header("몸 테두리")]
    [SerializeField] private Renderer[] _rimRenderers;
    [SerializeField] private Material _rimMaterial;
    [SerializeField] private float _releaseRimIntensity = 3f;
    [SerializeField] private float _sustainRimIntensity = 1f;

    [Header("칼날 발광")]
    [SerializeField] private Renderer[] _bladeGlowRenderers;
    [SerializeField] private float _chargeBladeIntensity = 0.8f;
    [SerializeField] private float _releaseBladeIntensity = 2.5f;
    [SerializeField] private float _sustainBladeIntensity = 1.3f;

    [Header("전환 속도 (초당 변화량)")]
    [SerializeField] private float _chargeBlendSpeed = 0.6f;
    [SerializeField] private float _settleBlendSpeed = 2.5f;
    [SerializeField] private float _fadeOutBlendSpeed = 1.1f;

    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    private Material _rimInstance;
    private Material[][] _originalMaterials;
    private Material[][] _rimAttachedMaterials;
    private MaterialPropertyBlock _bladeBlock;
    private bool _isRimAttached;

    private float _screenWeight;
    private float _screenTarget;
    private float _rimIntensity;
    private float _rimTarget;
    private float _bladeIntensity;
    private float _bladeTarget;
    private float _blendSpeed;

    private void Awake()
    {
        _bladeBlock = new MaterialPropertyBlock();
        CacheRimMaterials();
        ApplyAll();
    }

    private void OnDestroy()
    {
        if (_rimInstance != null) Destroy(_rimInstance);
    }

    private void Update()
    {
        if (IsSettled()) return;

        float step = _blendSpeed * Time.deltaTime;
        float screenSpeed = _screenWeight > _screenTarget ? _screenReturnSpeed : _blendSpeed;
        _screenWeight = Mathf.MoveTowards(_screenWeight, _screenTarget, screenSpeed * Time.deltaTime);
        _rimIntensity = Mathf.MoveTowards(_rimIntensity, _rimTarget, step * _releaseRimIntensity);
        _bladeIntensity = Mathf.MoveTowards(_bladeIntensity, _bladeTarget, step * _releaseBladeIntensity);

        ApplyAll();
    }

    public void BeginCharge()
    {
        SetTargets(_chargeScreenWeight, 0f, _chargeBladeIntensity, _chargeBlendSpeed);
    }

    public void Release()
    {
        _screenWeight = _releaseScreenWeight;
        _rimIntensity = _releaseRimIntensity;
        _bladeIntensity = _releaseBladeIntensity;
        Sustain();
        ApplyAll();
    }

    public void Sustain()
    {
        SetTargets(_sustainScreenWeight, _sustainRimIntensity, _sustainBladeIntensity, _settleBlendSpeed);
    }

    public void End()
    {
        SetTargets(0f, 0f, 0f, _fadeOutBlendSpeed);
    }

    public void ResetImmediate()
    {
        SetTargets(0f, 0f, 0f, _fadeOutBlendSpeed);
        _screenWeight = 0f;
        _rimIntensity = 0f;
        _bladeIntensity = 0f;
        ApplyAll();
    }

    private void SetTargets(float screen, float rim, float blade, float blendSpeed)
    {
        _screenTarget = screen;
        _rimTarget = rim;
        _bladeTarget = blade;
        _blendSpeed = blendSpeed;
    }

    private bool IsSettled()
    {
        return Mathf.Approximately(_screenWeight, _screenTarget)
            && Mathf.Approximately(_rimIntensity, _rimTarget)
            && Mathf.Approximately(_bladeIntensity, _bladeTarget);
    }

    private void ApplyAll()
    {
        if (_rageVolume != null) _rageVolume.weight = _screenWeight;

        ApplyRim();
        ApplyBladeGlow();
    }

    private void ApplyRim()
    {
        if (_rimInstance == null) return;

        _rimInstance.SetFloat(IntensityId, _rimIntensity);
        SetRimAttached(_rimIntensity > 0f);
    }

    private void SetRimAttached(bool isAttached)
    {
        if (_isRimAttached == isAttached) return;

        _isRimAttached = isAttached;
        Material[][] materials = isAttached ? _rimAttachedMaterials : _originalMaterials;

        for (int i = 0; i < _rimRenderers.Length; i++)
        {
            if (_rimRenderers[i] == null) continue;

            _rimRenderers[i].sharedMaterials = materials[i];
        }
    }

    private void ApplyBladeGlow()
    {
        bool isVisible = _bladeIntensity > 0f;
        _bladeBlock.SetFloat(IntensityId, _bladeIntensity);

        foreach (Renderer bladeRenderer in _bladeGlowRenderers)
        {
            if (bladeRenderer == null) continue;

            bladeRenderer.enabled = isVisible;
            bladeRenderer.SetPropertyBlock(_bladeBlock);
        }
    }

    private void CacheRimMaterials()
    {
        int count = _rimRenderers.Length;
        _originalMaterials = new Material[count][];
        _rimAttachedMaterials = new Material[count][];

        if (_rimMaterial == null) return;

        _rimInstance = new Material(_rimMaterial);

        for (int i = 0; i < count; i++)
        {
            if (_rimRenderers[i] == null) continue;

            Material[] original = _rimRenderers[i].sharedMaterials;
            var attached = new Material[original.Length + 1];
            original.CopyTo(attached, 0);
            attached[original.Length] = _rimInstance;

            _originalMaterials[i] = original;
            _rimAttachedMaterials[i] = attached;
        }
    }
}
