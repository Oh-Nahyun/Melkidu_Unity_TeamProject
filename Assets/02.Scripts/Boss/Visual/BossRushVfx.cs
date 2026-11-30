using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 보스 패턴 4 (은신 후 내려찍기) 의 돌진 연출. VFX_BossRushSmoke 루트에 붙인다.
// 패턴이 보스 아래에 생성한 뒤 Bind 로 보스를 알려 주고, 돌진하는 동안 Play, 멈추면 Stop 을 부른다.
// 돌진하는 동안 파티클(연기·불씨·뒤쪽 바람 선·까마귀 깃털)을 뿜고, 보스 자세의 잔상을 지나간 자리에 남기며, 화면에 모션 블러를 건다
[RequireComponent(typeof(ParticleSystem))]
public class BossRushVfx : MonoBehaviour
{
    [Header("잔상 재질 (비워두면 잔상 없음, 예: M_BossAfterimage)")]
    [SerializeField] private Material _afterimageMaterial;

    // 잔상 사이 거리는 첫 간격에서 시작해 잔상을 남길 때마다 비율만큼 줄어든다.
    // 먼저 남은(보스에서 먼) 잔상일수록 넓게, 보스 가까이 새로 남은 잔상일수록 촘촘하게 놓인다
    [Header("첫 잔상과 두 번째 잔상 사이 거리 (m)")]
    [SerializeField, Min(0.01f)] private float _afterimageFirstSpacing = 0.9f;

    [Header("잔상을 남길 때마다 다음 간격에 곱하는 비율 (1보다 작을수록 빨리 촘촘해진다)")]
    [SerializeField, Range(0.1f, 1f)] private float _afterimageSpacingRatio = 0.8f;

    [Header("가장 촘촘한 잔상 간격 (m)")]
    [SerializeField, Min(0.01f)] private float _afterimageMinSpacing = 0.25f;

    [Header("남은 잔상이 사라지는 시간 (초)")]
    [SerializeField, Min(0.01f)] private float _afterimageFadeTime = 0.4f;

    [Header("잔상이 처음 남을 때의 진하기")]
    [SerializeField, Range(0f, 1f)] private float _afterimageStartAlpha = 0.7f;

    [Header("한 번에 남아 있을 수 있는 잔상 수")]
    [SerializeField, Min(1)] private int _maxAfterimages = 12;

    [Header("모션 블러 : 돌진하는 동안만 화면에 건다 (카메라 Volume Mask 에 이 오브젝트의 레이어가 있어야 한다)")]
    [SerializeField] private bool _useMotionBlur = true;

    [SerializeField, Range(0f, 1f)] private float _motionBlurIntensity = 0.8f;
    [SerializeField, Range(0f, 0.2f)] private float _motionBlurClamp = 0.1f;

    [Header("모션 블러가 켜지는 시간 (초). 돌진이 끝나면 바로 꺼진다")]
    [SerializeField, Min(0.01f)] private float _motionBlurFadeInTime = 0.05f;

    [Header("씬의 다른 Volume 보다 앞서 적용되도록 하는 우선순위")]
    [SerializeField] private float _motionBlurPriority = 100f;

    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

    // 잔상 하나 : 보스 메시 조각의 스냅샷과, 잔상마다 따로 흐려지는 재질
    private sealed class Afterimage
    {
        public GameObject Root;
        public MeshRenderer[] Renderers;
        public Mesh[] BakedMeshes;
        public Material Material;
        public float SpawnTime;
    }

    private readonly List<Afterimage> _afterimages = new List<Afterimage>();

    /// <summary>
    /// 이 오브젝트와 자식의 돌진 파티클 (Play 하나로 자식까지 함께 재생된다)
    /// </summary>
    private ParticleSystem _particles;

    // 잔상 원본 : 보스 몸(스킨드 메시)과 손에 든 검
    private Transform _owner;
    private SkinnedMeshRenderer[] _skinnedSources;
    private MeshRenderer[] _swordSources;

    private Volume _motionBlurVolume;
    private VolumeProfile _motionBlurProfile;

    private bool _isPlaying;
    private int _nextAfterimage;

    // 마지막 잔상을 남긴 보스 위치와, 다음 잔상까지 보스가 움직여야 하는 거리
    private Vector3 _lastAfterimagePosition;
    private float _currentAfterimageSpacing;

