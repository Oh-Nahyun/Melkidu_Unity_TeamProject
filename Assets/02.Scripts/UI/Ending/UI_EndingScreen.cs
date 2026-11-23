using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 엔딩(게임 클리어) 화면. Show()를 부르면 아래 순서로 나타난다.
// 화면 분위기는 보스를 처치할 때 나오는 스테이지 클리어 연출(StageClearSequence)을 그대로 쓰고, 여기서는 문구만 올린다.
// 1. 그을린 띠와 제목 "DAWN BREAKS", 선·마름모, 마무리 문장이 화면 가운데부터 불길이 번지듯 드러난다
// 2. 이어서 플레이 기록(그을린 띠 · 클리어 시간 · 패링 · 그로기 · 사망)이 같은 방식으로 드러난다
//    드러나는 모양과 그을린 띠의 불씨 깜빡임은 HUD/Ending Reveal 셰이더가 그리고, 여기서는 묶음마다 진행 값(_Reveal)만 움직인다
//    실행 중 묶음마다 머티리얼을 복제해 쓰므로 원본 머티리얼 에셋은 바뀌지 않는다
// 3. 잠시 뒤 "PRESS ANY KEY TO RETURN TO TITLE"이 깜빡이고, 아무 키(또는 마우스 버튼)를 누르면
// 4. 사망 화면과 같은 불길이 오른쪽 위부터 왼쪽 아래까지 화면을 태운다(HUD/Death Screen 셰이더, 타기 전에는 투명)
// 5. 다 타면 잠시 두었다가 ReturnRequested를 알린다. 무엇을 할지(타이틀 씬 불러오기)는 받는 쪽(EndingFlow)이 정한다
// 사망 화면과 같은 방식이라 커서 잠금은 건드리지 않는다.
// 클리어 연출로 시간이 느려져 있어도 같은 빠르기로 흐르도록 실제 시간을 쓴다.
[RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
public class UI_EndingScreen : MonoBehaviour
{
    private const int SecondsPerMinute = 60;
    private const int SecondsPerHour = 3600;

    private static readonly int RevealId = Shader.PropertyToID("_Reveal");
    private static readonly int BurnId = Shader.PropertyToID("_Burn");

    // 제목 묶음(그을린 띠 · 제목 · 선 · 마무리 문장)
    [SerializeField]
    private Transform _header;

    // 제목 묶음이 다 드러나는 시간 (초)
    [SerializeField]
    private float _headerRevealDuration = 2.5f;

    // 플레이 기록 묶음(그을린 띠 · 숫자 · 이름 · 세로선)
    [SerializeField]
    private Transform _stats;

    // 클리어 시간 숫자
    [SerializeField]
    private Text _clearTimeText;

    // 패링 횟수 숫자
    [SerializeField]
    private Text _parryText;

    // 그로기 횟수 숫자
    [SerializeField]
    private Text _groggyText;

    // 사망 횟수 숫자
    [SerializeField]
    private Text _deathText;

    // 제목이 다 나타난 뒤 기록이 나타나기까지 기다리는 시간 (초)
    [SerializeField]
    private float _statsDelay = 0.3f;

    // 기록 묶음이 다 드러나는 시간 (초)
    [SerializeField]
    private float _statsRevealDuration = 1.6f;

    // 타이틀로 돌아가는 안내 문구
    [SerializeField]
    private Graphic _hint;

    // 기록이 다 나타난 뒤 안내 문구가 나타나고 키 입력을 받기 시작할 때까지 기다리는 시간 (초)
    [SerializeField]
    private float _hintDelay = 1f;

    // 안내 문구가 나타나는 시간 (초)
    [SerializeField]
    private float _hintFadeDuration = 0.6f;

    // 안내 문구가 한 번 흐려졌다 밝아지는 주기 (초)
    [SerializeField]
    private float _hintPulsePeriod = 2.4f;

    // 안내 문구가 가장 흐려졌을 때의 투명도 (0~1)
    [SerializeField]
    private float _hintMinAlpha = 0.35f;

    private readonly List<Material> _headerMaterials = new List<Material>();
    private readonly List<Material> _statsMaterials = new List<Material>();
    // 타이틀로 넘어갈 때 화면을 태우는 전체 화면 덮개
    [SerializeField]
    private Graphic _burnOverlay;

    // 불길이 화면을 다 태우는 시간 (초)
    [SerializeField]
    private float _burnDuration = 2.5f;

    // 다 탄 화면을 보여 준 뒤 타이틀로 넘어갈 때까지의 시간 (초)
    [SerializeField]
    private float _burnHoldDuration = 0.6f;

    private Material _burnMaterial;
    private Canvas _canvas;
    private CanvasGroup _group;
    private float _hintBaseAlpha;
    private Coroutine _showRoutine;

    // 아무 키를 눌러 타이틀로 돌아가기를 골랐을 때
    public event Action ReturnRequested;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();
        _group = GetComponent<CanvasGroup>();
        CreateMaterialInstances(_header, _headerMaterials);
        CreateMaterialInstances(_stats, _statsMaterials);
        CreateBurnMaterial();
        if (_hint != null)
            _hintBaseAlpha = _hint.color.a;

        Hide();
    }

    private void OnDisable()
    {
        if (_showRoutine != null)
        {
            StopCoroutine(_showRoutine);
            _showRoutine = null;
        }
    }

    private void OnDestroy()
    {
        foreach (Material material in _headerMaterials)
            Destroy(material);

        foreach (Material material in _statsMaterials)
            Destroy(material);

        if (_burnMaterial != null)
            Destroy(_burnMaterial);
    }

    // 플레이 기록을 채우고 엔딩 화면을 처음부터 보여 준다
    public void Show(in PlayResult result)
    {
        SetStats(result);
        if (_showRoutine != null)
            StopCoroutine(_showRoutine);

        _showRoutine = StartCoroutine(ShowRoutine());
    }

    // 예시 기록(24분 31초 · 패링 187 · 그로기 42 · 사망 3)으로 보여 준다
    [ContextMenu("테스트: 엔딩 화면 재생")]
    private void ShowForTest()
    {
        if (Application.isPlaying)
            Show(new PlayResult(1471f, 187, 42, 3));
    }

    private IEnumerator ShowRoutine()
    {
        Hide();
        _canvas.enabled = true;
        _group.alpha = 1f;

        yield return Animate(_headerRevealDuration, value => SetReveal(_headerMaterials, value));
        yield return WaitRealtime(_statsDelay);
        yield return Animate(_statsRevealDuration, value => SetReveal(_statsMaterials, value));
        yield return WaitRealtime(_hintDelay);
        yield return WaitForAnyKey();

        SetHintAlpha(0f);
        yield return Animate(_burnDuration, SetBurn);
        yield return WaitRealtime(_burnHoldDuration);

        _showRoutine = null;
        ReturnRequested?.Invoke();
    }

    // 안내 문구를 띄우고 깜빡이며 아무 키나 누를 때까지 기다린다 (사망 화면과 같은 방식)
    private IEnumerator WaitForAnyKey()
    {
        float elapsed = 0f;
        while (!MenuInput.AnyPressed())
        {
            elapsed += Time.unscaledDeltaTime;
            float appear = Mathf.Clamp01(elapsed / Mathf.Max(_hintFadeDuration, Mathf.Epsilon));
            float pulse = Mathf.Lerp(_hintMinAlpha, 1f, 0.5f + 0.5f * Mathf.Cos(elapsed * 2f * Mathf.PI / Mathf.Max(_hintPulsePeriod, Mathf.Epsilon)));
            SetHintAlpha(appear * pulse);
            yield return null;
        }
    }

    // 0에서 1까지 부드럽게 올리며 apply에 넣는다
    private static IEnumerator Animate(float duration, Action<float> apply)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            apply(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }

        apply(1f);
    }

    private static IEnumerator WaitRealtime(float seconds)
    {
        if (seconds > 0f)
            yield return new WaitForSecondsRealtime(seconds);
    }

    private void SetStats(in PlayResult result)
    {
        SetText(_clearTimeText, FormatTime(result.ClearSeconds));
        SetText(_parryText, result.ParryCount.ToString());
        SetText(_groggyText, result.GroggyCount.ToString());
        SetText(_deathText, result.DeathCount.ToString());
    }

    private static void SetText(Text text, string value)
    {
        if (text != null)
            text.text = value;
    }

    // 1시간 미만은 분:초(24:31), 1시간 이상은 시:분:초(1:04:31)
    private static string FormatTime(float seconds)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int hours = total / SecondsPerHour;
        int minutes = total % SecondsPerHour / SecondsPerMinute;
        int remain = total % SecondsPerMinute;
        return hours > 0 ? $"{hours}:{minutes:00}:{remain:00}" : $"{minutes:00}:{remain:00}";
    }

    // 묶음 안의 Graphic 중 드러나는 셰이더를 쓰는 것만 머티리얼을 복제해 바꿔 끼운다. 같은 원본은 복제본 하나를 함께 쓴다
    private static void CreateMaterialInstances(Transform root, List<Material> instances)
    {
        if (root == null)
            return;

        var copies = new Dictionary<Material, Material>();
        foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(true))
        {
            Material source = graphic.material;
            if (source == null || !source.HasProperty(RevealId))
                continue;

            if (!copies.TryGetValue(source, out Material copy))
            {
                copy = new Material(source) { name = $"{source.name} (Instance)" };
                copies.Add(source, copy);
                instances.Add(copy);
            }

            graphic.material = copy;
        }
    }

    // 불길 덮개의 머티리얼을 복제해 바꿔 끼운다
    private void CreateBurnMaterial()
    {
        if (_burnOverlay == null || _burnOverlay.material == null || !_burnOverlay.material.HasProperty(BurnId))
            return;

        Material source = _burnOverlay.material;
        _burnMaterial = new Material(source) { name = $"{source.name} (Instance)" };
        _burnOverlay.material = _burnMaterial;
    }

    private void SetBurn(float value)
    {
        if (_burnMaterial != null)
            _burnMaterial.SetFloat(BurnId, value);
    }

    private static void SetReveal(List<Material> materials, float value)
    {
        foreach (Material material in materials)
            material.SetFloat(RevealId, value);
    }

    private void SetHintAlpha(float alpha)
    {
        if (_hint == null)
            return;

        Color color = _hint.color;
        color.a = _hintBaseAlpha * alpha;
        _hint.color = color;
    }

    private void Hide()
    {
        _group.alpha = 0f;
        _canvas.enabled = false;
        SetReveal(_headerMaterials, 0f);
        SetReveal(_statsMaterials, 0f);
        SetBurn(0f);
        SetHintAlpha(0f);
    }
}
