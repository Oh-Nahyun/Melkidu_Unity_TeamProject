using UnityEngine;
using UnityEngine.UI;

// 웨이브 점에 붙는 불. 웨이브가 시작되면 지금 점에 불이 붙고(Ignite), 그 웨이브의 적을 모두 잡으면 붉은 공이 타서 없어진다(BurnDown).
// 불붙음: 점 아래에 불씨가 반짝이고 → 불씨 고리가 점 둘레를 따라 번져 한 바퀴를 두르고 → 점 뒤에서 불꽃이 피어오른다.
// 타서 없어짐: 불이 확 타오른 뒤 붉은 공(덮개)이 HUD 바처럼 오른쪽부터 노이즈를 따라 타 들어가며(HUD_Burn.cginc) 불티가 튀고,
// 다 타면 그을린 빈 자리만 남는다. 불꽃과 불씨 고리는 잦아든다.
// 그림들은 점과 같은 부모(Points) 아래, 왼쪽 위 기준으로 놓여 있어야 한다(HudPrefabBuilder가 만든다).
// 시간은 실제 시간으로 흐르고 일시정지 중에는 멈춘다(UnpausedTime). 클리어 순간 느려지는 연출과 상관없다.
public class UI_WaveFire : MonoBehaviour
{
    private static readonly int BurnProgressId = Shader.PropertyToID("_BurnProgress");
    private static readonly int BurnRectId = Shader.PropertyToID("_BurnRect");
    private static readonly int BurnNoiseId = Shader.PropertyToID("_BurnNoise");
    private static readonly int BurnNoiseScaleId = Shader.PropertyToID("_BurnNoiseScale");
    private static readonly int BurnWidthId = Shader.PropertyToID("_BurnWidth");
    private static readonly int BurnEdgeColorId = Shader.PropertyToID("_BurnEdgeColor");

    // 불꽃이 다 피어오를 때 잠깐 커졌다가 돌아오는 정도와, 가장 커지는 시점(피어오름 시간 비율)
    private const float FlameOvershoot = 1.15f;
    private const float FlamePeak = 0.7f;

    // 불붙는 불씨의 크기 맥동
    private const float EmberPulseSpeed = 18f;
    private const float EmberPulseScale = 0.25f;

    // 불꽃 일렁임: 세기 · 크기 흔들림 폭과 속도
    private const float FlickerAlpha = 0.12f;
    private const float FlickerScale = 0.08f;
    private const float FlickerSpeed = 7f;

    private enum State
    {
        Off,
        Lit,
        BurningDown,
    }

    [Header("그림 (HudPrefabBuilder가 채운다)")]
    [Tooltip("점 뒤에서 위로 피어오르는 불꽃. 피벗을 점 중심 높이에 둔다")]
    [SerializeField]
    private Image _flame;

    [SerializeField]
    private Sprite[] _flameFrames;

    [Tooltip("점 뒤 불씨 고리")]
    [SerializeField]
    private Image _heat;

    [Tooltip("타서 없어질 때 점 위에 덮는 붉은 공 그림")]
    [SerializeField]
    private Image _cover;

    [Tooltip("타 들어가는 자리에서 튀어 오르는 불티. 0번은 불붙을 때 점 아래 불씨로도 쓴다")]
    [SerializeField]
    private Image[] _sparks;

    [SerializeField]
    private Texture2D _noise;

    [Header("불꽃")]
    [SerializeField]
    private float _frameRate = 14f;

    [Range(0f, 1f)]
    [SerializeField]
    private float _heatAlpha = 0.8f;

    [Header("불붙음")]
    [Tooltip("점 아래 불씨가 반짝이는 시간")]
    [SerializeField]
    private float _emberDuration = 0.5f;

    [Tooltip("불씨 고리가 점 둘레를 따라 번지기 시작하는 시점과 한 바퀴 두르는 시간")]
    [SerializeField]
    private float _ringStart = 0.15f;

    [SerializeField]
    private float _ringDuration = 0.55f;

    [Tooltip("불꽃이 피어오르기 시작하는 시점과 다 피어오르는 데 걸리는 시간")]
    [SerializeField]
    private float _flameStart = 0.45f;

    [SerializeField]
    private float _flameGrowDuration = 0.6f;

    [Tooltip("불씨가 놓이는 자리: 점 중심에서 아래로")]
    [SerializeField]
    private float _emberOffset = 8f;

    [Header("타들어감")]
    [Tooltip("불꽃이 확 타오르는 시간")]
    [SerializeField]
    private float _flareDuration = 0.2f;

    [SerializeField]
    private float _flareScale = 1.4f;

    [Tooltip("붉은 공이 타기 시작하는 시점")]
    [SerializeField]
    private float _burnStart = 0.12f;

    [SerializeField]
    private float _burnDuration = 0.9f;

