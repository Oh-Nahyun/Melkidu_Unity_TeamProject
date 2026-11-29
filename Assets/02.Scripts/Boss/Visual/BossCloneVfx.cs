using System.Collections.Generic;
using UnityEngine;

// 보스 분신 연출 (패턴 9 쌍검 스킬 모방). 보스 루트에 붙인다.
// 분신을 세우는 순간 보스 메시를 스냅샷(BakeMesh)으로 떠서, 보스와 같은 재질 그대로 분신 자리마다 세운다.
// 나타날 때는 은신처럼 검은 연기가 터진다. 보스가 닿은 분신은 플레이어 쌍검 스킬처럼 몸 모양대로 검붉은 연기가 맺혔다 풀어지며
// 불씨가 흩날린다 (BurnClone). 스킬이 끊겨 남은 분신은 연기와 함께 지운다 (VanishAll)
public class BossCloneVfx : MonoBehaviour
{
    [Header("한 번에 세울 수 있는 분신 수")]
    [SerializeField, Min(1)] private int _maxClones = 5;

    [Header("분신이 나타날 때와 사라질 때 터지는 연기 (비워두면 없음. 끝나면 스스로 사라지는 프리팹)")]
    [SerializeField] private GameObject _appearEffectPrefab;

    [SerializeField] private GameObject _vanishEffectPrefab;

    [Header("보스가 닿은 분신이 타 없어질 때 : 흩날리는 불씨, 몸 모양대로 맺히는 연기와 그 입자 수 (플레이어 쌍검 스킬과 같은 프리팹, 비워두면 없음)")]
    [SerializeField] private ParticleSystem _burnEffectPrefab;

    [SerializeField] private ParticleSystem _bodySmokePrefab;
    [SerializeField, Min(0)] private int _bodySmokeCount = 450;

    // 분신 하나 : 보스 메시 조각과 스냅샷 메시
    private sealed class Clone
    {
        public GameObject Root;
        public MeshRenderer[] Renderers;
        public Mesh[] BakedMeshes;
    }

    // 스냅샷 원본 : 보스 몸(스킨드 메시)과 손에 든 검
    private SkinnedMeshRenderer[] _skinnedSources;
    private MeshRenderer[] _swordSources;

    private readonly List<Clone> _clones = new List<Clone>();

    // 몸 모양 연기를 뿜는 파티클 (처음 쓸 때 하나 만들어 재사용)과 정점 읽기 버퍼
    private ParticleSystem _bodySmoke;
    private readonly List<Vector3> _smokeVertices = new List<Vector3>();

    private void Awake()
    {
        _skinnedSources = GetComponentsInChildren<SkinnedMeshRenderer>(true);

        // 검 트레일·예고 표시처럼 실행 중에 만든 메시는 빼고, 검 트레일이 붙은 검 메시만 쓴다
        var swords = new List<MeshRenderer>();

        foreach (BossSwordTrail trail in GetComponentsInChildren<BossSwordTrail>(true))
        {
            if (trail.TryGetComponent(out MeshRenderer swordRenderer))
                swords.Add(swordRenderer);
        }

        _swordSources = swords.ToArray();
    }

    private void OnDestroy()
    {
        foreach (Clone clone in _clones)
        {
            foreach (Mesh mesh in clone.BakedMeshes)
            {
                if (mesh != null) Destroy(mesh);
            }

            if (clone.Root != null) Destroy(clone.Root);
        }

        if (_bodySmoke != null)
            Destroy(_bodySmoke.gameObject);
    }

    // 분신 자리마다 지금 자세의 보스 스냅샷을 세운다
    public void SummonClones(IReadOnlyList<Pose> poses)
    {
        int count = Mathf.Min(poses.Count, _maxClones);

        for (int i = 0; i < count; i++)
        {
            Clone clone = GetClone(i);
            BakePose(clone);

            clone.Root.transform.SetPositionAndRotation(poses[i].position, poses[i].rotation);
            clone.Root.SetActive(true);

            PlayEffect(_appearEffectPrefab, poses[i].position, poses[i].rotation);
        }

        for (int i = count; i < _clones.Count; i++)
        {
            _clones[i].Root.SetActive(false);
        }
    }

    // 보스가 닿은 분신을 태워 없앤다 : 분신 실루엣대로 검붉은 연기를 맺히게 하고 불씨를 흩날린 뒤 분신을 지운다 (플레이어 쌍검 스킬과 같은 연출)
    public void BurnClone(int index)
    {
        if (index < 0 || index >= _clones.Count || !_clones[index].Root.activeSelf) return;

        Clone clone = _clones[index];
        EmitBodySmoke(clone);

        if (_burnEffectPrefab != null)
            Instantiate(_burnEffectPrefab, clone.Root.transform.position, clone.Root.transform.rotation);

        clone.Root.SetActive(false);
    }

