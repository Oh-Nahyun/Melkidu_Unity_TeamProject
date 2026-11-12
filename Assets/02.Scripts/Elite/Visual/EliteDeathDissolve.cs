using System.Collections;
using UnityEngine;

// 사망 애니메이션 이벤트에 맞춰 엘리트의 메시를 Burn 디졸브하고 루트를 비활성화한다.
public class EliteDeathDissolve : MonoBehaviour
{
    private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
    private static readonly int MainTextureId = Shader.PropertyToID("_MainTexture");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
    private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
    private static readonly int SpecGlossMapId = Shader.PropertyToID("_SpecGlossMap");
    private const string NormalMapKeyword = "_NORMALMAP";
    private const string SpecGlossMapKeyword = "_METALLICSPECGLOSSMAP";
    private const float VisibleCutoff = 1f;
    private const float DissolvedCutoff = 0f;

    [Tooltip("비워두면 자식의 모든 Renderer를 대상으로 사용한다.")]
    [SerializeField] private Renderer[] _targetRenderers;

    [Tooltip("디졸브 머티리얼. 스페큘러까지 원본과 같게 보이려면 Elite/DissolveLit 셰이더 머티리얼(M_EliteDissolveLit)을 쓴다. DissolveShader의 Burn 머티리얼은 스페큘러가 없어 격노(세트4) 색이 어두워진다.")]
    [SerializeField] private Material _burnMaterial;

    [Tooltip("완전히 사라질 때까지 걸리는 시간(초)")]
    [SerializeField] private float _duration = 2f;

    private MaterialPropertyBlock _propertyBlock;
    private Material[][] _originalMaterials;
    private Material[][] _runtimeBurnMaterials;
    private MaterialPropertyBlock[] _originalPropertyBlocks;
    private Coroutine _dissolveRoutine;
    private bool _isConfigured;

    private void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();

        if (_targetRenderers == null || _targetRenderers.Length == 0)
        {
            _targetRenderers = GetComponentsInChildren<Renderer>(true);
        }

        if (_burnMaterial == null || !_burnMaterial.HasProperty(CutoffId))
        {
            Debug.LogError($"{nameof(EliteDeathDissolve)}: _Cutoff 속성이 있는 Burn 머티리얼을 지정해야 합니다.", this);
            return;
        }

        if (_targetRenderers.Length == 0)
        {
            Debug.LogError($"{nameof(EliteDeathDissolve)}: 디졸브할 Renderer가 없습니다.", this);
            return;
        }

        if (_duration <= 0f || float.IsNaN(_duration) || float.IsInfinity(_duration))
        {
            Debug.LogError($"{nameof(EliteDeathDissolve)}: _duration은 0보다 큰 유한한 값이어야 합니다.", this);
            return;
        }

        for (int i = 0; i < _targetRenderers.Length; i++)
        {
            if (_targetRenderers[i] == null)
            {
                Debug.LogError($"{nameof(EliteDeathDissolve)}: _targetRenderers에 비어 있는 항목이 있습니다.", this);
                return;
            }
        }

