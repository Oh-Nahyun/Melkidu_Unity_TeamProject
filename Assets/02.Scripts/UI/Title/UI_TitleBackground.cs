using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 타이틀 배경의 시간 흐름
[RequireComponent(typeof(RawImage))]
public class UI_TitleBackground : MonoBehaviour
{
    private static readonly int BurnId = Shader.PropertyToID("_Burn");
    private static readonly int CoolId = Shader.PropertyToID("_Cool");
    private static readonly int IntroId = Shader.PropertyToID("_Intro");

    // 시작할 때 그을린 화면을 그대로 보여 주는 시간 (초)
    [SerializeField]
    private float _introHoldDuration = 0.8f;

    // 그을린 화면이 식어 푸른 밤이 다 드러나는 시간 (초)
    [SerializeField]
    private float _introDuration = 4f;

    // 푸른 밤을 보여 주는 시간 (초)
    [SerializeField]
    private float _nightDuration = 6f;

    // 불길이 화면을 다 태우는 시간 (초)
    [SerializeField]
    private float _burnDuration = 3f;

    // 붉은 밤을 보여 주는 시간 (초)
    [SerializeField]
    private float _fireDuration = 18f;

    // 불이 식어 푸른 밤으로 돌아오는 시간 (초)
    [SerializeField]
    private float _coolDuration = 3.5f;

    // 불길이 화면을 태우기 시작할 때 내는 소리
    [SerializeField]
    private SoundCue _burnSound;

    private RawImage _image;
    private Material _material;
    private Coroutine _cycleRoutine;

    // 시작 연출이 끝나 푸른 밤이 다 드러났을 때
    public event Action IntroFinished;

    private void Awake()
    {
        _image = GetComponent<RawImage>();
        if (_image.material == null)
            return;

        _material = new Material(_image.material) { name = $"{_image.material.name} (Instance)" };
        _image.material = _material;
        ResetToNight();
        _material.SetFloat(IntroId, 1f);
    }

    private void OnEnable()
    {
        if (_material == null)
            return;

        ResetToNight();
        _material.SetFloat(IntroId, 1f);
        _cycleRoutine = StartCoroutine(CycleRoutine());
    }

    private void OnDisable()
    {
        if (_cycleRoutine != null)
        {
            StopCoroutine(_cycleRoutine);
            _cycleRoutine = null;
        }
    }

    private void OnDestroy()
    {
        if (_material != null)
            Destroy(_material);
    }

    private IEnumerator CycleRoutine()
    {
        yield return new WaitForSeconds(_introHoldDuration);
        yield return Animate(IntroId, _introDuration);
        _material.SetFloat(IntroId, 0f);
        IntroFinished?.Invoke();

        while (true)
        {
            yield return new WaitForSeconds(_nightDuration);
            UiSound.Play(_burnSound);
            yield return Animate(BurnId, _burnDuration);
            yield return new WaitForSeconds(_fireDuration);
            yield return Animate(CoolId, _coolDuration);
            ResetToNight();
        }
    }

    // 값을 0에서 1로 부드럽게 올린다
    private IEnumerator Animate(int propertyId, float duration)
    {
        bool isReversed = propertyId == IntroId;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float value = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            _material.SetFloat(propertyId, isReversed ? 1f - value : value);
            yield return null;
        }

        _material.SetFloat(propertyId, isReversed ? 0f : 1f);
    }

    private void ResetToNight()
    {
        _material.SetFloat(BurnId, 0f);
        _material.SetFloat(CoolId, 0f);
    }
}
