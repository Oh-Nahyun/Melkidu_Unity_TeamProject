using UnityEngine;
using UnityEngine.Rendering;

// 스테이지 분위기 한 장면의 값 묶음(하늘·달빛·안개·후처리).
// 전투(붉은 밤) 프리셋 1개와 클리어(고요한 밤) 프리셋 여러 개를 만들어 StageAtmosphere에 넣고, 그 사이를 섞는다.
// 색은 인스펙터에서 보이는 색 그대로 넣는다(Linear 변환은 Unity가 한다).
[CreateAssetMenu(fileName = "ATM_NewState", menuName = "Atmosphere/분위기 프리셋")]
public class AtmosphereState : ScriptableObject
{
    [Header("하늘")]
    [SerializeField]
    private Color _zenithColor = new Color(0.008f, 0.016f, 0.045f);

    [SerializeField]
    private Color _horizonColor = new Color(0.05f, 0.085f, 0.16f);

    [SerializeField]
    private Color _cloudDarkColor = new Color(0.025f, 0.035f, 0.07f);

    [Tooltip("달 쪽 구름 가장자리가 받는 빛")]
    [SerializeField]
    private Color _cloudLitColor = new Color(0.7f, 0.86f, 1f);

    [Tooltip("지평선 쪽 구름이 아래에서 빛을 받는 정도(전투 밤의 불타는 구름)")]
    [Range(0f, 2f)]
    [SerializeField]
    private float _cloudHorizonLit = 0.15f;

    [Tooltip("높을수록 구름이 적다")]
    [Range(0f, 1f)]
    [SerializeField]
    private float _cloudCoverage = 0.6f;

    [Header("달")]
    [SerializeField]
    private Color _moonColor = new Color(0.7f, 0.86f, 1f);

    [Tooltip("1보다 크면 블룸으로 번진다")]
    [SerializeField]
    private float _moonIntensity = 2.2f;

    [SerializeField]
    private float _haloStrength = 0.45f;

    [SerializeField]
    private float _starStrength = 1f;

    [Header("달빛 · 주변광")]
    [SerializeField]
    private Color _lightColor = new Color(0.55f, 0.68f, 1f);

    [SerializeField]
    private float _lightIntensity = 0.45f;

    [SerializeField]
    private Color _ambientSkyColor = new Color(0.1f, 0.14f, 0.24f);

    [SerializeField]
    private Color _ambientEquatorColor = new Color(0.06f, 0.08f, 0.13f);

    [SerializeField]
    private Color _ambientGroundColor = new Color(0.02f, 0.025f, 0.04f);

    [Tooltip("반사(Reflection Probe·스카이) 세기. 낮 하늘이 구워진 반사가 밤에 튀지 않게 낮춘다")]
    [Range(0f, 1f)]
    [SerializeField]
    private float _reflectionIntensity = 0.3f;

    [Header("안개")]
    [SerializeField]
    private Color _fogColor = new Color(0.2f, 0.27f, 0.4f);

    [SerializeField]
    private float _fogDensity = 0.008f;

    [Header("후처리")]
    [SerializeField]
    private VolumeProfile _volumeProfile;

    public Color ZenithColor => _zenithColor;
    public Color HorizonColor => _horizonColor;
    public Color CloudDarkColor => _cloudDarkColor;
    public Color CloudLitColor => _cloudLitColor;
    public float CloudHorizonLit => _cloudHorizonLit;
    public float CloudCoverage => _cloudCoverage;
    public Color MoonColor => _moonColor;
    public float MoonIntensity => _moonIntensity;
    public float HaloStrength => _haloStrength;
    public float StarStrength => _starStrength;
    public Color LightColor => _lightColor;
    public float LightIntensity => _lightIntensity;
    public Color AmbientSkyColor => _ambientSkyColor;
    public Color AmbientEquatorColor => _ambientEquatorColor;
    public Color AmbientGroundColor => _ambientGroundColor;
    public float ReflectionIntensity => _reflectionIntensity;
    public Color FogColor => _fogColor;
    public float FogDensity => _fogDensity;
    public VolumeProfile VolumeProfile => _volumeProfile;
}