    private void Awake()
    {
        _particles = GetComponent<ParticleSystem>();

        if (_useMotionBlur)
        {
            CreateMotionBlurVolume();
        }
    }

    private void OnDisable()
    {
        Stop();
    }

    private void OnDestroy()
    {
        foreach (Afterimage afterimage in _afterimages)
        {
            foreach (Mesh mesh in afterimage.BakedMeshes)
            {
                if (mesh != null) Destroy(mesh);
            }

            if (afterimage.Material != null) Destroy(afterimage.Material);
            if (afterimage.Root != null) Destroy(afterimage.Root);
        }

        if (_motionBlurProfile != null) Destroy(_motionBlurProfile);
    }

    private void Update()
    {
        // 첫 잔상(Play)과 둘째 잔상 사이는 첫 간격 그대로, 그 뒤로는 남길 때마다 간격을 좁힌다
        if (_isPlaying && HasMovedEnoughForAfterimage())
        {
            SpawnAfterimage();
            _currentAfterimageSpacing = Mathf.Max(_afterimageMinSpacing, _currentAfterimageSpacing * _afterimageSpacingRatio);
        }

        FadeAfterimages();
        UpdateMotionBlur();
    }

    // 잔상을 뜰 보스를 정한다. 보스 몸과 검 메시를 이때 모아 둔다
    public void Bind(Transform owner)
    {
        _owner = owner;
        _skinnedSources = owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);

        // 검 트레일·예고 표시처럼 실행 중에 만든 메시는 빼고, 검 트레일이 붙은 검 메시만 쓴다
        var swords = new List<MeshRenderer>();

        foreach (BossSwordTrail trail in owner.GetComponentsInChildren<BossSwordTrail>(true))
        {
            if (trail.TryGetComponent(out MeshRenderer swordRenderer))
                swords.Add(swordRenderer);
        }

