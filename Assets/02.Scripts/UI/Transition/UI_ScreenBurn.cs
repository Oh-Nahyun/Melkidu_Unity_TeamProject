using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 화면 전환용 불길 덮개
[RequireComponent(typeof(Graphic))]
public class UI_ScreenBurn : MonoBehaviour
{
    private static readonly int BurnId = Shader.PropertyToID("_Burn");

    // 불길이 화면을 다 태우는 시간 (초)
    [SerializeField]
    private float _burnDuration = 2.5f;

    // 다 탄 화면을 보여 준 뒤 onCovered를 부를 때까지의 시간 (초)
    [SerializeField]
    private float _holdDuration = 0.6f;

    // 불길이 번지기 시작할 때 내는 소리
    [SerializeField]
    private SoundCue _burnSound;

    private Graphic _graphic;
    private Material _material;
    private Coroutine _burnRoutine;

    private void Awake()
    {
        _graphic = GetComponent<Graphic>();
        if (_graphic.material != null && _graphic.material.HasProperty(BurnId))
        {
            Material source = _graphic.material;
            _material = new Material(source) { name = $"{source.name} (Instance)" };
            _graphic.material = _material;
        }

        SetBurn(0f);
        _graphic.enabled = false;
    }

    private void OnDisable()
    {
        if (_burnRoutine != null)
        {
            StopCoroutine(_burnRoutine);
            _burnRoutine = null;
        }
    }

    private void OnDestroy()
    {
        if (_material != null)
            Destroy(_material);
    }

    // 화면을 태우고, 다 타면 onCovered를 부른다
    public void Play(Action onCovered)
    {
        if (_burnRoutine != null)
            StopCoroutine(_burnRoutine);

        _burnRoutine = StartCoroutine(BurnRoutine(onCovered));
    }

    [ContextMenu("테스트: 화면 태우기")]
    private void PlayForTest()
    {
        if (Application.isPlaying)
            Play(null);
    }

    private IEnumerator BurnRoutine(Action onCovered)
    {
        SetBurn(0f);
        _graphic.enabled = true;
        UiSound.Play(_burnSound);

        float elapsed = 0f;
        while (elapsed < _burnDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            SetBurn(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _burnDuration)));
            yield return null;
        }

        SetBurn(1f);
        if (_holdDuration > 0f)
            yield return new WaitForSecondsRealtime(_holdDuration);

        _burnRoutine = null;
        onCovered?.Invoke();
    }

    private void SetBurn(float value)
    {
        if (_material != null)
            _material.SetFloat(BurnId, value);
    }
}
