using System.Collections;
using UnityEngine;

// 사망 애니메이션 이벤트에 맞춰 엘리트의 메시를 Burn 디졸브하고 루트를 비활성화한다.
public class EliteDeathDissolve : MonoBehaviour
{
    private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
    private static readonly int MainTextureId = Shader.PropertyToID("_MainTexture");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private const float VisibleCutoff = 1f;
    private const float DissolvedCutoff = 0f;

    [Tooltip("비워두면 자식의 모든 Renderer를 대상으로 사용한다.")]
    [SerializeField] private Renderer[] _targetRenderers;

    [Tooltip("DissolveShader의 Burn 머티리얼")]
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

                Texture mainTexture = GetMainTexture(originalMaterials[j]);
                if (mainTexture != null)
                {
                    burnMaterial.SetTexture(MainTextureId, mainTexture);
                }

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
