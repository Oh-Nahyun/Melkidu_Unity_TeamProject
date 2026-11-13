using UnityEngine;
using UnityEngine.Rendering;

// 스테이지의 하늘·달빛·안개·후처리를 전투 프리셋(붉은 밤)과 클리어 프리셋(고요한 밤) 사이에서 섞는다.
// 섞는 비율(_skyBlend 등)은 Timeline(TL_StageClear)이 움직이고, 이 스크립트는 그 값을 씬에 넣기만 한다.
// 핏빛 번짐(_bloodSpread)은 하늘에서 달을 중심으로 반경 안쪽만 전투 하늘로 그린다(보스 등장, TL_BossEntry).
// 씬의 원래 설정(스카이박스·안개·주변광·조명·반사)은 실행 중에만 바꾸고, 꺼질 때 되돌린다.
public class StageAtmosphere : MonoBehaviour
{
    private static readonly int ZenithColorId = Shader.PropertyToID("_ZenithColor");
    private static readonly int HorizonColorId = Shader.PropertyToID("_HorizonColor");
    private static readonly int CloudDarkColorId = Shader.PropertyToID("_CloudDarkColor");
    private static readonly int CloudLitColorId = Shader.PropertyToID("_CloudLitColor");
    private static readonly int CloudCoverageId = Shader.PropertyToID("_CloudCoverage");
    private static readonly int CloudHorizonLitId = Shader.PropertyToID("_CloudHorizonLit");
    private static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
    private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
    private static readonly int MoonIntensityId = Shader.PropertyToID("_MoonIntensity");
    private static readonly int HaloStrengthId = Shader.PropertyToID("_HaloStrength");
    private static readonly int StarStrengthId = Shader.PropertyToID("_StarStrength");
    private static readonly int BloodSpreadId = Shader.PropertyToID("_BloodSpread");
    private static readonly int BloodZenithColorId = Shader.PropertyToID("_BloodZenithColor");
    private static readonly int BloodHorizonColorId = Shader.PropertyToID("_BloodHorizonColor");
    private static readonly int BloodMoonColorId = Shader.PropertyToID("_BloodMoonColor");
    private static readonly int BloodMoonIntensityId = Shader.PropertyToID("_BloodMoonIntensity");
    private static readonly int BloodHaloStrengthId = Shader.PropertyToID("_BloodHaloStrength");
    private static readonly int BloodStarStrengthId = Shader.PropertyToID("_BloodStarStrength");
    private static readonly int BloodCloudCoverageId = Shader.PropertyToID("_BloodCloudCoverage");
    private static readonly int BloodCloudDarkColorId = Shader.PropertyToID("_BloodCloudDarkColor");
    private static readonly int BloodCloudLitColorId = Shader.PropertyToID("_BloodCloudLitColor");
    private static readonly int BloodCloudHorizonLitId = Shader.PropertyToID("_BloodCloudHorizonLit");

    // 하늘 비율 중 달 색이 바뀌는 구간: 붉은 안개가 조금 걷힌 뒤 바뀌기 시작해 끝나기 전에 다 바뀐다
    private const float MoonChangeStart = 0.15f;
    private const float MoonChangeEnd = 0.85f;

    // 하늘 비율 중 별이 뜨는 구간
    private const float StarStart = 0.45f;

    [Header("프리셋")]
    [SerializeField]
    private AtmosphereState _combatState;

    [Tooltip("클리어 후 고요한 밤. ATM_Calm_BlueMoon(푸른 달) / ATM_Calm_GoldMoon(샛노란 달) 중에서 고른다")]
    [SerializeField]
    private AtmosphereState _calmState;

    [Header("하늘")]
    [SerializeField]
    private Material _skyMaterial;

    [Tooltip("달이 뜬 방위(도). 0 = 월드 +Z, 시계 방향")]
    [SerializeField]
    private float _moonAzimuth = 200f;

    [Tooltip("달 높이(도)")]
    [Range(5f, 80f)]
    [SerializeField]
    private float _moonElevation = 17f;

    [Tooltip("달빛이 비추는 높이(도). 하늘의 달보다 높게 두면 화면이 어느 쪽을 보든 땅과 캐릭터가 밝게 보인다")]
    [Range(10f, 89f)]
    [SerializeField]
    private float _lightElevation = 55f;