    // 분신 조각들의 정점 위치에서 연기 입자를 뿜어 처음엔 분신과 같은 실루엣으로 보이게 한다.
    // 조각마다 크기(경계 상자 크기)에 비례해 입자를 나눈다. 정점을 읽을 수 없는 조각(읽기 꺼진 검 메시 등)은 뺀다
    private void EmitBodySmoke(Clone clone)
    {
        if (_bodySmokePrefab == null || _bodySmokeCount <= 0) return;

        if (_bodySmoke == null)
            _bodySmoke = Instantiate(_bodySmokePrefab);

        float totalWeight = 0f;

        foreach (MeshRenderer part in clone.Renderers)
        {
            totalWeight += GetSmokeWeight(part);
        }

        if (totalWeight <= 0f) return;

        var emitParams = new ParticleSystem.EmitParams { applyShapeToPosition = false };

        foreach (MeshRenderer part in clone.Renderers)
        {
            float weight = GetSmokeWeight(part);

            if (weight <= 0f) continue;

            int count = Mathf.RoundToInt(_bodySmokeCount * weight / totalWeight);

            if (count <= 0) continue;

            part.GetComponent<MeshFilter>().sharedMesh.GetVertices(_smokeVertices);

            if (_smokeVertices.Count == 0) continue;

            Matrix4x4 toWorld = part.transform.localToWorldMatrix;

            for (int i = 0; i < count; i++)
            {
                emitParams.position = toWorld.MultiplyPoint3x4(_smokeVertices[Random.Range(0, _smokeVertices.Count)]);
                _bodySmoke.Emit(emitParams, 1);
            }
        }
    }

    // 보이는 조각이고 정점을 읽을 수 있으면, 경계 상자 크기의 제곱(대략 겉넓이)을 연기 비중으로 쓴다
    private static float GetSmokeWeight(MeshRenderer part)
    {
        if (!part.gameObject.activeInHierarchy) return 0f;

        Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;

        if (mesh == null || !mesh.isReadable) return 0f;

        return part.bounds.size.sqrMagnitude;
    }

    // 분신을 검은 연기와 함께 지운다 (스킬이 끊겨 남은 분신)
    public void VanishClone(int index)
    {
        if (index < 0 || index >= _clones.Count || !_clones[index].Root.activeSelf) return;

        Transform cloneTransform = _clones[index].Root.transform;
        PlayEffect(_vanishEffectPrefab, cloneTransform.position, cloneTransform.rotation);

        _clones[index].Root.SetActive(false);
    }

    // 스킬이 끝나거나 끊기면 남은 분신을 모두 지운다
    public void VanishAll()
    {
        for (int i = 0; i < _clones.Count; i++)
        {
            VanishClone(i);
        }
    }

    private static void PlayEffect(GameObject effectPrefab, Vector3 position, Quaternion rotation)
    {
        if (effectPrefab == null) return;

        Instantiate(effectPrefab, position, rotation);
    }

    private Clone GetClone(int index)
    {
        while (_clones.Count <= index)
        {
            _clones.Add(CreateClone($"BossSkillCopyClone_{_clones.Count}"));
        }

        return _clones[index];
    }

    // 원본 메시 조각마다 MeshFilter/MeshRenderer 한 쌍을 만든다. 스킨드 메시는 스냅샷용 메시를 미리 만들어 재사용한다
    private Clone CreateClone(string cloneName)
    {
        var root = new GameObject(cloneName);
        int partCount = _skinnedSources.Length + _swordSources.Length;
        var clone = new Clone
        {
            Root = root,
            Renderers = new MeshRenderer[partCount],
            BakedMeshes = new Mesh[_skinnedSources.Length]
        };

        for (int i = 0; i < partCount; i++)
        {
            var part = new GameObject($"Part_{i}");
            part.transform.SetParent(root.transform, false);
            part.AddComponent<MeshFilter>();
            clone.Renderers[i] = part.AddComponent<MeshRenderer>();
        }

        for (int i = 0; i < _skinnedSources.Length; i++)
        {
            clone.BakedMeshes[i] = new Mesh { name = $"{cloneName}_{i}" };
        }

        root.SetActive(false);
        return clone;
    }

    // 지금 보이는 조각만 보스와 같은 재질로 옮긴다. 위치는 보스 기준 상대 위치로 맞춘다
    private void BakePose(Clone clone)
    {
        for (int i = 0; i < _skinnedSources.Length; i++)
        {
            SkinnedMeshRenderer source = _skinnedSources[i];
            MeshRenderer target = clone.Renderers[i];
            bool isVisible = source.enabled && source.gameObject.activeInHierarchy;
            target.gameObject.SetActive(isVisible);

            if (!isVisible) continue;

            source.BakeMesh(clone.BakedMeshes[i], true);
            SetupPart(target, clone.BakedMeshes[i], source, Vector3.one);
        }

        for (int i = 0; i < _swordSources.Length; i++)
        {
            MeshRenderer source = _swordSources[i];
            MeshRenderer target = clone.Renderers[_skinnedSources.Length + i];
            MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
            bool isVisible = source.enabled && source.gameObject.activeInHierarchy
                             && sourceFilter != null && sourceFilter.sharedMesh != null;
            target.gameObject.SetActive(isVisible);

            if (!isVisible) continue;

            SetupPart(target, sourceFilter.sharedMesh, source, source.transform.lossyScale);
        }
    }

    private void SetupPart(MeshRenderer target, Mesh mesh, Renderer source, Vector3 scale)
    {
        target.GetComponent<MeshFilter>().sharedMesh = mesh;
        target.sharedMaterials = source.sharedMaterials;
        target.shadowCastingMode = source.shadowCastingMode;
        target.receiveShadows = source.receiveShadows;

        Transform part = target.transform;
        Transform sourceTransform = source.transform;
        part.localPosition = transform.InverseTransformPoint(sourceTransform.position);
        part.localRotation = Quaternion.Inverse(transform.rotation) * sourceTransform.rotation;
        part.localScale = scale;
    }
}
