using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 사망 화면
[RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
public class UI_DeathScreen : MonoBehaviour
{
    private static readonly int BurnId = Shader.PropertyToID("_Burn");

    // 덮개와 문구가 나타나는 시간 (초)
    [SerializeField]
    private float _showDuration = 1.2f;

    // 나타난 뒤 키 입력을 받기 시작할 때까지 기다리는 시간 (초)
    [SerializeField]
    private float _inputDelay = 1f;

    // 불길이 화면을 다 태우는 시간 (초)
    [SerializeField]
    private float _burnDuration = 2.5f;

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

    // 사망 화면이 나타날 때 내는 소리
    [SerializeField]
    private SoundCue _appearSound;

    // 다시 시작해 불길이 번지기 시작할 때 내는 소리
    [SerializeField]
    private SoundCue _burnSound;

    private readonly List<Material> _instances = new List<Material>();
    private Canvas _canvas;
    private CanvasGroup _group;
    private float _hintBaseAlpha;
    private Coroutine _playRoutine;
    private readonly PlayerEntrance _entrance = new PlayerEntrance();

    // 사망 화면을 재생하는 중인지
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

    // 사망 화면을 처음부터 재생한다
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
        UiSound.Play(_appearSound);

        yield return Fade(0f, 1f, _showDuration);
        yield return WaitRealtime(_inputDelay);
        yield return WaitForRestartKey();

        SetHintAlpha(0f);
        UiSound.Play(_burnSound);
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

    // 탄 화면을 걷어 낸다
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

    // 자식 Graphic 중 불타는 셰이더를 쓰는 것만 머티리얼을 복제해 바꿔 끼운다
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