        _isConfigured = true;
    }

    private void OnDisable()
    {
        if (_dissolveRoutine != null)
        {
            StopCoroutine(_dissolveRoutine);
            _dissolveRoutine = null;
        }

        RestoreOriginalVisuals();
    }

    // 엘리트 사망 애니메이션 클립의 Animation Event에서 호출한다.
    public void PlayDeathDissolve()
    {
        if (!_isConfigured || _dissolveRoutine != null)
        {
            return;
        }

        ApplyBurnMaterial();
        _dissolveRoutine = StartCoroutine(DissolveAndDeactivate());
    }

    private void ApplyBurnMaterial()
    {
        _originalMaterials = new Material[_targetRenderers.Length][];
        _runtimeBurnMaterials = new Material[_targetRenderers.Length][];
        _originalPropertyBlocks = new MaterialPropertyBlock[_targetRenderers.Length];

        for (int i = 0; i < _targetRenderers.Length; i++)
        {
            Renderer targetRenderer = _targetRenderers[i];
            Material[] originalMaterials = targetRenderer.sharedMaterials;
            _originalMaterials[i] = originalMaterials;
            _runtimeBurnMaterials[i] = new Material[originalMaterials.Length];

            _originalPropertyBlocks[i] = new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(_originalPropertyBlocks[i]);

            var burnMaterials = new Material[originalMaterials.Length];
            for (int j = 0; j < burnMaterials.Length; j++)
            {
                var burnMaterial = new Material(_burnMaterial)
                {
                    hideFlags = HideFlags.DontSave,
                };

                CopySurfaceProperties(originalMaterials[j], burnMaterial);

                _runtimeBurnMaterials[i][j] = burnMaterial;
                burnMaterials[j] = burnMaterial;
            }

            targetRenderer.sharedMaterials = burnMaterials;
            SetCutoff(targetRenderer, VisibleCutoff);
        }
    }

    private IEnumerator DissolveAndDeactivate()
    {
        float elapsed = 0f;
        while (elapsed < _duration)
        {
            SetCutoff(Mathf.Lerp(VisibleCutoff, DissolvedCutoff, elapsed / _duration));
            yield return null;
            elapsed += Time.deltaTime;
        }

        SetCutoff(DissolvedCutoff);
        _dissolveRoutine = null;
        gameObject.SetActive(false);
    }

    private void SetCutoff(float cutoff)
    {
        for (int i = 0; i < _targetRenderers.Length; i++)
        {
            SetCutoff(_targetRenderers[i], cutoff);
        }
    }

    private void SetCutoff(Renderer targetRenderer, float cutoff)
    {
        targetRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetFloat(CutoffId, cutoff);
        targetRenderer.SetPropertyBlock(_propertyBlock);
    }

    // 원본 머티리얼의 표면 속성을 디졸브 머티리얼로 옮긴다.
    // DissolveShader 의 Burn 머티리얼은 메인 텍스처만 받는다.
    // Elite/DissolveLit 머티리얼은 스페큘러·스무스니스·노멀까지 받아서 원본과 같은 질감으로 디졸브한다.
    private static void CopySurfaceProperties(Material source, Material target)
    {
        if (source == null)
        {
            return;
        }

        Texture mainTexture = GetMainTexture(source);
        if (mainTexture != null)
        {
            if (target.HasProperty(MainTextureId))
            {
                target.SetTexture(MainTextureId, mainTexture);
            }

            if (target.HasProperty(BaseMapId))
            {
                target.SetTexture(BaseMapId, mainTexture);
            }
        }

        // Elite/DissolveLit 만 가진 속성이다. 없으면 Burn 머티리얼이므로 여기까지만 한다.
        if (!target.HasProperty(SpecGlossMapId))
        {
            return;
        }

        CopyColor(source, target, BaseColorId);
        CopyColor(source, target, SpecColorId);
        CopyFloat(source, target, SmoothnessId);
        CopyFloat(source, target, BumpScaleId);

        // 맵이 있을 때만 키워드를 켠다. 키워드는 런타임에 바꿔도 되도록 셰이더가 multi_compile 로 선언했다.
        Texture bumpMap = source.HasProperty(BumpMapId) ? source.GetTexture(BumpMapId) : null;
        target.SetTexture(BumpMapId, bumpMap);
        SetKeyword(target, NormalMapKeyword, bumpMap != null);

        Texture specGlossMap = source.HasProperty(SpecGlossMapId) ? source.GetTexture(SpecGlossMapId) : null;
        target.SetTexture(SpecGlossMapId, specGlossMap);
        SetKeyword(target, SpecGlossMapKeyword, specGlossMap != null);
    }

    private static void SetKeyword(Material material, string keyword, bool enabled)
    {
        if (enabled)
        {
            material.EnableKeyword(keyword);
        }
        else
        {
            material.DisableKeyword(keyword);
        }
    }

    private static void CopyColor(Material source, Material target, int propertyId)
    {
        if (source.HasProperty(propertyId) && target.HasProperty(propertyId))
        {
            target.SetColor(propertyId, source.GetColor(propertyId));
        }
    }

    private static void CopyFloat(Material source, Material target, int propertyId)
    {
        if (source.HasProperty(propertyId) && target.HasProperty(propertyId))
        {
            target.SetFloat(propertyId, source.GetFloat(propertyId));
        }
    }

    private static Texture GetMainTexture(Material material)
    {
        if (material == null)
        {
            return null;
        }

        if (material.HasProperty(BaseMapId) && material.GetTexture(BaseMapId) != null)
        {
            return material.GetTexture(BaseMapId);
        }

        if (material.HasProperty(MainTexId) && material.GetTexture(MainTexId) != null)
        {
            return material.GetTexture(MainTexId);
        }

        if (material.HasProperty(MainTextureId))
        {
            return material.GetTexture(MainTextureId);
        }

        return null;
    }

    private void RestoreOriginalVisuals()
    {
        if (_originalMaterials == null || _runtimeBurnMaterials == null || _originalPropertyBlocks == null)
        {
            return;
        }

        for (int i = 0; i < _targetRenderers.Length; i++)
        {
            if (_targetRenderers[i] != null)
            {
                _targetRenderers[i].sharedMaterials = _originalMaterials[i];
                _targetRenderers[i].SetPropertyBlock(_originalPropertyBlocks[i]);
            }

            for (int j = 0; j < _runtimeBurnMaterials[i].Length; j++)
            {
                if (_runtimeBurnMaterials[i][j] != null)
                {
                    Destroy(_runtimeBurnMaterials[i][j]);
                }
            }
        }

        _originalMaterials = null;
        _runtimeBurnMaterials = null;
        _originalPropertyBlocks = null;
    }
}
