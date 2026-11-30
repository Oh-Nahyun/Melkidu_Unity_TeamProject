using UnityEngine;

// 엘리트 포효 파동 하나. 만들어지면 카메라를 바라보며 고리가 퍼지고 옅어진 뒤 스스로 사라진다.
// EliteIntroRig가 포효할 때 여러 번 만든다. 머티리얼은 Melkidu/VFX/EliteRoarShockwave 셰이더를 쓴다.
[RequireComponent(typeof(MeshRenderer))]
public class EliteRoarShockwave : MonoBehaviour
{
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

    // 고리가 처음 나타나는 반지름(사각형 반지름 대비). 0이면 한 점에서 시작해 잘 보이지 않는다.
    private const float StartRadius = 0.15f;
    private const float EndRadius = 0.95f;

    [Tooltip("고리가 다 퍼졌을 때 지름(m)")]
    [SerializeField, Min(0f)]
    private float _diameter = 6f;

    [Tooltip("퍼지는 데 걸리는 시간(초)")]
    [SerializeField, Min(0.01f)]
    private float _duration = 0.6f;

    [Tooltip("카메라 쪽으로 당겨 그릴 거리(m). 엘리트 몸에 묻히지 않고 앞에 겹쳐 보이게 한다")]
    [SerializeField, Min(0f)]
    private float _towardCamera = 0.8f;

    private MeshRenderer _renderer;
    private MaterialPropertyBlock _propertyBlock;
    private Vector3 _center;
    private float _elapsed;
    private bool _useThemeRim;
    private Color _themeRim;

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _propertyBlock = new MaterialPropertyBlock();
        _center = transform.position;
        transform.localScale = Vector3.one * _diameter;
        Apply(0f);
    }

    // 고리 색을 엘리트 테마 색 설정에 맞춘다. replaceHue: 머티리얼이 녹색이 아닐 때(처치 충격파) 테마 색조로 옮긴다.
    public void ApplyTheme(bool replaceHue = false)
    {
        Material material = _renderer.sharedMaterial;
        if (material == null || !material.HasColor(RimColorId))
            return;

        Color source = material.GetColor(RimColorId);
        _themeRim = replaceHue ? EliteTheme.Retheme(source) : EliteTheme.Tint(source);
        _useThemeRim = true;
        Apply(0f);
    }

    private void LateUpdate()
    {
        _elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(_elapsed / _duration);
        Apply(progress);

        if (progress >= 1f)
        {
            Destroy(gameObject);
        }
    }

    // 카메라를 향해 서고, 퍼지는 정도에 맞춰 반지름과 옅어짐을 넣는다. 처음엔 빠르게 퍼지다 느려진다.
    private void Apply(float progress)
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            Vector3 toCamera = mainCamera.transform.position - _center;
            Vector3 offset = toCamera.sqrMagnitude > 0f ? toCamera.normalized * _towardCamera : Vector3.zero;
            transform.SetPositionAndRotation(_center + offset, mainCamera.transform.rotation);
        }

        float eased = 1f - (1f - progress) * (1f - progress);
        _propertyBlock.SetFloat(RadiusId, Mathf.Lerp(StartRadius, EndRadius, eased));
        _propertyBlock.SetFloat(FadeId, 1f - progress);
        if (_useThemeRim)
        {
            _propertyBlock.SetColor(RimColorId, _themeRim);
        }

        _renderer.SetPropertyBlock(_propertyBlock);
    }
}