    [Header("씬 연결 (배치 메뉴가 채운다)")]
    [Tooltip("달빛으로 쓸 Directional Light. 색·세기·방향을 실행 중에만 바꾼다")]
    [SerializeField]
    private Light _moonLight;

    [Tooltip("밤에 꺼 둘 다른 Directional Light")]
    [SerializeField]
    private Light[] _silencedLights;

    [SerializeField]
    private ReflectionProbe[] _reflectionProbes;

    [Tooltip("불씨·재·먼지·땅안개가 따라다닐 대상(플레이어)")]
    [SerializeField]
    private Transform _followTarget;

    [SerializeField]
    private Transform _particleRoot;

    [Header("후처리")]
    [SerializeField]
    private Volume _combatVolume;

    [SerializeField]
    private Volume _calmVolume;

    [Tooltip("마지막 적 처치 순간 색이 빠지는 짧은 Volume")]
    [SerializeField]
    private Volume _beatVolume;

    [Header("섞는 비율 (Timeline이 움직인다, 0 = 전투, 1 = 클리어)")]
    [Range(0f, 1f)]
    [SerializeField]
    private float _skyBlend;

    [Range(0f, 1f)]
    [SerializeField]
    private float _lightBlend;

    [Range(0f, 1f)]
    [SerializeField]
    private float _fogBlend;

    [Range(0f, 1f)]
    [SerializeField]
    private float _postBlend;

    [Range(0f, 1f)]
    [SerializeField]
    private float _beatWeight;

    [Tooltip("하늘에서 달을 중심으로 전투 하늘(핏빛)이 번진 정도. 0 = 없음, 1 = 하늘 전체")]
    [Range(0f, 1f)]
    [SerializeField]
    private float _bloodSpread;

    private Material _skyInstance;
    private SceneSnapshot _snapshot;
    private LensFlareComponentSRP[] _moonFlares;
    private bool[] _moonFlaresEnabled;

    public AtmosphereState CalmState => _calmState;

    private void OnEnable()
    {
        if (_combatState == null || _calmState == null || _skyMaterial == null)
        {
            Debug.LogWarning("[StageAtmosphere] 프리셋 또는 하늘 머티리얼이 비어 있어 분위기를 바꾸지 않습니다.", this);
            enabled = false;
            return;
        }

        _snapshot = SceneSnapshot.Capture(_moonLight, _silencedLights, _reflectionProbes);
        _skyInstance = new Material(_skyMaterial);
        RenderSettings.skybox = _skyInstance;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        SilenceLights();
        HideMoonFlares();
        AssignVolumeProfiles();
        Apply();
    }

    private void OnDisable()
    {
        if (_skyInstance == null)
            return;

        _snapshot.Restore(_moonLight, _silencedLights, _reflectionProbes);
        RestoreMoonFlares();
        Destroy(_skyInstance);
        _skyInstance = null;
    }

    private void OnValidate()
    {
        // 실행 중에 프리셋을 바꾸면 바로 반영한다(푸른 달 ↔ 샛노란 달 비교용)
        if (Application.isPlaying && _skyInstance != null)
            AssignVolumeProfiles();
    }

    private void LateUpdate()
    {
        if (_followTarget != null && _particleRoot != null)
            _particleRoot.position = _followTarget.position;

        Apply();
    }

    private void SilenceLights()
    {
        if (_silencedLights == null)
            return;

        foreach (Light sceneLight in _silencedLights)
        {
            if (sceneLight != null)
                sceneLight.enabled = false;
        }
    }

    // 낮 해에 맞춰 둔 렌즈 플레어(빛줄기·번짐)는 밤하늘 달과 어울리지 않아 실행 중에만 끈다
    private void HideMoonFlares()
    {
        _moonFlares = _moonLight != null ? _moonLight.GetComponentsInChildren<LensFlareComponentSRP>(true) : new LensFlareComponentSRP[0];
        _moonFlaresEnabled = new bool[_moonFlares.Length];
        for (int i = 0; i < _moonFlares.Length; i++)
        {
            _moonFlaresEnabled[i] = _moonFlares[i].enabled;
            _moonFlares[i].enabled = false;
        }
    }

    private void RestoreMoonFlares()
    {
        if (_moonFlares == null)
            return;

        for (int i = 0; i < _moonFlares.Length; i++)
        {
            if (_moonFlares[i] != null)
                _moonFlares[i].enabled = _moonFlaresEnabled[i];
        }
    }