        _swordSources = swords.ToArray();
    }

    // 돌진 시작 : 파티클을 켜고, 바로 첫 잔상을 남긴다
    public void Play()
    {
        _isPlaying = true;
        _currentAfterimageSpacing = _afterimageFirstSpacing;
        _particles.Play(true);
        SpawnAfterimage();
    }

    // 돌진 끝 : 이미 나온 연기·불씨·바람 선·깃털과 잔상, 모션 블러를 그 자리에서 모두 지운다
    public void Stop()
    {
        _isPlaying = false;

        if (_particles != null)
        {
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        foreach (Afterimage afterimage in _afterimages)
        {
            afterimage.Root.SetActive(false);
        }

        if (_motionBlurVolume != null)
        {
            _motionBlurVolume.weight = 0f;
            _motionBlurVolume.enabled = false;
        }
    }

    private void CreateMotionBlurVolume()
    {
        _motionBlurProfile = ScriptableObject.CreateInstance<VolumeProfile>();

        MotionBlur motionBlur = _motionBlurProfile.Add<MotionBlur>(true);
        motionBlur.mode.Override(MotionBlurMode.CameraAndObjects);
        motionBlur.quality.Override(MotionBlurQuality.High);
        motionBlur.intensity.Override(_motionBlurIntensity);
        motionBlur.clamp.Override(_motionBlurClamp);

        _motionBlurVolume = gameObject.AddComponent<Volume>();
        _motionBlurVolume.isGlobal = true;
        _motionBlurVolume.priority = _motionBlurPriority;
        _motionBlurVolume.sharedProfile = _motionBlurProfile;
        _motionBlurVolume.weight = 0f;
        _motionBlurVolume.enabled = false;
    }

    // 돌진하는 동안 빠르게 켠다. 끌 때는 Stop 이 바로 끈다. 꺼진 동안은 Volume 계산을 건너뛴다
    private void UpdateMotionBlur()
    {
        if (_motionBlurVolume == null || !_isPlaying) return;

        _motionBlurVolume.enabled = true;
        _motionBlurVolume.weight = Mathf.MoveTowards(_motionBlurVolume.weight, 1f, Time.deltaTime / _motionBlurFadeInTime);
    }

    private bool HasMovedEnoughForAfterimage()
    {
        if (_owner == null) return false;

        return (_owner.position - _lastAfterimagePosition).sqrMagnitude >= _currentAfterimageSpacing * _currentAfterimageSpacing;
    }

    // 지금 보스 자세를 스냅샷으로 떠서 그 자리에 남긴다. 가장 오래된 잔상부터 다시 쓴다
    private void SpawnAfterimage()
    {
        if (_owner == null) return;

        _lastAfterimagePosition = _owner.position;

        if (_afterimageMaterial == null) return;

        while (_afterimages.Count < _maxAfterimages)
        {
            _afterimages.Add(CreateAfterimage($"BossRushAfterimage_{_afterimages.Count}"));
        }

        Afterimage afterimage = _afterimages[_nextAfterimage];
        _nextAfterimage = (_nextAfterimage + 1) % _afterimages.Count;

        BakePose(afterimage);
        afterimage.SpawnTime = Time.time;
        afterimage.Material.SetFloat(AlphaId, _afterimageStartAlpha);
        afterimage.Root.SetActive(true);
    }

    private void FadeAfterimages()
    {
        foreach (Afterimage afterimage in _afterimages)
        {
            if (!afterimage.Root.activeSelf) continue;

            float progress = (Time.time - afterimage.SpawnTime) / _afterimageFadeTime;

            if (progress >= 1f)
            {
                afterimage.Root.SetActive(false);
                continue;
            }

            afterimage.Material.SetFloat(AlphaId, _afterimageStartAlpha * (1f - progress));
        }
    }

    // 원본 메시 조각마다 MeshFilter/MeshRenderer 한 쌍을 만든다. 스킨드 메시는 스냅샷용 메시를 미리 만들어 재사용한다
    private Afterimage CreateAfterimage(string afterimageName)
    {
        var root = new GameObject(afterimageName);
        int partCount = _skinnedSources.Length + _swordSources.Length;
        var afterimage = new Afterimage
        {
            Root = root,
            Renderers = new MeshRenderer[partCount],
            BakedMeshes = new Mesh[_skinnedSources.Length],
            Material = new Material(_afterimageMaterial)
        };

        for (int i = 0; i < partCount; i++)
        {
            var part = new GameObject($"Part_{i}");
            part.transform.SetParent(root.transform, false);
            part.AddComponent<MeshFilter>();

            MeshRenderer partRenderer = part.AddComponent<MeshRenderer>();
            partRenderer.sharedMaterial = afterimage.Material;
            partRenderer.shadowCastingMode = ShadowCastingMode.Off;
            partRenderer.receiveShadows = false;
            partRenderer.lightProbeUsage = LightProbeUsage.Off;
            partRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            afterimage.Renderers[i] = partRenderer;
        }

        for (int i = 0; i < _skinnedSources.Length; i++)
        {
            afterimage.BakedMeshes[i] = new Mesh { name = $"{afterimageName}_{i}" };
        }

        root.SetActive(false);
        return afterimage;
    }

    // 지금 보이는 조각만 옮긴다. 조각마다 원본과 같은 월드 위치·회전에 둔다
    private void BakePose(Afterimage afterimage)
    {
        afterimage.Root.transform.SetPositionAndRotation(_owner.position, _owner.rotation);

        for (int i = 0; i < _skinnedSources.Length; i++)
        {
            SkinnedMeshRenderer source = _skinnedSources[i];
            MeshRenderer target = afterimage.Renderers[i];
            bool isVisible = source.enabled && source.gameObject.activeInHierarchy;
            target.gameObject.SetActive(isVisible);

            if (!isVisible) continue;

            // useScale = true : 원본의 크기가 메시에 구워지므로 조각은 크기 1로 둔다
            source.BakeMesh(afterimage.BakedMeshes[i], true);
            SetupPart(target, afterimage.BakedMeshes[i], source.transform, Vector3.one);
        }

        for (int i = 0; i < _swordSources.Length; i++)
        {
            MeshRenderer source = _swordSources[i];
            MeshRenderer target = afterimage.Renderers[_skinnedSources.Length + i];
            MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
            bool isVisible = source.enabled && source.gameObject.activeInHierarchy
                             && sourceFilter != null && sourceFilter.sharedMesh != null;
            target.gameObject.SetActive(isVisible);

            if (!isVisible) continue;

            SetupPart(target, sourceFilter.sharedMesh, source.transform, source.transform.lossyScale);
        }
    }

    private static void SetupPart(MeshRenderer target, Mesh mesh, Transform source, Vector3 scale)
    {
        target.GetComponent<MeshFilter>().sharedMesh = mesh;

        Transform part = target.transform;
        part.SetPositionAndRotation(source.position, source.rotation);
        part.localScale = scale;
    }
}