    [Tooltip("불꽃이 잦아들기 시작하는 시점")]
    [SerializeField]
    private float _fadeStart = 0.4f;

    [SerializeField]
    private float _fadeDuration = 0.6f;

    [SerializeField]
    private float _sparkLifetime = 0.55f;

    [SerializeField]
    private float _sparkRise = 24f;

    [Tooltip("불티가 나오는 가로 폭(타 들어가는 자리를 따라 오른쪽 → 왼쪽)")]
    [SerializeField]
    private float _sparkSpread = 14f;

    [Tooltip("노이즈 한 칸 크기(화면 픽셀). 점이 작아 잘게 둔다")]
    [SerializeField]
    private float _noiseScale = 5f;

    [Range(0.01f, 0.3f)]
    [SerializeField]
    private float _edgeWidth = 0.15f;

    [SerializeField]
    private Color _edgeColor = new Color(1f, 0.5f, 0.15f);

    private readonly Vector3[] _corners = new Vector3[4];
    private State _state;
    private float _elapsed;
    private float _flameTime;
    private float _burnDownEnd;
    private Vector2 _dotPosition;
    private Material _coverMaterial;
    private Canvas _canvas;

    // 타들어가는 중인지. 웨이브 표시 전체가 불타 없어지는 연출은 이게 끝난 뒤에 시작한다
    public bool IsBurningDown => _state == State.BurningDown;

    private void Awake()
    {
        _canvas = GetComponentInParent<Canvas>();
        _burnDownEnd = Mathf.Max(_burnStart + _burnDuration + _sparkLifetime, _fadeStart + _fadeDuration);

        HideAll();
    }

    // 웨이브 표시 전체를 태우는 UI_BurnAway가 Awake에서 머티리얼을 바꿔 끼운 뒤에, 덮개만 따로 타도록 복제한다
    private void Start()
    {
        if (_cover == null || _cover.material == null || !_cover.material.HasProperty(BurnProgressId))
            return;

        _coverMaterial = new Material(_cover.material) { name = $"{_cover.material.name} (WaveFire)" };
        _coverMaterial.SetTexture(BurnNoiseId, _noise);
        _coverMaterial.SetFloat(BurnNoiseScaleId, _noiseScale);
        _coverMaterial.SetFloat(BurnWidthId, _edgeWidth);
        _coverMaterial.SetColor(BurnEdgeColorId, _edgeColor);
        _coverMaterial.SetFloat(BurnProgressId, 0f);
        _cover.material = _coverMaterial;
    }

    private void OnDestroy()
    {
        if (_coverMaterial != null)
            Destroy(_coverMaterial);
    }

    private void Update()
    {
        if (_state == State.Off)
            return;

        float deltaTime = UnpausedTime.DeltaTime;
        _elapsed += deltaTime;
        _flameTime += deltaTime;
        UpdateFlameFrame();

        if (_state == State.Lit)
            UpdateLit();
        else
            UpdateBurningDown();
    }

    // 웨이브 시작: 이 점에 불을 붙인다
    public void Ignite(RectTransform dot)
    {
        Place(dot);
        _state = State.Lit;
        _elapsed = 0f;
        SetAlpha(_cover, 0f);
        HideSparks();
    }

    // 웨이브의 적을 모두 잡음: 이 점이 타들어간다. 점 그림은 미리 그을린 점으로 바꿔 둔다
    public void BurnDown(RectTransform dot)
    {
        Place(dot);
        _state = State.BurningDown;
        _elapsed = 0f;
        if (_heat != null)
            _heat.fillAmount = 1f;

        SetAlpha(_cover, 1f);
        SetCoverProgress(0f);
    }

    // 연출 없이 바로 끈다(구역 재시작 · 웨이브 표시가 통째로 불타 없어질 때)
    public void Stop()
    {
        _state = State.Off;
        HideAll();
    }

    private void Place(RectTransform dot)
    {
        _dotPosition = dot.anchoredPosition;
        SetPosition(_flame, _dotPosition);
        SetPosition(_heat, _dotPosition);
        SetPosition(_cover, _dotPosition);
        if (_cover != null)
            _cover.rectTransform.sizeDelta = dot.sizeDelta;
    }

    // 불붙음: 불씨 → 불씨 고리가 둘레를 따라 번짐 → 불꽃이 피어오름. 다 붙은 뒤에는 불꽃만 일렁인다
    private void UpdateLit()
    {
        float e = _elapsed;
        float ring = Smooth(Ratio(e, _ringStart, _ringDuration));
        if (_heat != null)
            _heat.fillAmount = ring;

        SetAlpha(_heat, _heatAlpha * Mathf.Min(1f, ring * 2f));

        float grow = Ratio(e, _flameStart, _flameGrowDuration);
        float scale = grow < FlamePeak
            ? Mathf.Lerp(0f, FlameOvershoot, Smooth(grow / FlamePeak))
            : Mathf.Lerp(FlameOvershoot, 1f, Smooth((grow - FlamePeak) / (1f - FlamePeak)));
        SetFlame(scale, Smooth(Mathf.Min(1f, grow * 2f)));
        UpdateIgniteEmber(e);
    }

