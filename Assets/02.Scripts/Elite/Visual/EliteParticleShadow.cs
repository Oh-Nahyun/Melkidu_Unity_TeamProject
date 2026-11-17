using UnityEngine;
using UnityEngine.Rendering;

// URP 파티클 셰이더에는 그림자 패스가 없어 날아가는 돌 같은 메시 파티클이 그림자를 드리우지 못한다.
// 파티클을 매 프레임 메시로 구워 그림자만 그리는 렌더러로 대신 드리운다.
[RequireComponent(typeof(ParticleSystemRenderer))]
public class EliteParticleShadow : MonoBehaviour
{
    // 그림자 패스가 있는 셰이더. 그림자만 그리므로 머티리얼 색은 쓰지 않는다.
    private const string ShadowShaderName = "Universal Render Pipeline/Lit";
    private const string SurfaceProperty = "_Surface";

    // URP 머티리얼의 _Surface 값. 0이 불투명이다.
    private const float OpaqueSurface = 0f;

    private static Material _shadowMaterial;

    private ParticleSystemRenderer _source;
    private Mesh _bakedMesh;
    private GameObject _shadowObject;

    // 불투명 머티리얼을 쓰는 메시 파티클(돌 조각 등)에만 붙인다. 바람·빛 같은 반투명 파티클은 그림자를 드리우지 않는다.
    public static void AttachToSolidParticles(GameObject root)
    {
        if (root == null)
        {
            return;
        }

        foreach (ParticleSystemRenderer particleRenderer in root.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            if (IsSolidMeshParticle(particleRenderer) && !particleRenderer.TryGetComponent(out EliteParticleShadow _))
            {
                particleRenderer.gameObject.AddComponent<EliteParticleShadow>();
            }
        }
    }

    private static bool IsSolidMeshParticle(ParticleSystemRenderer particleRenderer)
    {
        if (particleRenderer.renderMode != ParticleSystemRenderMode.Mesh)
        {
            return false;
        }

        Material material = particleRenderer.sharedMaterial;
        return material != null
            && material.HasProperty(SurfaceProperty)
            && Mathf.Approximately(material.GetFloat(SurfaceProperty), OpaqueSurface);
    }

    private static Material GetShadowMaterial()
    {
        if (_shadowMaterial == null)
        {
            var shader = Shader.Find(ShadowShaderName);
            if (shader != null)
            {
                _shadowMaterial = new Material(shader) { name = "EliteParticleShadow (Runtime)" };
            }
        }

        return _shadowMaterial;
    }

    private void Awake()
    {
        _source = GetComponent<ParticleSystemRenderer>();

        Material material = GetShadowMaterial();
        if (material == null)
        {
            Debug.LogWarning($"[EliteParticleShadow] {ShadowShaderName} 셰이더를 찾지 못해 파티클 그림자를 그리지 않습니다.", this);
            enabled = false;
            return;
        }

        _bakedMesh = new Mesh { name = $"{name} Shadow Mesh" };
        _bakedMesh.MarkDynamic();

        // 구운 메시에는 파티클 크기가 이미 들어 있다. 부모 아래에 두면 투사체 크기 배율이 한 번 더 곱해지므로 부모 없이 두고 위치·회전만 따라간다.
        _shadowObject = new GameObject($"{name} Shadow");
        _shadowObject.AddComponent<MeshFilter>().sharedMesh = _bakedMesh;

        MeshRenderer shadowRenderer = _shadowObject.AddComponent<MeshRenderer>();
        shadowRenderer.sharedMaterial = material;
        shadowRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        shadowRenderer.receiveShadows = false;
        shadowRenderer.lightProbeUsage = LightProbeUsage.Off;
        shadowRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void OnEnable()
    {
        if (_shadowObject != null)
        {
            _shadowObject.SetActive(true);
        }
    }

    private void OnDisable()
    {
        if (_shadowObject != null)
        {
            _shadowObject.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (_bakedMesh == null)
        {
            return;
        }

        // 로컬 공간 파티클은 파티클 시스템 기준 좌표로 구워진다. 그래서 그림자 오브젝트를 파티클 시스템 위치·회전에 맞춘다.
        _source.BakeMesh(_bakedMesh, ParticleSystemBakeMeshOptions.Default);
        _shadowObject.transform.SetPositionAndRotation(transform.position, transform.rotation);
    }

    private void OnDestroy()
    {
        if (_shadowObject != null)
        {
            Destroy(_shadowObject);
        }

        if (_bakedMesh != null)
        {
            Destroy(_bakedMesh);
        }
    }
}