    private void AssignVolumeProfiles()
    {
        if (_combatVolume != null)
            _combatVolume.sharedProfile = _combatState.VolumeProfile;

        if (_calmVolume != null)
            _calmVolume.sharedProfile = _calmState.VolumeProfile;
    }

    private void Apply()
    {
        ApplySky();
        ApplyLight();
        ApplyFog();
        ApplyPost();
    }

    private void ApplySky()
    {
        float moonT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MoonChangeStart, MoonChangeEnd, _skyBlend));
        float starT = Mathf.InverseLerp(StarStart, 1f, _skyBlend);
        AtmosphereState a = _combatState;
        AtmosphereState b = _calmState;

        _skyInstance.SetColor(ZenithColorId, Color.Lerp(a.ZenithColor, b.ZenithColor, _skyBlend));
        _skyInstance.SetColor(HorizonColorId, Color.Lerp(a.HorizonColor, b.HorizonColor, _skyBlend));
        _skyInstance.SetColor(CloudDarkColorId, Color.Lerp(a.CloudDarkColor, b.CloudDarkColor, _skyBlend));
        _skyInstance.SetColor(CloudLitColorId, Color.Lerp(a.CloudLitColor, b.CloudLitColor, moonT));
        _skyInstance.SetFloat(CloudCoverageId, Mathf.Lerp(a.CloudCoverage, b.CloudCoverage, _skyBlend));
        _skyInstance.SetFloat(CloudHorizonLitId, Mathf.Lerp(a.CloudHorizonLit, b.CloudHorizonLit, _skyBlend));
        _skyInstance.SetColor(MoonColorId, Color.Lerp(a.MoonColor, b.MoonColor, moonT));
        _skyInstance.SetFloat(MoonIntensityId, Mathf.Lerp(a.MoonIntensity, b.MoonIntensity, moonT));
        _skyInstance.SetFloat(HaloStrengthId, Mathf.Lerp(a.HaloStrength, b.HaloStrength, moonT));
        _skyInstance.SetFloat(StarStrengthId, Mathf.Lerp(a.StarStrength, b.StarStrength, starT));
        _skyInstance.SetVector(MoonDirId, MoonDirection());
        ApplyBloodSpread();
    }

    // 번진 안쪽은 전투 프리셋 값 그대로 그린다
    private void ApplyBloodSpread()
    {
        AtmosphereState combat = _combatState;
        _skyInstance.SetFloat(BloodSpreadId, _bloodSpread);
        _skyInstance.SetColor(BloodZenithColorId, combat.ZenithColor);
        _skyInstance.SetColor(BloodHorizonColorId, combat.HorizonColor);
        _skyInstance.SetColor(BloodMoonColorId, combat.MoonColor);
        _skyInstance.SetFloat(BloodMoonIntensityId, combat.MoonIntensity);
        _skyInstance.SetFloat(BloodHaloStrengthId, combat.HaloStrength);
        _skyInstance.SetFloat(BloodStarStrengthId, combat.StarStrength);
        _skyInstance.SetFloat(BloodCloudCoverageId, combat.CloudCoverage);
        _skyInstance.SetColor(BloodCloudDarkColorId, combat.CloudDarkColor);
        _skyInstance.SetColor(BloodCloudLitColorId, combat.CloudLitColor);
        _skyInstance.SetFloat(BloodCloudHorizonLitId, combat.CloudHorizonLit);
    }

    private void ApplyLight()
    {
        AtmosphereState a = _combatState;
        AtmosphereState b = _calmState;
        float t = _lightBlend;

        if (_moonLight != null)
        {
            _moonLight.color = Color.Lerp(a.LightColor, b.LightColor, t);
            _moonLight.intensity = Mathf.Lerp(a.LightIntensity, b.LightIntensity, t);
            Vector3 lightDir = Quaternion.Euler(-_lightElevation, _moonAzimuth, 0f) * Vector3.forward;
            _moonLight.transform.rotation = Quaternion.LookRotation(-lightDir);
        }

        RenderSettings.ambientSkyColor = Color.Lerp(a.AmbientSkyColor, b.AmbientSkyColor, t);
        RenderSettings.ambientEquatorColor = Color.Lerp(a.AmbientEquatorColor, b.AmbientEquatorColor, t);
        RenderSettings.ambientGroundColor = Color.Lerp(a.AmbientGroundColor, b.AmbientGroundColor, t);

        float reflection = Mathf.Lerp(a.ReflectionIntensity, b.ReflectionIntensity, t);
        RenderSettings.reflectionIntensity = reflection;
        if (_reflectionProbes == null)
            return;

        foreach (ReflectionProbe probe in _reflectionProbes)
        {
            if (probe != null)
                probe.intensity = reflection;
        }
    }

    private void ApplyFog()
    {
        RenderSettings.fogColor = Color.Lerp(_combatState.FogColor, _calmState.FogColor, _fogBlend);
        RenderSettings.fogDensity = Mathf.Lerp(_combatState.FogDensity, _calmState.FogDensity, _fogBlend);
    }

    private void ApplyPost()
    {
        if (_combatVolume != null)
            _combatVolume.weight = 1f - _postBlend;

        if (_calmVolume != null)
            _calmVolume.weight = _postBlend;

        if (_beatVolume != null)
            _beatVolume.weight = _beatWeight;
    }

    private Vector3 MoonDirection()
    {
        return Quaternion.Euler(-_moonElevation, _moonAzimuth, 0f) * Vector3.forward;
    }

    // 실행 전 씬 설정. 꺼질 때 그대로 되돌린다
    private struct SceneSnapshot
    {
        private Material _skybox;
        private bool _fog;
        private FogMode _fogMode;
        private Color _fogColor;
        private float _fogDensity;
        private AmbientMode _ambientMode;
        private Color _ambientSky;
        private Color _ambientEquator;
        private Color _ambientGround;
        private float _reflectionIntensity;
        private Color _lightColor;
        private float _lightIntensity;
        private Quaternion _lightRotation;
        private bool[] _silencedEnabled;
        private float[] _probeIntensities;

        public static SceneSnapshot Capture(Light moonLight, Light[] silenced, ReflectionProbe[] probes)
        {
            var s = new SceneSnapshot
            {
                _skybox = RenderSettings.skybox,
                _fog = RenderSettings.fog,
                _fogMode = RenderSettings.fogMode,
                _fogColor = RenderSettings.fogColor,
                _fogDensity = RenderSettings.fogDensity,
                _ambientMode = RenderSettings.ambientMode,
                _ambientSky = RenderSettings.ambientSkyColor,
                _ambientEquator = RenderSettings.ambientEquatorColor,
                _ambientGround = RenderSettings.ambientGroundColor,
                _reflectionIntensity = RenderSettings.reflectionIntensity,
            };

            if (moonLight != null)
            {
                s._lightColor = moonLight.color;
                s._lightIntensity = moonLight.intensity;
                s._lightRotation = moonLight.transform.rotation;
            }

            int silencedCount = silenced == null ? 0 : silenced.Length;
            s._silencedEnabled = new bool[silencedCount];
            for (int i = 0; i < silencedCount; i++)
                s._silencedEnabled[i] = silenced[i] != null && silenced[i].enabled;

            int probeCount = probes == null ? 0 : probes.Length;
            s._probeIntensities = new float[probeCount];
            for (int i = 0; i < probeCount; i++)
                s._probeIntensities[i] = probes[i] != null ? probes[i].intensity : 1f;

            return s;
        }

        public void Restore(Light moonLight, Light[] silenced, ReflectionProbe[] probes)
        {
            RenderSettings.skybox = _skybox;
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogDensity = _fogDensity;
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientSkyColor = _ambientSky;
            RenderSettings.ambientEquatorColor = _ambientEquator;
            RenderSettings.ambientGroundColor = _ambientGround;
            RenderSettings.reflectionIntensity = _reflectionIntensity;

            if (moonLight != null)
            {
                moonLight.color = _lightColor;
                moonLight.intensity = _lightIntensity;
                moonLight.transform.rotation = _lightRotation;
            }

            for (int i = 0; i < _silencedEnabled.Length && i < silenced.Length; i++)
            {
                if (silenced[i] != null)
                    silenced[i].enabled = _silencedEnabled[i];
            }

            for (int i = 0; i < _probeIntensities.Length && i < probes.Length; i++)
            {
                if (probes[i] != null)
                    probes[i].intensity = _probeIntensities[i];
            }
        }
    }
}
