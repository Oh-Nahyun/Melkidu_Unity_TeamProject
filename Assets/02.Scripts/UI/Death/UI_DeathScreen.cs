using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 사망 화면. 아래 순서로 한 번 재생한다.
// 1. 죽은 장면 위에 반투명한 붉은 덮개와 문구가 천천히 나타난다
// 2. 잠시 뒤 "PRESS ANY KEY TO RESTART"가 깜빡이고, 아무 키(또는 마우스 버튼)를 누르면
// 3. 타이틀 화면처럼 불길이 오른쪽 위부터 왼쪽 아래까지 화면을 태운다(문구도 함께 타서 사라진다)
// 4. 다 타면 onCovered를 부른다(부활은 여기서 한다). 탄 화면을 잠시 보여 준 뒤 천천히 걷어 내 게임 화면이 드러난다
//    부활한 플레이어는 화면이 걷히는 동안 조작이 막힌 채 무릎 꿇은 자세로 있다가, 걷히는 진행도가 _standUpProgress에 이르면 일어난다(PlayerEntrance)
// 그림 효과는 HUD/Death Screen 셰이더가 그리고, 여기서는 진행 값(_Burn)과 투명도만 움직인다.
// 실행 중 자식 Graphic들의 머티리얼을 복제해 쓰므로 원본 머티리얼 에셋은 바뀌지 않는다.
// 히트스톱 등으로 시간이 느려져도 같은 빠르기로 흐르도록 실제 시간을 쓴다.
// 재생하는 동안(덮개가 나타날 때부터 탄 화면이 다 걷힐 때까지) IsPlaying이 true다. 일시정지 메뉴가 이 동안 열리지 않게 본다.
[RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
public class UI_DeathScreen : MonoBehaviour
{
    private static readonly int BurnId = Shader.PropertyToID("_Burn");

    // 덮개와 문구가 나타나는 시간 (초)
    [SerializeField]
    private float _showDuration = 1.2f;

    // 나타난 뒤 키 입력을 받기 시작할 때까지 기다리는 시간 (초). 싸우던 중 누르던 키로 바로 넘어가지 않게 한다
    [SerializeField]
    private float _inputDelay = 1f;

    // 불길이 화면을 다 태우는 시간 (초)
    [SerializeField]
    private float _burnDuration = 3f;

    // 다 탄 화면을 보여 주는 시간 (초)
    [SerializeField]
    private float _holdDuration = 2f;

    // 탄 화면을 걷어 내 게임 화면이 드러나는 시간 (초)
    [SerializeField]
    private float _revealDuration = 2f;

    // 탄 화면이 이만큼(0~1) 걷히면 부활한 플레이어가 일어나기 시작한다
    [SerializeField, Range(0f, 1f)]
    private float _standUpProgress = 0.5f;

    // 다시 시작 안내 문구
    [SerializeField]
    private Graphic _hint;

    // 안내 문구가 나타나는 시간 (초)
    [SerializeField]
    private float _hintFadeDuration = 0.6f;

    // 안내 문구가 한 번 흐려졌다 밝아지는 주기 (초)
    [SerializeField]
    private float _hintPulsePeriod = 2.4f;

    // 안내 문구가 가장 흐려졌을 때의 투명도 (0~1)
    [SerializeField]
    private float _hintMinAlpha = 0.35f;

    private readonly List<Material> _instances = new List<Material>();
    private Canvas _canvas;
    private CanvasGroup _group;
    private float _hintBaseAlpha;
    private Coroutine _playRoutine;
    private readonly PlayerEntrance _entrance = new PlayerEntrance();

    // 사망 화면을 재생하는 중인지 (부활한 뒤 탄 화면이 걷히는 동안 포함)
    public bool IsPlaying => _playRoutine != null;

    private void Awake()
    {
        _canvas = GetComponent<Canvas>();
        _group = GetComponent<CanvasGroup>();
        CreateMaterialInstances();

        if (_hint != null)
            _hintBaseAlpha = _hint.color.a;

        Hide();
    }

    private void OnDisable()
    {
        if (_playRoutine != null)
        {
            StopCoroutine(_playRoutine);
            _playRoutine = null;
        }

        _entrance.Finish();
        Hide();
    }

    private void OnDestroy()
    {
        foreach (Material instance in _instances)
            Destroy(instance);
    }

    // 사망 화면을 처음부터 재생한다. 화면이 다 타서 가려졌을 때 onCovered를 부른다
    public void Play(Action onCovered)
    {
        if (_playRoutine != null)
            StopCoroutine(_playRoutine);

        _playRoutine = StartCoroutine(PlayRoutine(onCovered));
    }

    [ContextMenu("테스트: 사망 화면 재생")]
    private void PlayForTest()
    {
        if (Application.isPlaying)
            Play(null);
    }

    private IEnumerator PlayRoutine(Action onCovered)
    {
        SetBurn(0f);
        SetHintAlpha(0f);
        _canvas.enabled = true;

        yield return Fade(0f, 1f, _showDuration);
        yield return WaitRealtime(_inputDelay);
        yield return WaitForRestartKey();

        SetHintAlpha(0f);
        yield return AnimateBurn();
        onCovered?.Invoke();
        _entrance.Begin(false);

        yield return HoldCovered();
        yield return Reveal();

        _entrance.Finish();
        _playRoutine = null;
        Hide();
    }

    // 안내 문구를 띄우고 깜빡이며 아무 키나 누를 때까지 기다린다
    private IEnumerator WaitForRestartKey()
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

    private IEnumerator AnimateBurn()
    {
        float elapsed = 0f;
        while (elapsed < _burnDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetBurn(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _burnDuration)));
            yield return null;
        }

        SetBurn(1f);
    }

    // 탄 화면을 보여 주는 동안 부활한 플레이어를 무릎 꿇은 자세로 멈춰 둔다
    private IEnumerator HoldCovered()
    {
        float elapsed = 0f;
        while (elapsed < _holdDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            _entrance.Tick();
            yield return null;
        }
    }

    // 탄 화면을 걷어 낸다. 걷히는 진행도가 _standUpProgress에 이르면 플레이어가 일어난다
    private IEnumerator Reveal()
    {
        float elapsed = 0f;
        while (elapsed < _revealDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _revealDuration));
            _group.alpha = 1f - progress;
            _entrance.Tick();
            if (progress >= _standUpProgress)
                _entrance.Finish();

            yield return null;
        }

        _group.alpha = 0f;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }

        _group.alpha = to;
    }

    private static IEnumerator WaitRealtime(float seconds)
    {
        if (seconds > 0f)
            yield return new WaitForSecondsRealtime(seconds);
    }

    // 자식 Graphic 중 불타는 셰이더를 쓰는 것만 머티리얼을 복제해 바꿔 끼운다. 같은 원본은 복제본 하나를 함께 쓴다
    private void CreateMaterialInstances()
    {
        var copies = new Dictionary<Material, Material>();
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
        {
            Material source = graphic.material;
            if (source == null || !source.HasProperty(BurnId))
                continue;

            if (!copies.TryGetValue(source, out Material copy))
            {
                copy = new Material(source) { name = $"{source.name} (Instance)" };
                copies.Add(source, copy);
                _instances.Add(copy);
            }

            graphic.material = copy;
        }
    }

    private void SetBurn(float value)
    {
        foreach (Material instance in _instances)
            instance.SetFloat(BurnId, value);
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
        if (_group != null)
            _group.alpha = 0f;

        if (_canvas != null)
            _canvas.enabled = false;

        SetBurn(0f);
    }
}