    // 불붙기 직전 점 아래에서 반짝이는 불씨(불티 0번을 빌려 쓴다)
    private void UpdateIgniteEmber(float elapsed)
    {
        if (_sparks == null || _sparks.Length == 0 || _sparks[0] == null)
            return;

        Image ember = _sparks[0];
        float t = Ratio(elapsed, 0f, _emberDuration);
        float pulse = 1f + Mathf.Sin(elapsed * EmberPulseSpeed) * EmberPulseScale;
        ember.rectTransform.anchoredPosition = _dotPosition + Vector2.down * _emberOffset;
        ember.rectTransform.localScale = Vector3.one * pulse;
        SetAlpha(ember, t < 1f ? Mathf.Sin(t * Mathf.PI) : 0f);
    }

    private void UpdateBurningDown()
    {
        float e = _elapsed;
        float flare = Smooth(Ratio(e, 0f, _flareDuration));
        float fade = Smooth(Ratio(e, _fadeStart, _fadeDuration));
        float scale = Mathf.Lerp(1f, _flareScale, flare) * (1f - fade);
        SetFlame(scale, 1f - fade);
        SetAlpha(_heat, Mathf.Lerp(_heatAlpha, 1f, flare) * (1f - fade));
        SetCoverProgress(Ratio(e, _burnStart, _burnDuration));
        UpdateSparks(e);

        if (e < _burnDownEnd)
            return;

        Stop();
    }

    private void UpdateFlameFrame()
    {
        if (_flame == null || _flameFrames == null || _flameFrames.Length == 0)
            return;

        int frame = Mathf.FloorToInt(_flameTime * _frameRate) % _flameFrames.Length;
        _flame.sprite = _flameFrames[frame];
    }

    // 일렁임을 더해 불꽃 크기·세기를 넣는다
    private void SetFlame(float scale, float alpha)
    {
        if (_flame == null)
            return;

        float flicker = Mathf.PerlinNoise(_flameTime * FlickerSpeed, 0f) - 0.5f;
        float height = scale * (1f + flicker * FlickerScale * 2f);
        _flame.rectTransform.localScale = new Vector3(scale, height, 1f);
        SetAlpha(_flame, alpha * (1f - FlickerAlpha + flicker * FlickerAlpha));
    }

    private void SetCoverProgress(float progress)
    {
        if (_coverMaterial == null)
            return;

        _coverMaterial.SetFloat(BurnProgressId, progress);
        _coverMaterial.SetVector(BurnRectId, UI_BurnAway.ScreenRect(_cover.rectTransform, _canvas, _corners));
    }

    // 불티: 타 들어가는 자리(오른쪽 → 왼쪽)를 따라 차례로 튀어 올라 사라진다 (HUD 바가 탈 때와 같은 방식)
    private void UpdateSparks(float elapsed)
    {
        if (_sparks == null)
            return;

        int count = _sparks.Length;
        for (int i = 0; i < count; i++)
        {
            Image spark = _sparks[i];
            if (spark == null)
                continue;

            float order = count > 1 ? i / (float)(count - 1) : 0.5f;
            float t = Ratio(elapsed, _burnStart + order * _burnDuration, _sparkLifetime);
            float x = Mathf.Lerp(0.5f, -0.5f, order) * _sparkSpread;
            spark.rectTransform.anchoredPosition = _dotPosition + new Vector2(x, _sparkRise * Smooth(t));
            spark.rectTransform.localScale = Vector3.one;
            SetAlpha(spark, t > 0f && t < 1f ? Mathf.Sin(t * Mathf.PI) : 0f);
        }
    }

    private void HideAll()
    {
        SetAlpha(_flame, 0f);
        SetAlpha(_heat, 0f);
        if (_heat != null)
            _heat.fillAmount = 0f;

        SetAlpha(_cover, 0f);
        SetCoverProgress(0f);
        HideSparks();
    }

    private void HideSparks()
    {
        if (_sparks == null)
            return;

        foreach (Image spark in _sparks)
            SetAlpha(spark, 0f);
    }

    private static void SetPosition(Image image, Vector2 position)
    {
        if (image != null)
            image.rectTransform.anchoredPosition = position;
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null)
            return;

        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    // start부터 duration 동안 0 → 1
    private static float Ratio(float time, float start, float duration)
    {
        return duration > 0f ? Mathf.Clamp01((time - start) / duration) : (time >= start ? 1f : 0f);
    }

    private static float Smooth(float t)
    {
        return Mathf.SmoothStep(0f, 1f, t);
    }
}
